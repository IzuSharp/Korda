namespace Korda.Orm.Execution;

/// <summary>Opens typed result sequences directly from one provider command.</summary>
public static class ExecutionResultExtensions
{
    /// <summary>Reads an ordered sequence of rowsets from a single command.</summary>
    public static ResultReader QueryMultiple(this ExecutionCommand command, OrmSession session)
        => Single(command).QueryMultiple(session, new(BatchTransport.Sequential));

    /// <summary>Reads an ordered sequence of rowsets from a single command.</summary>
    public static Task<ResultReader> QueryMultipleAsync(this ExecutionCommand command, OrmSession session, CancellationToken cancellationToken = default)
        => Single(command).QueryMultipleAsync(session, new(BatchTransport.Sequential), cancellationToken);

    /// <summary>Reads 2 rowsets from a single command.</summary>
    public static (List<T1>, List<T2>) QueryMultiple<T1, T2>(this ExecutionCommand command, OrmSession session)
        => Single(command).QueryMultiple<T1, T2>(session, new(BatchTransport.Sequential));

    /// <summary>Reads 2 rowsets from a single command.</summary>
    public static Task<(List<T1>, List<T2>)> QueryMultipleAsync<T1, T2>(this ExecutionCommand command, OrmSession session, CancellationToken cancellationToken = default)
        => Single(command).QueryMultipleAsync<T1, T2>(session, new(BatchTransport.Sequential), cancellationToken);

    /// <summary>Reads 3 rowsets from a single command.</summary>
    public static (List<T1>, List<T2>, List<T3>) QueryMultiple<T1, T2, T3>(this ExecutionCommand command, OrmSession session)
        => Single(command).QueryMultiple<T1, T2, T3>(session, new(BatchTransport.Sequential));

    /// <summary>Reads 3 rowsets from a single command.</summary>
    public static Task<(List<T1>, List<T2>, List<T3>)> QueryMultipleAsync<T1, T2, T3>(this ExecutionCommand command, OrmSession session, CancellationToken cancellationToken = default)
        => Single(command).QueryMultipleAsync<T1, T2, T3>(session, new(BatchTransport.Sequential), cancellationToken);

    private static BatchPlan Single(ExecutionCommand command) => BatchPlan.Create(ExecutionArgument.NotNull(command));
}
