using Korda.Orm;
using Korda.Orm.Execution;
using System.Collections.Immutable;
using System.Data;

namespace PublicConsumer;

internal static class RawAndBatch
{
    internal static void Entries<T>(OrmSession session, Query<T> query, BoundCommand<T> bound,
        BoundMutation mutation, CompiledMapping<T> mapping, SqlType<T> type, T value,
        CommandOptions options, RenderedMutationTemplate template, IReadOnlyList<ParameterValues> sets)
    {
        var slot = new OutputValue<T>();
        RawParameters bag = RawParameters.Empty.With("a", type, value).WithPosition(1, type, value)
            .WithOutput("b", type, slot).WithInputOutput("c", type, value, slot);
        RawParameters built = RawParameters.Build(b =>
        {
            b.Add("a", type, value);
            b.AddPosition(1, type, value);
            b.AddOutput("b", type, slot);
            b.AddInputOutput("c", type, value, slot);
        });
        bool available = slot.IsAvailable;
        T published = slot.Value;
        _ = slot.TryGetValue(out T result);
        ExecutionCommand raw = session.Command("select 1");
        ExecutionCommand proc = session.Procedure("proc", built, options);
        ExecutionCommand typed = bound.AsCommand(options, mapping);
        ExecutionCommand nonquery = mutation.AsCommand();
        string sql = raw.Sql;
        SqlProfile profile = raw.Profile;
        CommandType kind = proc.CommandType;
        CommandOptions effective = proc.Options;
        ResultShape? declared = typed.DeclaredResult;
        var batch = BatchPlan.Create(raw, proc, typed, nonquery);
        var repeat = BatchPlan.Repeat(template, sets);
        var policy = new BatchOptions(BatchTransport.NativeRequired, BatchTransactionMode.Atomic, 5);
        BatchResult batchResult = batch.Execute(session, policy);
        BatchExecutionKind dispatch = batchResult.Kind;
        int? count = batchResult.RecordsAffected;
        ImmutableArray<BatchCommandResult> items = batchResult.Commands;
        BatchOutcome outcome = batchResult.Outcome;
        int index = items[0].Index;
        int? affected = items[0].RecordsAffected;
        Task<BatchResult> batchTask = repeat.ExecuteAsync(session);
        int countOne = raw.Execute(session);
        Task<int> task = raw.ExecuteAsync(session);
    }

    internal static void Conveniences(OrmSession session, BatchPlan batch, ExecutionCommand entry,
        CancellationToken cancellationToken)
    {
        ResultReader raw = session.QueryMultiple("sql");
        ResultReader single = entry.QueryMultiple(session);
        ResultReader many = batch.QueryMultiple(session);
        Task<ResultReader> rawTask = session.QueryMultipleAsync("sql", cancellationToken: cancellationToken);
        Task<ResultReader> oneTask = entry.QueryMultipleAsync(session, cancellationToken);
        Task<ResultReader> manyTask = batch.QueryMultipleAsync(session, cancellationToken: cancellationToken);
        (List<int>, List<string>) a = session.QueryMultiple<int, string>("sql");
        (List<int>, List<string>) b = entry.QueryMultiple<int, string>(session);
        (List<int>, List<string>) c = batch.QueryMultiple<int, string>(session);
        Task<(List<int>, List<string>)> d = session.QueryMultipleAsync<int, string>("sql");
        Task<(List<int>, List<string>)> e = entry.QueryMultipleAsync<int, string>(session);
        Task<(List<int>, List<string>)> f = batch.QueryMultipleAsync<int, string>(session);
        (List<int>, List<long>, List<string>) g = session.QueryMultiple<int, long, string>("sql");
        (List<int>, List<long>, List<string>) h = entry.QueryMultiple<int, long, string>(session);
        (List<int>, List<long>, List<string>) i = batch.QueryMultiple<int, long, string>(session);
        Task<(List<int>, List<long>, List<string>)> j = session.QueryMultipleAsync<int, long, string>("sql");
        Task<(List<int>, List<long>, List<string>)> k = entry.QueryMultipleAsync<int, long, string>(session);
        Task<(List<int>, List<long>, List<string>)> l = batch.QueryMultipleAsync<int, long, string>(session);
    }

    internal static void Streaming<T>(ResultReader grid, OrmSession session, CommandOptions options,
        CancellationToken cancellationToken)
    {
        var args = new { Id = 42 };
        List<T> rows = session.Query<T>("sql", args, options);
        Task<List<T>> loading = session.QueryAsync<T>("sql", args, options, cancellationToken);
        IEnumerable<T> stream = session.Stream<T>("sql", args, options);
        IAsyncEnumerable<T> asyncStream = session.StreamAsync<T>("sql", args, options, cancellationToken);
        int affected = session.Execute("sql", args, options);
        Task<int> writing = session.ExecuteAsync("sql", args, options, cancellationToken);
        T? firstCell = session.ExecuteScalar<T>("sql", args, options);
        Task<T?> scalar = session.ExecuteScalarAsync<T>("sql", args, options, cancellationToken);
        int index = grid.ResultIndex;
        bool done = grid.IsCompleted;
        List<T> gridRows = grid.Read<T>();
        Task<List<T>> reading = grid.ReadAsync<T>(cancellationToken);
        IEnumerable<T> gridStream = grid.Stream<T>();
        IAsyncEnumerable<T> gridAsync = grid.StreamAsync<T>(cancellationToken);
        grid.Skip();
        Task skip = grid.SkipAsync(cancellationToken);
        grid.Complete();
        Task complete = grid.CompleteAsync(cancellationToken);
        IDisposable owner = grid;
        IAsyncDisposable asyncOwner = grid;
        grid.Dispose();
        ValueTask release = grid.DisposeAsync();
    }
}
