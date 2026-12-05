using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Builds immutable SELECT clauses while preserving the result type.</summary>
public static partial class QueryOperations
{
    internal static Query<T> Replace<T>(Query<T> query, QueryNode node, ParameterValues? captures = null, ParameterValues? retained = null)
    {
        retained ??= query.Captured;
        var values = captures is null ? retained : ParameterValues.MergeCaptured(retained, captures);
        if (node is SelectNode select)
        {
            var normalized = SqlSemanticBuilder.OmitAbsentSources(select);
            if (!ReferenceEquals(select, normalized))
                return new(query.Projection, normalized, values.SelectCaptured(QueryExpressions.CapturedSlots(normalized)));
        }
        return new(query.Projection, node, values);
    }

    internal static Query<T>? OmitJoin<T>(Query<T> query, TableLike right)
    {
        ArgumentNullException.ThrowIfNull(right);
        var select = RequireSelect(query.Node, "Join");
        if (right.Node is NoTableNode)
            return new(query.Projection, select, query.Captured) { OmittedJoinCondition = true };
        if (!select.OmittedFrom || select.From is not null) return null;
        return new(query.Projection, select with { From = right.Node, OmittedFrom = false },
            ParameterValues.MergeCaptured(query.Captured, right.Captured)) { OmittedJoinCondition = true };
    }

    internal static SelectNode RequireSelect(QueryNode node, string operation) => node as SelectNode
        ?? throw new KordaOrmException("KORM-QUERY-001", operation, "This clause requires a SELECT; apply it to an outer query.");

    /// <summary>Replaces the FROM relation.</summary>
    public static Query<TRow> From<TRow>(this Query<TRow> query, TableLike table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Replace(query, SqlSemanticBuilder.From(query.Node, table.Node), table.Captured);
    }

    /// <summary>Replaces the WHERE condition.</summary>
    public static Query<TRow> Where<TRow>(this Query<TRow> query, Condition condition) =>
        Replace(query, SqlSemanticBuilder.Where(query.Node, condition.Node), condition.Captured);

