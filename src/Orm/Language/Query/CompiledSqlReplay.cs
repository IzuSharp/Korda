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
        return ApplyPage(query, slot, in count, offset);
    }

    /// <summary>Replays an already captured page with the slot allocated at the original clause.</summary>
    public static Query<T> ApplyCapturedPage<T>(Query<T> query, Param<int> slot, in CapturedParameter<int> count, bool offset)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(slot);
        RequirePageCount(in count);
        if (slot.Type.Descriptor != count.Type.Descriptor) throw Diagnostics.Conflict();
        return ApplyPage(query, slot, in count, offset);
    }

    private static Query<T> ApplyPage<T>(Query<T> query, Param<int> slot, in CapturedParameter<int> count, bool offset) =>
        QueryOrderModel.Rebuild(query, SqlSemanticBuilder.Page(query.Node,
            SqlSemanticBuilder.Parameter(slot.Id, slot.Type.Descriptor), offset), ParameterValues.FromCaptured(slot, count));
}
