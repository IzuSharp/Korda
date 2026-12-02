namespace Korda.Orm.Compilation;

public static partial class CompiledSqlReplay
{
    /// <summary>Applies a mutation limit frozen at the compiled source operation.</summary>
    public static UpdateBuilder Limit(UpdateBuilder command, in CapturedParameter<int> count) =>
        command.Limit(FrozenLimit(RequireMutationLimit(count)));

    /// <summary>Applies a mutation limit frozen at the compiled source operation.</summary>
    public static UpdateBuilder Limit(UpdateBuilder command, in CapturedParameter<long> count) =>
        command.Limit(FrozenLimit(RequireMutationLimit(count)));

    /// <summary>Applies a mutation limit frozen at the compiled source operation.</summary>
    public static DeleteBuilder Limit(DeleteBuilder command, in CapturedParameter<int> count) =>
        command.Limit(FrozenLimit(RequireMutationLimit(count)));

    /// <summary>Applies a mutation limit frozen at the compiled source operation.</summary>
    public static DeleteBuilder Limit(DeleteBuilder command, in CapturedParameter<long> count) =>
        command.Limit(FrozenLimit(RequireMutationLimit(count)));

    /// <summary>Validates a frozen Int32 mutation limit at its original builder call.</summary>
    public static CapturedParameter<int> RequireMutationLimit(in CapturedParameter<int> count) =>
        RequireCount(count, SqlTypes.Int32, static value => value < 0);

    /// <summary>Validates a frozen Int64 mutation limit at its original builder call.</summary>
    public static CapturedParameter<long> RequireMutationLimit(in CapturedParameter<long> count) =>
        RequireCount(count, SqlTypes.Int64, static value => value < 0);

    private static CapturedParameter<T> RequireCount<T>(in CapturedParameter<T> count, SqlType<T> expected, Func<T, bool> negative)
    {
        if (!count.IsInitialized) throw Diagnostics.Missing();
        if (count.Type.Descriptor != expected.Descriptor) throw Diagnostics.Conflict();
        if (negative(count.Value)) throw Diagnostics.Range("KORM-QUERY-001", nameof(count), "A row count must be nonnegative.");
        return count;
    }

    private static Field<T> FrozenLimit<T>(in CapturedParameter<T> count)
    {
        var slot = new Param<T>("limit", count.Type);
        return new(count.Type, SqlSemanticBuilder.Parameter(slot.Id, count.Type.Descriptor),
            ParameterValues.FromCaptured(slot, count));
    }
}
