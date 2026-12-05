using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

// Maps WindowSpecificationImpl/WindowDefinitionImpl at jOOQ 3.21.10,
// 3c58109e7ab69772de75e640852935ee7e284177. Outer OVER/AS owns parentheses.
internal static class WindowSpecificationWriter
{
    internal static void Write(WindowNode window, ISqlWriter writer)
    {
        RelationalValidator.ValidateProfile(window, writer.Profile);
        bool started = false;
        if (window.BaseWindowName is { } parent)
        {
            writer.Write(writer.Quote(new([parent])));
            started = true;
        }
        if (!window.Partition.IsEmpty)
        {
            Clause("PARTITION BY ");
            for (int i = 0; i < window.Partition.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                var input = window.Partition[i];
                if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb && IsWindowPosition(input))
                    CheckedGroupConcat.WriteOrderKey(input, writer);
                else writer.Visit(input, 0);
            }
        }
        if (!window.Order.IsEmpty)
        {
            Clause("ORDER BY ");
            bool boundedRange = window.Frame is { Unit: WindowFrameUnit.Range } r && (Bounded(r.Start) || Bounded(r.End));
            for (int i = 0; i < window.Order.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                Sort(window.Order[i], boundedRange, writer, "Window.OrderBy", i, windowKey: true);
            }
        }
        if (window.Frame is { } frame)
        {
            Clause(frame.Unit switch
            {
                WindowFrameUnit.Rows => "ROWS BETWEEN ", WindowFrameUnit.Range => "RANGE BETWEEN ",
                WindowFrameUnit.Groups => "GROUPS BETWEEN ", _ => throw SqlSemanticBuilder.InvalidWindow("Unknown frame unit.")
            });
            Bound(frame.Start, writer);
            writer.Write(" AND ");
            Bound(frame.End, writer);
            if (frame.Exclusion is { } exclusion)
                writer.Write(exclusion switch
                {
                    WindowExclusion.NoOthers => " EXCLUDE NO OTHERS", WindowExclusion.CurrentRow => " EXCLUDE CURRENT ROW",
                    WindowExclusion.Group => " EXCLUDE GROUP", WindowExclusion.Ties => " EXCLUDE TIES",
                    _ => throw SqlSemanticBuilder.InvalidWindow("Unknown exclusion.")
                });
        }

