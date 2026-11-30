using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Runtime.ExceptionServices;
using Dapper;

namespace Korda.Orm.Execution;

// The operation owns only the resources it opens. Grid navigation and mapping remain in ResultReader.
internal sealed class BatchReadLease(OrmSession session, ImmutableArray<ExecutionCommand> entries,
    BatchExecutionKind kind, BatchTransactionMode mode, int timeout, bool perEntryCounts,
    BoundArguments[]? repeated) : IExecutionReaderLease
{
    private DbTransaction? ownedTransaction;
    private DbBatch? batch;
    private DbCommand? command;
    private bool restoreClosed, dispatched, commitStarted, ended;
    private int next;
    private readonly List<BatchCommandResult> counts = [];
    internal PendingOutputValues Outputs { get; } = new();
    internal int ClaimedCount { get; set; }
    internal int? FailedIndex { get; set; }
    public DbDataReader? Reader { get; private set; }
    private DbTransaction? Transaction => ownedTransaction ?? session.Transaction;

    private SingleExecutionContext Context(ExecutionCommand entry) => new(session.Connection, Transaction,
        entry.Sql, entry.CommandType, timeout, session.Services, Outputs, entry.RequiresZeroRowsets, OwnCommand);

    private async ValueTask Start(bool async, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (entries.IsEmpty) return;
        if (session.Connection.State == ConnectionState.Closed)
        {
            restoreClosed = true;
            if (async) await session.Connection.OpenAsync(token).ConfigureAwait(false);
            else session.Connection.Open();
        }
        if (mode == BatchTransactionMode.Atomic)
            ownedTransaction = async ? await session.Connection.BeginTransactionAsync(token).ConfigureAwait(false)
                                     : session.Connection.BeginTransaction();
        if (kind == BatchExecutionKind.ProviderBatch)
        {
            batch = session.Connection.CreateBatch();
            batch.Connection = session.Connection;
            batch.Transaction = Transaction;
            batch.Timeout = timeout;
            for (int i = 0; i < entries.Length; i++)
            {
                FailedIndex = i;
                var entry = entries[i];
                var target = batch.CreateBatchCommand();
                target.CommandText = entry.Sql;
                target.CommandType = entry.CommandType;
                entry.Arguments.Bind(ParameterTarget.For(target, session.Services), session.Services);
                batch.BatchCommands.Add(target);
            }
            FailedIndex = null;
        }
    }

    internal async ValueTask<BatchResult> Run(bool async, CancellationToken token)
    {
        try
        {
            await Start(async, token).ConfigureAwait(false);
            int? total;
            if (batch is not null)
            {
                token.ThrowIfCancellationRequested();
                dispatched = true;
                if (entries.Any(e => e.RequiresZeroRowsets))
                {
                    Reader = async ? await batch.ExecuteReaderAsync(token).ConfigureAwait(false) : batch.ExecuteReader();
                    do
                    {
                        if (Reader.FieldCount > 0)
                            throw BatchPlan.Error("KORM-GRID-EXTRA", "A declared nonquery batch returned a rowset.");
                    }
                    while (async ? await Reader.NextResultAsync(token).ConfigureAwait(false) : Reader.NextResult());
                    total = Reader.RecordsAffected;
                }
                else total = async ? await batch.ExecuteNonQueryAsync(token).ConfigureAwait(false) : batch.ExecuteNonQuery();
                next = entries.Length;
                await Finish(async).ConfigureAwait(false);
            }
            else
            {
                if (repeated is { Length: > 0 })
                {
                    var entry = entries[0];
                    var factory = new RepeatFactory(DeclaredNonQueryFactory<BoundArguments>.For(session.Services.Commands, entry.RequiresZeroRowsets), counts, OwnCommand);
                    var runtime = DapperAotExtensions.Command(session.Connection, Transaction, entry.Sql, entry.CommandType,
                        timeout, factory);
                    token.ThrowIfCancellationRequested();
                    if (async) await runtime.ExecuteAsync(repeated, batchSize: 0, cancellationToken: token).ConfigureAwait(false);
                    else runtime.Execute(repeated, batchSize: 0);
                    await ReleaseCommand(async).ConfigureAwait(false);
                    next = repeated.Length;
                }
                else
                {
                    while (next < entries.Length)
                    {
                        FailedIndex = next;
                        token.ThrowIfCancellationRequested();
                        var entry = entries[next];
                        int count = async ? await entry.Arguments.ExecuteOriginalAsync(Context(entry), token).ConfigureAwait(false)
                                          : entry.Arguments.ExecuteOriginal(Context(entry));
                        counts.Add(new(next++, count));
                        await ReleaseCommand(async).ConfigureAwait(false);
                    }
                }
                total = counts.All(c => c.RecordsAffected >= 0) ? counts.Sum(c => c.RecordsAffected!.Value) : null;
            }
            FailedIndex = null;
            var result = new BatchResult(kind, total, [.. counts], BatchOutcome.Completed);
            await Succeed(async, token).ConfigureAwait(false);
            return result;
        }
        catch (Exception primary)
        {
            await End(primary, async, false).ConfigureAwait(false);
            throw;
        }
    }

    private DbCommand OwnCommand(DbCommand provider)
    {
        command = provider;
        return new SequentialBatchCommand(provider, () => dispatched = true);
    }

    private async ValueTask ReleaseCommand(bool async)
    {
        if (command is not { } current) return;
        command = null;
        if (async) await current.DisposeAsync().ConfigureAwait(false);
        else current.Dispose();
    }

    private sealed class RepeatFactory(CommandFactory<BoundArguments> inner, List<BatchCommandResult> counts,
        Func<DbCommand, DbCommand> own)
        : CommandFactory<BoundArguments>
    {
        public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, BoundArguments args)
            => own(inner.GetCommand(connection, sql, commandType, args));
        public override void AddParameters(in UnifiedCommand command, BoundArguments args) => inner.AddParameters(command, args);
        public override void UpdateParameters(in UnifiedCommand command, BoundArguments args) => inner.UpdateParameters(command, args);
        public override bool RequirePostProcess => true;
        public override void PostProcess(in UnifiedCommand command, BoundArguments args, int rowCount)
        {
            inner.PostProcess(command, args, rowCount);
            counts.Add(new(counts.Count, rowCount));
        }
    }

    internal async ValueTask<IExecutionReaderLease> StartReader(bool async, CancellationToken token)
    {
        try
        {
            await Start(async, token).ConfigureAwait(false);
            await Open(async, token).ConfigureAwait(false);
            return this;
        }
        catch (Exception primary)
        {
            await End(primary, async, false).ConfigureAwait(false);
            throw;
        }
    }

    public bool OpenNextCommand() => Open(false, default).GetAwaiter().GetResult();
    public ValueTask<bool> OpenNextCommandAsync(CancellationToken cancellationToken) => Open(true, cancellationToken);

    private async ValueTask<bool> Open(bool async, CancellationToken token)
    {
        if (ended || Reader is not null) throw new InvalidOperationException("The previous reader must be finished.");
        token.ThrowIfCancellationRequested();
        if (next == entries.Length) return false;
        if (batch is not null)
        {
            dispatched = true;
            Reader = async ? await batch.ExecuteReaderAsync(token).ConfigureAwait(false) : batch.ExecuteReader();
            next = entries.Length;
        }
        else
        {
            FailedIndex = next;
            var entry = entries[next];
            command = entry.Arguments.CreateCommand(Context(entry));
            dispatched = true;
            Reader = async ? await command.ExecuteReaderAsync(token).ConfigureAwait(false) : command.ExecuteReader();
            next++;
        }
        return true;
    }

    public void FinishCurrent() => Finish(false).GetAwaiter().GetResult();
    public ValueTask FinishCurrentAsync() => Finish(true);

    private async ValueTask Finish(bool async)
    {
        if (Reader is { } reader)
        {
            Reader = null;
            if (async) await reader.DisposeAsync().ConfigureAwait(false);
            else reader.Dispose();
        }
        if (batch is { } native)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                var target = native.BatchCommands[i];
                counts.Add(new(i, perEntryCounts ? target.RecordsAffected : null));
                entries[i].Arguments.CaptureOutputs(ParameterTarget.For(target, session.Services), session.Services, Outputs);
            }
            batch = null;
            if (async) await native.DisposeAsync().ConfigureAwait(false);
            else native.Dispose();
        }
        if (command is { } current)
        {
            entries[next - 1].Arguments.CaptureOutputs(ParameterTarget.For(current), session.Services, Outputs);
            command = null;
            if (async) await current.DisposeAsync().ConfigureAwait(false);
            else current.Dispose();
        }
        FailedIndex = null;
    }

    public void Complete() => Succeed(false, default).GetAwaiter().GetResult();
    public ValueTask CompleteAsync(CancellationToken cancellationToken) => Succeed(true, cancellationToken);
    private async ValueTask Succeed(bool async, CancellationToken token)
    {
        if (ended) return;
        if (next != entries.Length || Reader is not null)
            throw new InvalidOperationException("All command readers must be finished before completion.");
        try
        {
            token.ThrowIfCancellationRequested();
            if (ownedTransaction is not null)
            {
                commitStarted = true;
                if (async) await ownedTransaction.CommitAsync(token).ConfigureAwait(false);
                else ownedTransaction.Commit();
            }
        }
        catch (Exception primary)
        {
            await End(primary, async, false).ConfigureAwait(false);
            throw;
        }
        await End(null, async, true).ConfigureAwait(false);
    }

    public void Abort(Exception? primary) => End(primary, false, false).GetAwaiter().GetResult();
    public ValueTask AbortAsync(Exception? primary) => End(primary, true, false);
    public void Dispose() => Abort(null);
    public ValueTask DisposeAsync() => AbortAsync(null);

    private async ValueTask End(Exception? primary, bool async, bool success)
    {
        if (ended) return;
        ended = true;
        Exception? first = primary;
        List<Exception>? secondary = null;
        void Record(Exception error)
        {
            if (first is null) first = error;
            else (secondary ??= []).Add(error);
        }

        bool rolledBack = false;
        // Closing the active reader first lets network drivers release the connection for rollback.
        if (Reader is { } reader)
        {
            Reader = null;
            try { if (async) await reader.DisposeAsync().ConfigureAwait(false); else reader.Dispose(); }
            catch (Exception error) { Record(error); }
        }
        if (command is { } current)
        {
            command = null;
            try { if (async) await current.DisposeAsync().ConfigureAwait(false); else current.Dispose(); }
            catch (Exception error) { Record(error); }
        }
        if (batch is { } native)
        {
            batch = null;
            try { if (async) await native.DisposeAsync().ConfigureAwait(false); else native.Dispose(); }
            catch (Exception error) { Record(error); }
        }
        if (ownedTransaction is { } transaction)
        {
            ownedTransaction = null;
            if (!success)
            {
                try
                {
                    if (async) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false); else transaction.Rollback();
                    rolledBack = true;
                }
                catch (Exception error) { Record(error); }
            }
            try { if (async) await transaction.DisposeAsync().ConfigureAwait(false); else transaction.Dispose(); }
            catch (Exception error) { Record(error); }
        }
        if (restoreClosed)
        {
            try { if (async) await session.Connection.CloseAsync().ConfigureAwait(false); else session.Connection.Close(); }
            catch (Exception error) { Record(error); }
        }
        if (success && first is null)
        {
            Outputs.Publish();
            foreach (var entry in entries) entry.MarkCompleted();
        }
        else
        {
            Outputs.Discard();
            for (int i = 0; i < ClaimedCount; i++) entries[i].MarkFailed();
        }
        if (!entries.IsEmpty) session.Release();

        if (first is null) return;
        var outcome = commitStarted ? BatchOutcome.Unknown : rolledBack ? BatchOutcome.RolledBack :
            dispatched ? BatchOutcome.Unknown : BatchOutcome.Failed;
        try
        {
            first.Data["KordaBatchFailure"] = new BatchFailureContext(kind, dispatched, FailedIndex, ClaimedCount, [.. counts], outcome);
            if (secondary is not null)
            {
                if (first.Data["KordaCleanupException"] is Exception previous) secondary.Insert(0, previous);
                first.Data["KordaCleanupException"] = secondary.Count == 1 ? secondary[0] : secondary.AsReadOnly();
            }
        }
        catch (Exception) { /* Exception.Data is provider-owned and may reject writes. */ }
        if (primary is null) ExceptionDispatchInfo.Throw(first);
    }
}
