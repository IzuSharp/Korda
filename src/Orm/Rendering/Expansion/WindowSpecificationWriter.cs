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
                writer.Visit(window.Partition[i], 0);
            }
        }
        if (!window.Order.IsEmpty)
        {
            Clause("ORDER BY ");
            bool boundedRange = window.Frame is { Unit: WindowFrameUnit.Range } r && (Bounded(r.Start) || Bounded(r.End));
            for (int i = 0; i < window.Order.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                Sort(window.Order[i], boundedRange, writer);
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

    internal static void Sort(SortNode sort, bool boundedRange, ISqlWriter writer)
    {
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        bool ascending = sort.Direction == SortDirection.Ascending;
        if (mysql && sort.Nulls != NullOrder.Unspecified && (sort.Nulls == NullOrder.First) != ascending)
        {
            if (boundedRange) throw ExpansionSelect.Unsupported(writer.Profile, "window.range.null-order");
            SqlSemanticBuilder.RequireDuplicable(sort.Expression, "window.order.nulls", writer.Profile);
            writer.Write("("); writer.Visit(sort.Expression, 0);
            writer.Write(sort.Nulls == NullOrder.First ? " IS NULL) DESC, " : " IS NULL) ASC, ");
        }
        writer.Visit(sort.Expression, 0);
        writer.Write(ascending ? " ASC" : " DESC");
        if (!mysql && sort.Nulls != NullOrder.Unspecified)
            writer.Write(sort.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
    }
}
