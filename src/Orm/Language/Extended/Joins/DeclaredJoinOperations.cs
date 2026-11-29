using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class JoinOperations
{
    /// <summary>Specifies the kind and requested physical algorithm of a SELECT join.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, TableLike right, JoinKind kind, JoinHint? hint) =>
        Step(query, right, kind, hint: hint);
    /// <summary>Specifies the kind and requested physical algorithm of a joined table.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, TableLike right, JoinKind kind, JoinHint? hint) =>
        Step(left, right, kind, hint: hint);

    /// <summary>Appends a join with the conjunction of the given conditions.</summary>
    public static Query<T> AddJoin<T>(this Query<T> query, TableLike right, params Condition[] predicates) =>
        AddJoin(query, right, JoinKind.Inner, null, predicates);
    /// <summary>Appends a join of the given kind with a conjunctive predicate.</summary>
    public static Query<T> AddJoin<T>(this Query<T> query, TableLike right, JoinKind kind, params Condition[] predicates) =>
        AddJoin(query, right, kind, null, predicates);
    /// <summary>Appends a join with an explicit kind, physical algorithm and conjunction.</summary>
    public static Query<T> AddJoin<T>(this Query<T> query, TableLike right, JoinKind kind, JoinHint? hint, params Condition[] predicates)
    {
        var step = Step(query, right, kind, hint: hint);
        if (kind.Qualified()) return step.On(predicates);
        if (predicates.Length != 0) throw new KordaOrmException("KORM-QUERY-002", "Join", "This join kind does not accept a qualification.");
        return step.Complete();
    }
    /// <summary>Appends an inner join using an ordered collection of common columns.</summary>
    public static Query<T> AddJoinUsing<T>(this Query<T> query, TableLike right, IEnumerable<JoinColumnPair> columns) =>
        AddJoinUsing(query, right, JoinKind.Inner, null, columns);
    /// <summary>Appends the specified join using a collection of common columns.</summary>
    public static Query<T> AddJoinUsing<T>(this Query<T> query, TableLike right, JoinKind kind, IEnumerable<JoinColumnPair> columns) =>
        AddJoinUsing(query, right, kind, null, columns);
    /// <summary>Appends the specified join using common columns and a requested algorithm.</summary>
    public static Query<T> AddJoinUsing<T>(this Query<T> query, TableLike right, JoinKind kind, JoinHint? hint, IEnumerable<JoinColumnPair> columns) =>
        Step(query, right, kind, hint: hint).Using(columns);
    /// <summary>Uses the single foreign-key relationship supplied for a table path.</summary>
    public static Query<T> AddJoinOnKey<T>(this Query<T> query, JoinPath path, JoinKind kind, JoinHint? hint = null) =>
        Step(query, path.Endpoint, kind, path.Keys, hint).OnKey();
    /// <summary>Resolves a foreign key using the ordered physical fields of the child table.</summary>
    public static Query<T> AddJoinOnKeyFields<T>(this Query<T> query, JoinPath path, JoinKind kind, JoinHint? hint, params IField[] fields) =>
        Step(query, path.Endpoint, kind, path.Keys, hint).OnKeyFields(fields);
    /// <summary>Resolves a foreign key using the physical fields of the child table.</summary>
    public static Query<T> AddJoinOnKeyFields<T>(this Query<T> query, JoinPath path, JoinKind kind, params IField[] fields) =>
        AddJoinOnKeyFields(query, path, kind, null, fields);
    /// <summary>Appends a join using a specific declared foreign key.</summary>
    public static Query<T> AddJoinOnKey<T>(this Query<T> query, Table right, JoinKind kind, SqlConstraint key, JoinHint? hint = null) =>
        Step(query, right, kind, hint: hint).OnKey(key);
    /// <summary>Opens a join stage with the candidate relationships for key-field resolution.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, JoinPath path, JoinKind kind) =>
        Step(query, path.Endpoint, kind, path.Keys);
    /// <summary>Opens a grouped join stage with declared relationships for key-field resolution.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, JoinPath path, JoinKind kind) =>
        Step(left, path.Endpoint, kind, path.Keys);

    /// <summary>Freezes the DISTINCT ON keys from an ordered collection.</summary>
    public static Query<T> DistinctOn<T>(this Query<T> query, IEnumerable<IField> fields) => query.DistinctOn(fields.ToArray());
    /// <summary>Supplies the DISTINCT ON key list.</summary>
    public static Query<T> OnDistinct<T>(this Query<T> query, params IField[] fields) => query.DistinctOn(fields);
    /// <summary>Supplies the DISTINCT ON keys from an ordered collection.</summary>
    public static Query<T> OnDistinct<T>(this Query<T> query, IEnumerable<IField> fields) => query.DistinctOn(fields.ToArray());

    /// <summary>Applies a USE INDEX hint for General table access.</summary>
    public static Table UseIndex(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Use, IndexHintScope.General, indexes);

    /// <summary>Applies a USE INDEX hint for Join table access.</summary>
    public static Table UseIndexForJoin(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Use, IndexHintScope.Join, indexes);

    /// <summary>Applies a USE INDEX hint for OrderBy table access.</summary>
    public static Table UseIndexForOrderBy(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Use, IndexHintScope.OrderBy, indexes);

    /// <summary>Applies a USE INDEX hint for GroupBy table access.</summary>
    public static Table UseIndexForGroupBy(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Use, IndexHintScope.GroupBy, indexes);

    /// <summary>Applies a IGNORE INDEX hint for General table access.</summary>
    public static Table IgnoreIndex(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Ignore, IndexHintScope.General, indexes);

    /// <summary>Applies a IGNORE INDEX hint for Join table access.</summary>
    public static Table IgnoreIndexForJoin(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Ignore, IndexHintScope.Join, indexes);

    /// <summary>Applies a IGNORE INDEX hint for OrderBy table access.</summary>
    public static Table IgnoreIndexForOrderBy(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Ignore, IndexHintScope.OrderBy, indexes);

    /// <summary>Applies a IGNORE INDEX hint for GroupBy table access.</summary>
    public static Table IgnoreIndexForGroupBy(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Ignore, IndexHintScope.GroupBy, indexes);

    /// <summary>Applies a FORCE INDEX hint for General table access.</summary>
    public static Table ForceIndex(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Force, IndexHintScope.General, indexes);

    /// <summary>Applies a FORCE INDEX hint for Join table access.</summary>
    public static Table ForceIndexForJoin(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Force, IndexHintScope.Join, indexes);

    /// <summary>Applies a FORCE INDEX hint for OrderBy table access.</summary>
    public static Table ForceIndexForOrderBy(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Force, IndexHintScope.OrderBy, indexes);

    /// <summary>Applies a FORCE INDEX hint for GroupBy table access.</summary>
    public static Table ForceIndexForGroupBy(this Table table, params string[] indexes) =>
        AddIndexHint(table, IndexHintKind.Force, IndexHintScope.GroupBy, indexes);

    private static Table AddIndexHint(Table table, IndexHintKind kind, IndexHintScope scope, string[] indexes)
    {
        ArgumentNullException.ThrowIfNull(indexes);
        if (indexes.Length == 0 && kind != IndexHintKind.Use)
            throw new KordaOrmException("KORM-QUERY-002", "IndexHint", "FORCE and IGNORE require at least one index identifier.");
        var names = indexes.Select(i => new SqlName([i])).ToImmutableArray();
        return new(table.Node with { IndexHints = table.Node.IndexHints.Add(new(kind, scope, names)) });
    }
}
