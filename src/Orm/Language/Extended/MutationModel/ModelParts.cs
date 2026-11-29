using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A SQL expression from a mutation model, with its physical type and frozen inputs.</summary>
public sealed class MutationField
{
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    /// <summary>The physical type of this expression.</summary>
    public SqlTypeDescriptor Type { get; }
    /// <summary>The unqualified identifier when the expression is a physical column.</summary>
    public SqlName? ColumnName => (Node as ColumnNode)?.Name;
    internal MutationField(SqlNode node, SqlTypeDescriptor type, ParameterValues captured) =>
        (Node, Type, Captured) = (node, type, MutationModel.Captures(node, captured));

    /// <summary>Wraps a field without evaluating it.</summary>
    public static MutationField From(IField field)
    {
        var payload = QueryProjection.Payload(field);
        return new(payload.Node, field.TypeDescriptor, payload.Captured);
    }

    /// <summary>Recovers a typed field after validating the complete SQL descriptor.</summary>
    public Field<T> AsField<T>(SqlType<T> type)
    {
        DmlValidator.RequireType(Type, type.Descriptor, "MutationField");
        return new(type, Node, Captured);
    }
}

/// <summary>An ordered mutation sort expression, including direction and null placement.</summary>
public sealed class MutationSort
{
    internal SortNode Node { get; }
    /// <summary>The original expression.</summary>
    public MutationField Field { get; }
    /// <summary>The sort direction.</summary>
    public SortDirection Direction => Node.Direction;
    /// <summary>The requested null ordering.</summary>
    public NullOrder Nulls => Node.Nulls;
    internal MutationSort(SortNode node, ParameterValues captured)
    {
        Node = node;
        var type = node.Type ?? SqlSemanticBuilder.RelationalFieldType(node.Expression) ??
            throw DmlValidator.Invalid("MutationSort", "The sort field must have a declared SQL descriptor.");
        Field = new(node.Expression, type, captured);
    }

    /// <summary>Wraps a declared sort term.</summary>
    public static MutationSort From(SortField key)
    {
        var f = MutationField.From(key.Field);
        var (nodes, _) = QueryOperations.OrderTerms([key]);
        return new(nodes[0], f.Captured);
    }
}

/// <summary>An ordered scalar or row assignment in a mutation.</summary>
public sealed class MutationAssignment
{
    internal UpdateAssignment Node { get; }
    internal ParameterValues Captured { get; }
    /// <summary>The ordered target fields of this assignment.</summary>
    public ImmutableArray<MutationField> Targets => [.. DmlValidator.AssignedColumns(Node).Select(c => new MutationField(c, c.Type, ParameterValues.Empty))];
    /// <summary>Whether this assignment takes its values from one result-producing SELECT.</summary>
    public bool UsesSelect => Node.Value is QueryNode;
    /// <summary>The original query source of a whole-row assignment, when present.</summary>
    public MutationSelect? Select => Node.Value is QueryNode query ? new(query, Captured) : null;
    /// <summary>The ordered scalar expressions for a direct assignment or explicit row constructor.</summary>
    public ImmutableArray<MutationField> Values
    {
        get
        {
            if (UsesSelect) return [];
            var targets = Targets;
            var values = Node.Value is RowValueNode row ? row.Items : [Node.Value];
            return [.. values.Select((n, i) => new MutationField(n, targets[i].Type, Captured))];
        }
    }
    internal MutationAssignment(UpdateAssignment node, ParameterValues values) =>
        (Node, Captured) = (node, MutationModel.Captures(node.Value, values));
    /// <summary>Wraps a typed scalar assignment.</summary>
    public static MutationAssignment From(Assignment value) => new(value.Node, value.Captured);
}

/// <summary>Reads and replaces immutable components of typed mutation statements.</summary>
public static partial class MutationModel
{
    internal static ParameterValues Captures(SqlNode node, ParameterValues values) => values.SelectCaptured(Slots(node));

    private static IEnumerable<SlotId> Slots(SqlNode node)
    {
        if (node is ParameterNode p) yield return p.Slot;
        if (node is InNode list) yield return list.ListSlot;
        foreach (var child in QueryExpressions.Children(node))
            foreach (var slot in Slots(child)) yield return slot;
    }

    internal static ParameterValues ReplaceInputs(SqlNode retained, ParameterValues previous, IEnumerable<ParameterValues> added)
    {
        var values = Captures(retained, previous);
        foreach (var input in added) values = ParameterValues.MergeCaptured(values, input);
        return values;
    }

    private static Table Physical(TableNode n) => new(n.Relation, n.Name, n.Alias, n.Keys);
    private sealed class Source(RelationId id, SqlNode n, ParameterValues v) : TableLike(id, n, v);
    private sealed class Definition(CteDefinitionNode n, ParameterValues v) : Cte(n, v);

    internal static TableLike ModelSource(SqlNode node, ParameterValues captured)
    {
        if (node is TableNode table) return new Table(table);
        if (node is JoinedRelationNode group) return new JoinedTable(group, Captures(node, captured));
        var id = node switch
        {
            CteReferenceNode n => n.Relation,
            DerivedTableNode n => n.Relation,
            TableFunctionNode n => n.Relation,
            RelationDecorationNode n => n.Relation,
            SqlFragmentTableNode n => n.Relation,
            JsonTableNode n => n.Relation,
            XmlTableNode n => n.Relation,
            _ => throw DmlValidator.Invalid("MutationSource", "A mutation source must be a relation.")
        };
        return new Source(id, node, Captures(node, captured));
    }

    /// <summary>Gets the WITH prefix and the values owned by its declarations, or null for a statement without WITH.</summary>
    public static WithClause? GetWith(this Mutation command)
    {
        var nodes = DmlValidator.Ctes(command.Node);
        if (nodes.IsEmpty) return null;
        var handles = nodes.Select(n => (Cte)new Definition(n, Captures(n, command.Captured))).ToImmutableArray();
        var values = ParameterValues.Empty;
        foreach (var cte in handles) values = ParameterValues.MergeCaptured(values, cte.Captured);
        return new WithClause(nodes[0].ExplicitRecursiveKeyword, handles, nodes, values);
    }

    private static Condition? Predicate(SqlNode? n, ParameterValues v) => n is null ? null : new(n, Captures(n, v));
    private static DmlNode WithoutReturning(DmlNode node) => node switch
    {
        InsertNode n => n with { Returning = null },
        UpdateNode n => n with { Returning = null },
        DeleteNode n => n with { Returning = null },
        MergeNode n => n with { Returning = null },
        _ => throw DmlValidator.Invalid("Returning", "Expected a returnable mutation.")
    };

    /// <summary>Gets the declared projection, including its physical order, aliases and conversions.</summary>
    public static Projection<T> GetReturning<T>(this ReturningMutation<T> command) => command.Projection;

    /// <summary>Replaces the projection, discarding removed projection captures.</summary>
    public static ReturningMutation<TNew> WithReturning<T, TNew>(this ReturningMutation<T> command, Projection<TNew> projection)
    {
        var body = WithoutReturning(command.Node);
        var result = SqlSemanticBuilder.Returning(body, QueryProjection.Items(projection));
        return new(result, ReplaceInputs(body, command.Captured, [projection.Captured]), projection);
    }
}