    /// <summary>Appends a qualified join to the current FROM prefix.</summary>
    public static Query<TRow> Join<TRow>(this Query<TRow> query, TableLike table, Condition on, JoinKind kind = JoinKind.Inner)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(on);
        return OmitJoin(query, table) ?? Replace(query, SqlSemanticBuilder.AppendJoin(query.Node, table.Node, kind, on.Node),
            ParameterValues.MergeCaptured(table.Captured, on.Captured));
    }

    /// <summary>Appends an unqualified Cartesian join.</summary>
    public static Query<T> CrossJoin<T>(this Query<T> query, TableLike table) =>
        OmitJoin(query, table) ?? Replace(query, SqlSemanticBuilder.AppendJoin(query.Node, table.Node, JoinKind.Cross, null), table.Captured);

    /// <summary>Replaces the grouping expressions.</summary>
    public static Query<TRow> GroupBy<TRow>(this Query<TRow> query, params IField[] fields)
    {
        var (nodes, captures) = Fields(fields);
        return GroupingOperations.ReplaceGrouping(query, SqlSemanticBuilder.GroupItems(query.Node, nodes, append: false, distinct: false), captures);
    }

    /// <summary>Replaces the post-group filter.</summary>
    public static Query<TRow> Having<TRow>(this Query<TRow> query, Condition condition) =>
        Replace(query, SqlSemanticBuilder.Having(query.Node, condition.Node), condition.Captured);

    /// <summary>Replaces the post-window filter.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, Condition predicate) =>
        Replace(query, SqlSemanticBuilder.Qualify(query.Node, predicate.Node), predicate.Captured);

    /// <summary>Replaces the output ordering. A compound query orders its own output.</summary>
    public static Query<TRow> OrderBy<TRow>(this Query<TRow> query, params SortField[] fields)
    {
        var (nodes, captures) = OrderTerms(fields);
        return QueryOrderModel.SetOrder(query, nodes, captures);
    }

    internal static (ImmutableArray<SortNode> Nodes, ParameterValues Captures) OrderTerms(SortField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        fields = PreferenceSort.Present(fields);
        var nodes = ImmutableArray.CreateBuilder<SortNode>(fields.Length);
        var captures = ParameterValues.Empty;
        foreach (var field in fields)
        {
            ArgumentNullException.ThrowIfNull(field);
            var payload = QueryProjection.Payload(field.Field);
            if (!Enum.IsDefined(field.Direction) || !Enum.IsDefined(field.Nulls))
                throw Diagnostics.Argument("KORM-QUERY-002", nameof(fields), "Invalid ordering policy.");
            nodes.Add(new(payload.Node, field.Direction, field.Nulls) { Type = field.Field.TypeDescriptor });
            captures = ParameterValues.MergeCaptured(captures, payload.Captured);
        }
        return (nodes.MoveToImmutable(), captures);
    }

    /// <summary>Eliminates duplicate result rows.</summary>
    public static Query<TRow> Distinct<TRow>(this Query<TRow> query) =>
        ReplaceDistinct(query, SqlSemanticBuilder.Distinct(query.Node, new(SelectDistinctKind.Distinct, [])), ParameterValues.Empty);

    /// <summary>Eliminates duplicates using an ordered list of explicit keys.</summary>
    public static Query<T> DistinctOn<T>(this Query<T> query, params IField[] keys)
    {
        var (nodes, captures) = Fields(keys);
        var select = RequireSelect(query.Node, "DistinctOn");
        return ReplaceDistinct(query, SqlSemanticBuilder.Distinct(select, new(SelectDistinctKind.On, nodes)
            { PlainDistinct = select.Distinct.PlainDistinct }), captures);
    }

    private static Query<T> ReplaceDistinct<T>(Query<T> query, SelectNode next, ParameterValues captures)
    {
        var retained = ((SelectNode)query.Node).Distinct.Keys.IsEmpty ? query.Captured :
            query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(next with { Distinct = new(SelectDistinctKind.All, []) }));
        return Replace(query, next, captures, retained);
    }

    /// <summary>Replaces the parameterized row limit, freezing its value immediately.</summary>
    public static Query<TRow> Limit<TRow>(this Query<TRow> query, int count) =>
        Compilation.CompiledSqlReplay.Limit(query, ParameterCapture.NonNegativeInt32(SqlTypes.Int32, count, nameof(count)));

    /// <summary>Sets a nonnegative structural row limit.</summary>
    public static Query<TRow> LimitLiteral<TRow>(this Query<TRow> query, int count)
    {
        if (count < 0) throw Diagnostics.Range("KORM-QUERY-001", nameof(count), "A row limit must be nonnegative.");
        return query.WithLimit(Sql.Literal(count));
    }

    /// <summary>Replaces the parameterized offset, freezing its value immediately.</summary>
    public static Query<TRow> Offset<TRow>(this Query<TRow> query, int count) =>
        Compilation.CompiledSqlReplay.Offset(query, ParameterCapture.NonNegativeInt32(SqlTypes.Int32, count, nameof(count)));

    /// <summary>Requests update locks on the specified physical relations, or on the complete selection.</summary>
    public static Query<T> ForUpdate<T>(this Query<T> query, params TableLike[] of) => WithLock(query, LockStrength.Update, of);

    /// <summary>Requests shared locks on the specified physical relations, or on the complete selection.</summary>
    public static Query<T> ForShare<T>(this Query<T> query, params TableLike[] of) => WithLock(query, LockStrength.Share, of);

    /// <summary>Fails immediately when a requested row lock is unavailable.</summary>
    public static Query<T> NoWait<T>(this Query<T> query) => WithWait(query, LockWait.NoWait);

    /// <summary>Skips rows with an unavailable lock.</summary>
    public static Query<T> SkipLocked<T>(this Query<T> query) => WithWait(query, LockWait.SkipLocked);

    internal static Query<T> WithLock<T>(Query<T> query, LockStrength strength, TableLike[] of)
    {
        ArgumentNullException.ThrowIfNull(of);
        var ids = of.Select(table => table is Table physical ? physical.Id :
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(of), "OF requires local physical tables.")).ToImmutableArray();
        return WithLock(query, strength, ids);
    }

    internal static Query<T> WithLock<T>(Query<T> query, LockStrength strength, ImmutableArray<RelationId> of) =>
        Replace(query, SqlSemanticBuilder.Lock(query.Node, strength, of));

    internal static Query<T> WithWait<T>(Query<T> query, LockWait wait, int? seconds = null, bool replacePolicy = false) =>
        Replace(query, SqlSemanticBuilder.Wait(query.Node, wait, seconds, replacePolicy));

    private static (ImmutableArray<SqlNode> Nodes, ParameterValues Captures) Fields(IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(fields.Length);
        var captures = ParameterValues.Empty;
        foreach (var field in fields)
        {
            var payload = QueryProjection.Payload(field);
            nodes.Add(payload.Node);
            captures = ParameterValues.MergeCaptured(captures, payload.Captured);
        }
        return (nodes.MoveToImmutable(), captures);
    }
}
