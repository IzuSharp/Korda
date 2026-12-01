using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The ordered, typed component expressions of a row model operand.</summary>
public sealed class SqlRowOperand
{
    private readonly ImmutableArray<SqlNode> nodes;
    private readonly ParameterValues captured;
    /// <summary>The closed SQL type of each component in row order.</summary>
    public ImmutableArray<SqlTypeDescriptor> Types { get; }

    internal SqlRowOperand(ImmutableArray<SqlNode> nodes, ImmutableArray<SqlTypeDescriptor> types, ParameterValues captures)
    {
        if (nodes.Length != types.Length || nodes.IsEmpty)
            throw new KordaOrmException("KORM-QUERY-002", "Row.Operand", "The row's expressions and typed components must have the same nonzero degree.");
        (this.nodes, Types, captured) = (nodes, types, captures);
    }
    /// <summary>Gets one original field using its exact SQL type and only its own captured values.</summary>
    public Field<T> Field<T>(int index, SqlType<T> type)
    {
        if ((uint)index >= (uint)nodes.Length) throw new ArgumentOutOfRangeException(nameof(index));
        SqlSemanticBuilder.RequireMatch(Types[index], type.Descriptor, "Row.Operand.Type");
        return new(type, nodes[index], ModelCaptures.From(captured, [nodes[index]]));
    }
}

/// <summary>The complete query and ordered output of a multiset field.</summary>
public sealed class SqlMultisetSource<T>
{
    private readonly QueryNode node;
    private readonly ParameterValues captured;
    private readonly ImmutableArray<ProjectionItem> items;
    /// <summary>The source query's fields in projection order.</summary>
    public SqlRowOperand Fields { get; }

    internal SqlMultisetSource(NestedMultisetNode source, ParameterValues captures)
    {
        node = source.Query;
        captured = ModelCaptures.From(captures, [node]);
        items = SqlSemanticBuilder.QueryOutputs(node);
        Fields = new([.. items.Select(x => x.Expression)], [.. items.Select(x => x.Type)], captured);
    }

    /// <summary>Recovers the complete query using its declared projection, including aliases and mapping type.</summary>
    public Query<T> AsQuery(Projection<T> projection)
    {
        var expected = QueryProjection.Items(projection);
        if (expected.Length != items.Length || !expected.Zip(items).All(p => p.First.Alias == p.Second.Alias &&
            p.First.Type == p.Second.Type && QueryExpressions.Equivalent(p.First.Expression, p.Second.Expression)))
            throw new KordaOrmException("KORM-QUERY-002", "Multiset.Source", "The typed projection must match all source fields and aliases.");
        return new(projection, node, captured);
    }
}

/// <summary>A table-as-field declaration retaining both its relation and closed nested-row expression.</summary>
public sealed class SqlNestedTableField<T>
{
    /// <summary>The exact originating relation, including its lexical identity.</summary>
    public TableLike Table { get; }
    /// <summary>The closed SQL field with its nested shape and static mapping.</summary>
    public Field<T> Field { get; }
    internal SqlNestedTableField(TableLike table, Field<T> field) => (Table, Field) = (table, field);
}

public static partial class ExtendedRowOperations
{
    /// <summary>Gets the projected components of a row-valued field or multiset aggregate.</summary>
    public static SqlRowOperand GetRow<T>(this Field<T> field) => ReadRowOperand(field.Node, field.Captured);

    internal static SqlRowOperand ReadRowOperand(SqlNode original, ParameterValues captured) => SqlSemanticBuilder.Unalias(original) switch
    {
        NestedRowNode row => Items(row.Items, captured),
        NestedOptionalRowNode optional => Items(optional.Items, captured),
        AggregateCallNode a when a.Operation is AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct =>
            new(a.Arguments, [.. SqlSemanticBuilder.RequireCollectionShape(a).JsonMembers.Select(m => m.LogicalType)], captured),
        _ => throw InvalidOperand("Row")
    };

    /// <summary>Reads the original operand of a row IS NULL or IS NOT NULL predicate.</summary>
    public static SqlRowOperand GetNullTestRow(this Condition predicate) => predicate.Node is RowNullTestNode r ?
        new(r.Row.Items, r.Row.Types, predicate.Captured) : throw InvalidOperand("NullTest");

    /// <summary>Swaps the scalar or row operands and selects the converse SQL comparison.</summary>
    public static Condition Converse(this Condition predicate)
    {
        var original = predicate.Node switch
        {
            RowCompareNode row => (ComparisonKind?)row.Comparison,
            CompareNode scalar => scalar.Comparison,
            _ => null
        };
        if (original is not (ComparisonKind.Ge or ComparisonKind.Gt or ComparisonKind.Le or ComparisonKind.Lt))
            return predicate.Swap();
        var op = original switch
        {
            ComparisonKind.Ge => ComparisonKind.Le,
            ComparisonKind.Gt => ComparisonKind.Lt,
            ComparisonKind.Le => ComparisonKind.Ge,
            _ => ComparisonKind.Gt
        };
        SqlNode swapped = predicate.Node is RowCompareNode rowSource
            ? rowSource with { Comparison = op, Left = rowSource.Right, Right = rowSource.Left }
            : ((CompareNode)predicate.Node) with { Comparison = op, Left = ((CompareNode)predicate.Node).Right, Right = ((CompareNode)predicate.Node).Left };
        return new(swapped, predicate.Captured);
    }

    /// <summary>Reads the complete, original query of a multiset, retaining all SQL structure and captures.</summary>
    public static SqlMultisetSource<T> GetMultisetSource<T>(this Field<ImmutableArray<T>> field) =>
        SqlSemanticBuilder.Unalias(field.Node) is NestedMultisetNode source ? new(source, field.Captured) : throw InvalidOperand("Multiset");

    private static SqlRowOperand Items(ImmutableArray<ProjectionItem> items, ParameterValues values) =>
        new([.. items.Select(i => i.Expression)], [.. items.Select(i => i.Type)], values);
    private static KordaOrmException InvalidOperand(string role) =>
        new("KORM-QUERY-002", "Row." + role, "The requested row-model operand is unavailable on this expression.");
}
