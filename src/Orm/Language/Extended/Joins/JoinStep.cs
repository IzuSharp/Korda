using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A parenthesized join whose unaliased inputs retain their lexical column identities.</summary>
public sealed class JoinedTable : TableLike
{
    internal bool OmittedJoinCondition { get; }
    internal JoinedRelationNode Group => !OmittedJoinCondition && Node is JoinedRelationNode group ? group :
        throw new KordaOrmException("KORM-QUERY-002", "Join.Model", "A relation remaining after optional join omission has no join model.");

    internal JoinedTable(TableLike remaining) : base(remaining.Id, remaining.Node, remaining.Captured) =>
        OmittedJoinCondition = true;

    internal JoinedTable(JoinedRelationNode group, ParameterValues captured) : base(RelationId.Allocate(), group, captured) { }

    /// <summary>Introduces a new relation name and exposes only the declared projection.</summary>
    public DerivedTable<T> As<T>(string alias, Projection<T> projection) => Sql.Select(projection).From(this).AsTable(alias);
}

/// <summary>A qualified join awaiting its ON, USING or declared foreign key.</summary>
public sealed class JoinOnStep<TResult>
{
    private readonly SelectNode prefix;
    private readonly TableLike right;
    private readonly JoinKind kind;
    private readonly Func<SelectNode, ParameterValues, TResult> complete;
    private readonly ImmutableArray<SqlConstraint> keys;
    private readonly JoinHint? hint;
    private readonly Func<TResult>? omitted;

    internal JoinOnStep(SelectNode prefix, TableLike right, JoinKind kind,
        Func<SelectNode, ParameterValues, TResult> complete, ImmutableArray<SqlConstraint> keys = default, JoinHint? hint = null,
        Func<TResult>? omitted = null)
    {
        ArgumentNullException.ThrowIfNull(right);
        JoinModel.ValidateHint(hint);
        this.hint = hint;
        this.omitted = omitted;
        (this.prefix, this.right, this.kind, this.complete) = (prefix, right, kind, complete);
        this.keys = keys.IsDefault ? [] : keys;
    }

    private TResult Finish(SelectNode select, ParameterValues captured)
    {
        if (hint.HasValue) select = select with { Joins = select.Joins.SetItem(select.Joins.Length - 1, select.Joins[^1] with { Hint = hint }) };
        return complete(select, captured);
    }

    /// <summary>Completes an optional qualification using the declared key, APPLY policy, or unconditional match.</summary>
    public TResult Complete() => omitted is not null ? omitted() : kind.Correlated() ? On(Sql.True()) : !kind.Qualified() ? Unqualified() :
        keys.IsEmpty ? On(Sql.True()) : OnKey();

    internal TResult Unqualified() => omitted is not null ? omitted() : Finish(SqlSemanticBuilder.AppendJoin(prefix, right.Node, kind, null), right.Captured);

    /// <summary>Completes the join with a predicate in the combined left and right scopes.</summary>
    public TResult On(Condition predicate)
    {
        if (omitted is not null) return omitted();
        ArgumentNullException.ThrowIfNull(predicate);
        return Finish(SqlSemanticBuilder.AppendJoin(prefix, right.Node, kind, predicate.Node),
            ParameterValues.MergeCaptured(right.Captured, predicate.Captured));
    }

    /// <summary>Conjoins the conditions in their declared order.</summary>
    public TResult On(params Condition[] predicates) => omitted is not null ? omitted() : On(Sql.And(predicates));

    /// <summary>Uses a Boolean field as the join predicate.</summary>
    public TResult On(Field<bool> predicate) => On(Sql.Condition(predicate));

    /// <summary>Preserves SQL UNKNOWN for a nullable Boolean predicate.</summary>
    public TResult On(Field<bool?> predicate) => On(Sql.Condition(predicate));

    /// <summary>Uses a declared SQL predicate fragment.</summary>
    public TResult On(SqlFragment predicate) => On(predicate.AsCondition());

    /// <summary>Uses profile-specific predicate text with typed child expressions.</summary>
    public TResult On(SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        On(Sql.Fragment(profile, text, children));

    /// <summary>Uses an ordered list of corresponding columns from the two operands.</summary>
    public TResult Using(params JoinColumnPair[] columns) =>
        omitted is not null ? omitted() : Finish(SqlSemanticBuilder.JoinUsing(prefix, right, kind, columns), right.Captured);

    /// <summary>Freezes the ordered collection of corresponding columns.</summary>
    public TResult Using(IEnumerable<JoinColumnPair> columns) => omitted is not null ? omitted() : Using(columns.ToArray());

    /// <summary>Resolves exactly one declared foreign key between the operands.</summary>
    public TResult OnKey(params SqlConstraint[] candidates)
    {
        if (omitted is not null) return omitted();
        if (right.Node is not TableNode table)
            throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "Key resolution requires a physical right table.");
        return Finish(SqlSemanticBuilder.JoinOnKey(prefix, table, kind, [.. keys, .. candidates]), right.Captured);
    }

