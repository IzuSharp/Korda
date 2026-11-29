namespace Korda.Orm;

public static partial class TableAliases
{
    /// <summary>Restricts this relation before it participates in an outer join.</summary>
    public static TableView Where(this TableLike source, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Filter(source, predicate);
    }

    /// <summary>Restricts the relation to the conjunction of the supplied predicates.</summary>
    public static TableView Where(this TableLike source, params Condition[] predicates) =>
        source.Where((IEnumerable<Condition>)predicates);

    /// <summary>Freezes and combines the predicates in enumeration order.</summary>
    public static TableView Where(this TableLike source, IEnumerable<Condition> predicates) =>
        Filter(source, MutationPredicates.Combine(null, ParameterValues.Empty, ConditionOperator.And, predicates));

    /// <summary>Restricts the relation to rows where the SQL Boolean field is true.</summary>
    public static TableView Where(this TableLike source, Field<bool> predicate) => source.Where(Sql.Condition(predicate));

    /// <summary>Retains rows for which the nullable SQL Boolean is true.</summary>
    public static TableView Where(this TableLike source, Field<bool?> predicate) => source.Where(Sql.Condition(predicate));

    /// <summary>Restricts the relation with a declared, profile-specific SQL predicate.</summary>
    public static TableView Where(this TableLike source, SqlFragment predicate) => source.Where(DeclaredSql.Predicate(predicate));

    /// <summary>Restricts the relation with a fixed profile-specific predicate and ordered typed operands.</summary>
    public static TableView Where(this TableLike source, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        source.Where(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied typed fields into a table-local predicate.</summary>
    public static TableView Where(this TableLike source, SqlProfile profile, string text, IField first, params IField[] rest) =>
        source.Where(Sql.Fragment(profile, text, DeclaredSql.FieldParts(first, rest)));

    /// <summary>Retains rows for which the query returns at least one row.</summary>
    public static TableView WhereExists<T>(this TableLike source, Query<T> query) => source.Where(Sql.Exists(query));

    /// <summary>Retains rows for which the supplied relation is nonempty.</summary>
    public static TableView WhereExists(this TableLike source, TableLike table) => source.Where(MutationPredicates.Exists(table));

    /// <summary>Retains rows for which the query returns no rows.</summary>
    public static TableView WhereNotExists<T>(this TableLike source, Query<T> query) => source.Where(Sql.Exists(query).Not());

    /// <summary>Retains rows for which the supplied relation is empty.</summary>
    public static TableView WhereNotExists(this TableLike source, TableLike table) => source.Where(MutationPredicates.Exists(table).Not());

    private static TableView Filter(TableLike source, Condition? predicate)
    {
        var filter = predicate?.Node is NoConditionNode ? null : predicate?.Node;
        var captures = predicate is null ? source.Captured : ParameterValues.MergeCaptured(source.Captured, predicate.Captured);
        if (source.Node is JoinedRelationNode group)
        {
            if (filter is not null && group.Filter is not null)
                filter = SqlSemanticBuilder.Junction(BooleanKind.And, group.Filter, filter);
            return new(group with { Filter = filter ?? group.Filter }, source.Id, captures);
        }
        var query = new TableProjectionNode(source.Node, filter);
        return new(new(query, source.Id, RelationName(source)), SourceShape(source), captures);
    }
}
