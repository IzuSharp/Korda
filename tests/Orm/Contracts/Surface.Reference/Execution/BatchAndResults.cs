using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

public enum BatchTransport { Auto, NativeRequired, Sequential }
public enum BatchTransactionMode { None, Existing, Atomic }
public enum BatchExecutionKind { ProviderBatch, Sequential }
public enum BatchOutcome { Completed, RolledBack, Failed, Unknown }

public sealed record BatchOptions(
    BatchTransport Transport = BatchTransport.Auto,
    BatchTransactionMode? TransactionMode = null,
    int? TimeoutSeconds = null);

public sealed record BatchCommandResult(int Index, int? RecordsAffected);
public sealed record BatchResult(BatchExecutionKind Kind, int? RecordsAffected,
    ImmutableArray<BatchCommandResult> Commands, BatchOutcome Outcome);

public sealed partial class BatchPlan
{
    internal BatchPlan() => throw null!;
    public (List<T1>, List<T2>) QueryMultiple<T1, T2>(
        OrmSession session, BatchOptions? options = null) => throw null!;
    public Task<(List<T1>, List<T2>)> QueryMultipleAsync<T1, T2>(
        OrmSession session, BatchOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public (List<T1>, List<T2>, List<T3>) QueryMultiple<T1, T2, T3>(
        OrmSession session, BatchOptions? options = null) => throw null!;
    public Task<(List<T1>, List<T2>, List<T3>)> QueryMultipleAsync<T1, T2, T3>(
        OrmSession session, BatchOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static BatchPlan Create(params ExecutionCommand[] commands) => throw null!;
    public static BatchPlan Repeat(RenderedMutationTemplate template,
        IReadOnlyList<ParameterValues> argumentSets) => throw null!;
    public BatchResult Execute(OrmSession session, BatchOptions? options = null) => throw null!;
    public Task<BatchResult> ExecuteAsync(OrmSession session,
        BatchOptions? options = null, CancellationToken cancellationToken = default) => throw null!;
    public ResultReader QueryMultiple(OrmSession session, BatchOptions? options = null) => throw null!;
    public Task<ResultReader> QueryMultipleAsync(OrmSession session,
        BatchOptions? options = null, CancellationToken cancellationToken = default) => throw null!;
}

public sealed class ResultReader : IDisposable, IAsyncDisposable
{
    internal ResultReader() => throw null!;
    public int ResultIndex => throw null!;
    public bool IsCompleted => throw null!;
    public List<T> Read<T>() => throw null!;
    public Task<List<T>> ReadAsync<T>(CancellationToken cancellationToken = default) => throw null!;
    public T ReadFirst<T>() => throw null!;
    public T? ReadFirstOrDefault<T>() => throw null!;
    public T ReadSingle<T>() => throw null!;
    public T? ReadSingleOrDefault<T>() => throw null!;
    public Task<T> ReadFirstAsync<T>(CancellationToken cancellationToken = default) => throw null!;
    public Task<T?> ReadFirstOrDefaultAsync<T>(CancellationToken cancellationToken = default) => throw null!;
    public Task<T> ReadSingleAsync<T>(CancellationToken cancellationToken = default) => throw null!;
    public Task<T?> ReadSingleOrDefaultAsync<T>(CancellationToken cancellationToken = default) => throw null!;
    public IEnumerable<T> Stream<T>() => throw null!;
    public IAsyncEnumerable<T> StreamAsync<T>(CancellationToken cancellationToken = default) => throw null!;
    public void Skip() => throw null!;
    public Task SkipAsync(CancellationToken cancellationToken = default) => throw null!;
    public void Complete() => throw null!;
    public Task CompleteAsync(CancellationToken cancellationToken = default) => throw null!;
    public void Dispose() => throw null!;
    public ValueTask DisposeAsync() => throw null!;
}