    /// <summary>Resolves a declared key by its foreign-key column identities.</summary>
    public TResult OnKeyFields(params IField[] columns)
    {
        if (omitted is not null) return omitted();
        var fields = columns.Select(AsteriskOperations.Column).ToArray();
        if (fields.Length == 0 || fields.Select(f => (f.Relation, f.Name.Segments[^1])).Distinct().Count() != fields.Length)
            throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "Supply distinct foreign-key columns.");
        if (right.Node is not TableNode rightTable)
            throw new KordaOrmException("KORM-QUERY-002", "Join.OnKey", "Key resolution requires a physical right table.");
        var sources = SqlSemanticBuilder.PhysicalJoinPrefix(prefix).Append(rightTable).ToArray();
        var matching = keys.Where(candidate => fields.All(field =>
            sources.Any(table => table.Relation == field.Relation && (table.Relation == candidate.Node.SourceRelation ||
                table.DeclarationRelation == candidate.Node.SourceRelation)) &&
            candidate.Node.Columns.Any(name => name.Segments[^1] == field.Name.Segments[^1]))).ToArray();
        var exact = matching.Where(key => key.Node.Columns.Length == fields.Length).ToArray();
        var selected = exact.Length > 0 ? exact : matching;
        return Finish(SqlSemanticBuilder.JoinOnKey(prefix, rightTable, kind, selected), right.Captured);
    }
}

/// <summary>A physical endpoint and the foreign-key declarations available for resolving a join path.</summary>
public sealed class JoinPath
{
    /// <summary>The physical table to which this relationship leads.</summary>
    public Table Endpoint { get; }
    internal ImmutableArray<SqlConstraint> Keys { get; }

    /// <summary>Declares the endpoint and candidate relationships without reading database metadata.</summary>
    public JoinPath(Table endpoint, params SqlConstraint[] keys)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Length == 0 || keys.Any(key => key is null || key.Node.Kind != DdlConstraintKind.ForeignKey ||
                (key.Node.SourceRelation != endpoint.Id && key.Node.ReferencedRelation != endpoint.Id &&
                    key.Node.SourceRelation != (endpoint.Node.DeclarationRelation ?? endpoint.Id) &&
                    key.Node.ReferencedRelation != (endpoint.Node.DeclarationRelation ?? endpoint.Id))))
            throw new KordaOrmException("KORM-QUERY-002", "Join.Path", "Each declared foreign key must connect to the endpoint.");
        (Endpoint, Keys) = (endpoint, [.. keys]);
    }
}

/// <summary>Builds immutable joined tables and staged SELECT joins.</summary>
public static partial class JoinOperations
{
    private static JoinOnStep<Query<T>> Step<T>(Query<T> query, TableLike right, JoinKind kind,
        ImmutableArray<SqlConstraint> keys = default, JoinHint? hint = null)
    {
        var omitted = QueryOperations.OmitJoin(query, right);
        return new(QueryOperations.RequireSelect(query.Node, "Join"), right, kind,
            (node, added) => QueryOperations.Replace(query, node, added), keys, hint,
            omitted is null ? null : () => omitted);
    }

    private static JoinOnStep<JoinedTable> Step(TableLike left, TableLike right, JoinKind kind,
        ImmutableArray<SqlConstraint> keys = default, JoinHint? hint = null)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        var remaining = left.Node is NoTableNode ? right : right.Node is NoTableNode ? left : null;
        var prefix = SqlSemanticBuilder.Select([], left.Node, [], null, [], null, [], null, [], null, null, new(SelectDistinctKind.All, []), [], null);
        return new(prefix, right, kind, (node, added) =>
            new(new(left.Node, node.Joins[^1]), ParameterValues.MergeCaptured(left.Captured, added)), keys, hint,
            remaining is null ? null : () => new JoinedTable(remaining));
    }

    private static Query<T> Append<T>(Query<T> query, Condition predicate, bool disjoin)
    {
        if (query.OmittedJoinCondition) return query;
        var select = QueryOperations.RequireSelect(query.Node, "Join.On");
        if (select.Joins.IsEmpty) throw MissingPredicate();
        return QueryOperations.Replace(query, select with
        {
            Joins = select.Joins.SetItem(select.Joins.Length - 1, Extend(select.Joins[^1], predicate, disjoin))
        }, predicate.Captured);
    }

    private static JoinedTable Append(JoinedTable table, Condition predicate, bool disjoin) =>
        table.OmittedJoinCondition ? table : new(table.Group with { Join = Extend(table.Group.Join, predicate, disjoin) },
            ParameterValues.MergeCaptured(table.Captured, predicate.Captured));

    private static JoinNode Extend(JoinNode join, Condition predicate, bool disjoin)
    {
        var on = join.On ?? join.Constraint?.Predicate ?? throw MissingPredicate();
        return join with { On = SqlSemanticBuilder.CombineTruth(disjoin ? BooleanKind.Or : BooleanKind.And, on, predicate.Node),
            Constraint = null };
    }

    private static KordaOrmException MissingPredicate() =>
        new("KORM-QUERY-002", "Join.On", "Extending a join predicate requires a preceding ON or resolved key.");
}
