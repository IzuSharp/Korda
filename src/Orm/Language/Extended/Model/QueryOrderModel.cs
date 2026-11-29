// Adapted from jOOQ 3.21.10 AbstractField, SortFieldImpl and SelectQueryImpl.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Immutable ordering and pagination operands of a SELECT or set operation.</summary>
public static class QueryOrderModel
{
    /// <summary>Reads this query block's ordered keys and their individual captured values.</summary>
    public static ImmutableArray<SqlSortOperand> GetOrderBy<T>(this Query<T> query) =>
        [.. Keys(query.Node).Select(key => new SqlSortOperand(key, query.Captured))];

    /// <summary>Replaces the ordered keys, discarding captures that the rewritten query no longer uses.</summary>
    public static Query<T> WithOrderBy<T>(this Query<T> query, IEnumerable<SortField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var (order, captures) = QueryOperations.OrderTerms([.. fields]);
        return SetOrder(query, order, captures);
    }

    /// <summary>Appends the ordered keys to the existing ordering.</summary>
    public static Query<T> AddOrderBy<T>(this Query<T> query, params SortField[] fields)
    {
        var (order, captures) = QueryOperations.OrderTerms(fields);
        return SetOrder(query, Keys(query.Node).AddRange(order), captures);
    }

    /// <summary>Appends an ordered collection of keys.</summary>
    public static Query<T> AddOrderBy<T>(this Query<T> query, IEnumerable<SortField> fields) =>
        query.AddOrderBy(fields.ToArray());

    /// <summary>Replaces the output ordering with the supplied collection.</summary>
    public static Query<T> OrderBy<T>(this Query<T> query, IEnumerable<SortField> fields) => query.WithOrderBy(fields);

    /// <summary>Reads the row-limit operand, when one is present.</summary>
    public static SqlFieldOperand? GetLimit<T>(this Query<T> query) => ReadPage(query, offset: false);

    /// <summary>Reads the offset operand, when one is present.</summary>
    public static SqlFieldOperand? GetOffset<T>(this Query<T> query) => ReadPage(query, offset: true);

    /// <summary>Replaces the row limit. Clearing it also clears the percentage and tie policies.</summary>
    public static Query<T> WithLimit<T>(this Query<T> query, IField? count) => SetPage(query, count, false);

    /// <summary>Replaces or clears the offset without affecting the row limit.</summary>
    public static Query<T> WithOffset<T>(this Query<T> query, IField? count) => SetPage(query, count, true);

    /// <summary>Sets the offset and number of rows on the same query block.</summary>
    public static Query<T> Limit<T>(this Query<T> query, PageCount offset, PageCount count) =>
        query.WithOffset((offset ?? throw new ArgumentNullException(nameof(offset))).Field)
             .WithLimit((count ?? throw new ArgumentNullException(nameof(count))).Field);

    private static SqlFieldOperand? ReadPage<T>(Query<T> query, bool offset)
    {
        var node = query.Node switch
        {
            SelectNode s => offset ? s.Offset : s.Limit,
            SetNode s => offset ? s.Offset : s.Limit,
            _ => throw Unsupported()
        };
        return node is null ? null : new(node, query.Captured);
    }

    private static Query<T> SetPage<T>(Query<T> query, IField? count, bool offset)
    {
        if (count is IFieldPayload { Node: LiteralNode { IsOmittedField: true } }) count = null;
        var field = count is null ? null : QueryProjection.Payload(count);
        var node = field is not null ? SqlSemanticBuilder.Page(query.Node, field.Node, offset) : query.Node switch
        {
            SelectNode s => offset ? s with { Offset = null } : s with { Limit = null, LimitPercent = false, LimitWithTies = false },
            SetNode s => offset ? s with { Offset = null } : s with { Limit = null, LimitPercent = false, LimitWithTies = false },
            _ => throw Unsupported()
        };
        if (query.GetLimitPercent() && count is not null && !offset)
            node = SqlSemanticBuilder.Fetch(node, true, query.GetLimitWithTies());
        return Rebuild(query, node, field?.Captured ?? ParameterValues.Empty);
    }

    private static ImmutableArray<SortNode> Keys(QueryNode node) => node switch
    {
        SelectNode s => s.OrderBy, SetNode s => s.OrderBy, _ => throw Unsupported()
    };

    private static KordaOrmException Unsupported() => new("KORM-QUERY-001", "Query.Tail",
        "Apply ordering and pagination to a SELECT or a set operation.");

    internal static Query<T> SetOrder<T>(Query<T> query, ImmutableArray<SortNode> order, ParameterValues captures)
    {
        if (order.IsEmpty && query.GetLimitWithTies())
            throw new KordaOrmException("KORM-QUERY-002", "OrderBy", "WITH TIES requires an explicit ordering.");
        return Rebuild(query, SqlSemanticBuilder.OrderBy(query.Node, order), captures);
    }

    internal static Query<T> Rebuild<T>(Query<T> query, QueryNode node, ParameterValues added)
    {
        var slots = QueryExpressions.CapturedSlots(node).ToHashSet();
        return new(query.Projection, node, ParameterValues.MergeCaptured(query.Captured.SelectCaptured(slots), added.SelectCaptured(slots)));
    }
}

/// <summary>A nonnegative integer literal or bound integer operand used for a query page.</summary>
public sealed class PageCount
{
    internal IField Field { get; }
    private PageCount(IField field) => Field = field ?? throw new ArgumentNullException(nameof(field));
    /// <summary>Freezes an Int32 row count.</summary>
    public static implicit operator PageCount(int value) => value < 0 ? throw Negative() : new(Sql.Value(value, SqlTypes.Int32));
    /// <summary>Freezes an Int64 row count.</summary>
    public static implicit operator PageCount(long value) => value < 0 ? throw Negative() : new(Sql.Value(value, SqlTypes.Int64));
    /// <summary>Uses an Int32 row-count operand.</summary>
    public static implicit operator PageCount(Field<int> field) => new(field);
    /// <summary>Uses an Int64 row-count operand.</summary>
    public static implicit operator PageCount(Field<long> field) => new(field);
    private static ArgumentOutOfRangeException Negative() =>
        Diagnostics.Range("KORM-QUERY-001", "value", "A row count must be nonnegative.");
}
