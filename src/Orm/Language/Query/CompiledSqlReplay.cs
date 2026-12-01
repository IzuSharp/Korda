namespace Korda.Orm.Compilation;

/// <summary>Replays a compiled query clause using a parameter that was frozen at its source location.</summary>
public static partial class CompiledSqlReplay
{
    /// <summary>Applies an already captured row limit without repeating the caller's snapshot.</summary>
    public static Query<TRow> Limit<TRow>(Query<TRow> query, in CapturedParameter<int> count) =>
        Page(query, count, offset: false);

    /// <summary>Applies an already captured row offset without repeating the caller's snapshot.</summary>
    public static Query<TRow> Offset<TRow>(Query<TRow> query, in CapturedParameter<int> count) =>
        Page(query, count, offset: true);

    /// <summary>Checks an already captured pagination token at the query clause without taking another snapshot.</summary>
    public static CapturedParameter<int> RequirePageCount(in CapturedParameter<int> count)
    {
        if (!count.IsInitialized) throw Diagnostics.Missing();
        if (count.Type.Descriptor != SqlTypes.Int32.Descriptor) throw Diagnostics.Conflict();
        if (count.Value < 0) throw Diagnostics.Range("KORM-QUERY-001", nameof(count), "Pagination requires a nonnegative count.");
        return count;
    }

    private static Query<T> Page<T>(Query<T> query, in CapturedParameter<int> count, bool offset)
    {
        ArgumentNullException.ThrowIfNull(query);
        RequirePageCount(in count);
        var slot = new Param<int>(offset ? "offset" : "limit", count.Type);
        return QueryOrderModel.Rebuild(query, SqlSemanticBuilder.Page(query.Node,
            SqlSemanticBuilder.Parameter(slot.Id, slot.Type.Descriptor), offset), ParameterValues.FromCaptured(slot, count));
    }
}