        void Clause(string keyword)
        {
            if (started) writer.Write(" ");
            started = true;
            writer.Write(keyword);
        }
    }

    internal static void WriteDefinitions(ImmutableArray<NamedWindowNode> definitions, ISqlWriter writer)
    {
        if (definitions.IsEmpty) return;
        var resolved = new WindowResolver(definitions);
        if (writer.Profile.Family == DatabaseFamily.MariaDb)
            throw ExpansionSelect.Unsupported(writer.Profile, "window.must-inline");
        for (int i = 0; i < resolved.Ordered.Length; i++)
        {
            var definition = resolved.Ordered[i];
            writer.Write(i == 0 ? " WINDOW " : ", ");
            writer.Write(writer.Quote(new([definition.Name])));
            writer.Write(" AS (");
            Write(definition.Definition, writer);
            writer.Write(")");
        }
    }

    private static bool Bounded(WindowBound bound) =>
        bound.Kind is WindowBoundKind.Preceding or WindowBoundKind.Following;

    private static void Bound(WindowBound bound, ISqlWriter writer)
    {
        if (Bounded(bound))
        {
            if (bound.OffsetExpression is ParameterNode parameter)
                writer.Write(writer.NextParameter(parameter.Slot, -1, parameter.Type, ParameterValueConstraint.NonNegativeInt64));
            else if (bound.OffsetExpression is { } expression) writer.Visit(expression, 0);
            else writer.Write(bound.Offset.ToString(CultureInfo.InvariantCulture));
            writer.Write(bound.Kind == WindowBoundKind.Preceding ? " PRECEDING" : " FOLLOWING");
            return;
        }
        writer.Write(bound.Kind switch
        {
            WindowBoundKind.CurrentRow => "CURRENT ROW", WindowBoundKind.UnboundedFollowing => "UNBOUNDED FOLLOWING",
            WindowBoundKind.UnboundedPreceding => "UNBOUNDED PRECEDING", _ => throw SqlSemanticBuilder.InvalidWindow("Unknown frame boundary.")
        });
    }

    private static bool IsWindowPosition(SqlNode node) => SqlSemanticBuilder.Unalias(node) is
        ParameterNode or LiteralNode { Value: TypedLiteral.IntegerValue };

    internal static void WriteQueryOrder(SelectNode select, ISqlWriter writer)
    {
        for (int i = 0; i < select.OrderBy.Length; i++)
        {
            writer.Write(i == 0 ? " ORDER BY " : ", ");
            QuerySort(select.OrderBy[i], select, writer, i);
        }
    }

    private static void QuerySort(SortNode sort, SelectNode select, ISqlWriter writer, int sortIndex)
    {
        if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            sort.Nulls != NullOrder.Unspecified && !SqlSemanticBuilder.Effects(sort.Expression).CanDuplicate)
        {
            bool sharesProjection = false;
            for (int index = 0; index < select.Projection.Length; index++)
            {
                var item = select.Projection[index];
                bool named = sort.Expression is AliasNode alias && alias.Alias == item.Alias;
                bool same = QueryExpressions.Equivalent(item.Expression, sort.Expression);
                sharesProjection |= named || same;
                if (named && same && (NeverNullSortKey(item.Expression) || MaterializedDistinctOrder(sort, select)))
                {
                    // A bare ordinal reads the visible output. Adding an IS NULL term can
                    // make the engines re-evaluate even a named volatile SELECT expression.
                    writer.Write((index + 1).ToString(CultureInfo.InvariantCulture));
                    writer.Write(sort.Direction.SqlSuffix());
                    return;
                }
            }
            if (sharesProjection) throw UnsafeNullOrder(writer, "OrderBy", sortIndex);
        }
        Sort(sort, boundedRange: false, writer, "OrderBy", sortIndex);
    }

    private static bool MaterializedDistinctOrder(SortNode sort, SelectNode select) =>
        (sort.Nulls == NullOrder.First) == (sort.Direction != SortDirection.Descending) &&
        select is { Distinct.Kind: SelectDistinctKind.Distinct, Projection.Length: 1, OrderBy.Length: 1,
            From: TableNode, Joins.IsEmpty: true, GroupBy.IsEmpty: true, Where: null, Having: null,
            Windows.IsEmpty: true, Hint: null, SelectOption: null, Limit: null, Offset: null };

    private static KordaOrmException UnsafeNullOrder(ISqlWriter writer, string clause, int index)
    {
        string path = FormattableString.Invariant($"{clause}[{index}].Expression");
        return new KordaOrmException("KORM-DIALECT-006", "order.nulls",
            $"Lowering 'order.nulls' cannot preserve evaluation semantics at '{path}'.")
            { Profile = writer.Profile, ExpressionPath = path };
    }

    private static bool NeverNullSortKey(SqlNode expression) => expression switch
    {
        FunctionNode { Function: FunctionId.Rand or FunctionId.Uuid } => true,
        OverNode { Function: FunctionNode { Function: FunctionId.RowNumber or FunctionId.Rank or FunctionId.DenseRank } } => true,
        WindowCallNode { Function: FunctionNode { Function: FunctionId.RowNumber or FunctionId.Rank or FunctionId.DenseRank } } => true,
        _ => false
    };

    internal static void Sort(SortNode sort, bool boundedRange, ISqlWriter writer, string clause, int index, bool windowKey = false)
    {
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        bool ascending = sort.Direction != SortDirection.Descending;
        if (mysql && sort.Nulls != NullOrder.Unspecified)
        {
            bool nativeOrder = (sort.Nulls == NullOrder.First) == ascending;
            // An offset RANGE frame admits exactly one key. Preserve its native NULL order.
            if (boundedRange && !nativeOrder) throw ExpansionSelect.Unsupported(writer.Profile, "window.range.null-order");
            if (!boundedRange && SqlSemanticBuilder.Effects(sort.Expression).CanDuplicate)
            {
                writer.Write("(");
                writer.Visit(sort.Expression, 0);
                writer.Write(sort.Nulls == NullOrder.First ? " IS NOT NULL) ASC, " : " IS NULL) ASC, ");
            }
            else if (!nativeOrder)
                throw UnsafeNullOrder(writer, clause, index);
        }
        // MySqlConnector may inline a numeric parameter as a bare column position.
        // Explicit positional ORDER BY literals keep their ordinary query meaning.
        if (mysql && (SqlSemanticBuilder.Unalias(sort.Expression) is ParameterNode || windowKey && IsWindowPosition(sort.Expression)))
            CheckedGroupConcat.WriteOrderKey(sort.Expression, writer);
        else
            writer.Visit(sort.Expression, 0);
        writer.Write(sort.Direction.SqlSuffix());
        if (!mysql && sort.Nulls != NullOrder.Unspecified)
            writer.Write(sort.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
    }
}
