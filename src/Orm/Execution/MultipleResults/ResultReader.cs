using System.Buffers;
using System.Data.Common;
using Dapper;

namespace Korda.Orm.Execution;

/// <summary>Consumes rowsets in provider order under one session lease.</summary>
public sealed partial class ResultReader : IDisposable, IAsyncDisposable
{
    private IExecutionReaderLease? lease;
    private readonly ResultSequenceContract contract;
    private int active;

    private ResultReader(IExecutionReaderLease lease, ResultSequenceContract contract) =>
        (this.lease, this.contract) = (lease, contract);

    /// <summary>The current column-bearing rowset ordinal, or the consumed count after exhaustion.</summary>
    public int ResultIndex { get; private set; }
    /// <summary>Whether explicit completion released all resources and published outputs.</summary>
    public bool IsCompleted { get; private set; }

    internal static async ValueTask<ResultReader> Start(IExecutionReaderLease lease, ResultSequenceContract contract, bool async, CancellationToken token)
    {
        try
        {
            var grid = new ResultReader(lease, contract);
            if (lease.Reader is null)
                await grid.Finish(async, token).ConfigureAwait(false);
            else
                await grid.Position(false, async, token).ConfigureAwait(false);
            return grid;
        }
        catch (Exception primary)
        {
            if (async) await lease.AbortAsync(primary).ConfigureAwait(false);
            else lease.Abort(primary);
            throw;
        }
    }

    private void Enter()
    {
        if (Interlocked.CompareExchange(ref active, 1, 0) != 0) throw ResultSequenceContract.Error("BUSY", ResultIndex);
    }
    private void Exit() => Volatile.Write(ref active, 0);
    private DbDataReader Current => lease?.Reader ?? throw ResultSequenceContract.Error("MISSING", ResultIndex);

    // Normalize zero-field provider statuses. Only a column-bearing result consumes an ordinal.
    private async ValueTask Position(bool advance, bool async, CancellationToken token)
    {
        var owner = lease!;
        token.ThrowIfCancellationRequested();
        if (advance) ResultIndex++;
        while (owner.Reader is { } reader)
        {
            if (advance || reader.FieldCount == 0)
            {
                advance = false;
                bool more = async ? await reader.NextResultAsync(token).ConfigureAwait(false) : reader.NextResult();
                if (!more)
                {
                    if (async) await owner.FinishCurrentAsync().ConfigureAwait(false); else owner.FinishCurrent();
                    if (async) await owner.OpenNextCommandAsync(token).ConfigureAwait(false); else owner.OpenNextCommand();
                }
                continue;
            }
            if (contract.RequiredCount is int max && ResultIndex >= max)
                throw ResultSequenceContract.Error("EXTRA", ResultIndex);
            return;
        }
        if (contract.RequiredCount is int min && ResultIndex < min)
            throw ResultSequenceContract.Error("MISSING", ResultIndex);
    }

    private async ValueTask Abort(Exception? primary, bool async)
    {
        if (Interlocked.Exchange(ref lease, null) is not { } owner) return;
        try
        {
            if (async) await owner.AbortAsync(primary).ConfigureAwait(false); else owner.Abort(primary);
        }
        catch (Exception cleanup) when (primary is not null)
        {
            CommandInitialization.RecordCleanup(primary, cleanup);
        }
    }

    /// <summary>Skips unread rows in the current rowset.</summary>
    public void Skip() => Skip(false, default).GetAwaiter().GetResult();
    /// <summary>Asynchronously skips unread rows in the current rowset.</summary>
    public Task SkipAsync(CancellationToken cancellationToken = default) => Skip(true, cancellationToken).AsTask();
    private async ValueTask Skip(bool async, CancellationToken token)
    {
        Enter();
        try
        {
            _ = Current;
            await Position(true, async, token).ConfigureAwait(false);
        }
        catch (Exception primary) { await Abort(primary, async).ConfigureAwait(false); throw; }
        finally { Exit(); }
    }

    /// <summary>Observes remaining results, commits an owned transaction and publishes outputs.</summary>
    public void Complete() => Finish(false, default).GetAwaiter().GetResult();
    /// <summary>Asynchronously finishes all commands, observing navigation and cleanup errors.</summary>
    public Task CompleteAsync(CancellationToken cancellationToken = default) => Finish(true, cancellationToken).AsTask();
    private async ValueTask Finish(bool async, CancellationToken token)
    {
        Enter();
        try
        {
            if (IsCompleted) return;
            ObjectDisposedException.ThrowIf(lease is null, this);
            while (lease.Reader is not null) await Position(true, async, token).ConfigureAwait(false);
            if (async) await lease.CompleteAsync(token).ConfigureAwait(false); else lease.Complete();
            IsCompleted = true;
            lease = null;
        }
        catch (Exception primary) { await Abort(primary, async).ConfigureAwait(false); throw; }
        finally { Exit(); }
    }

    /// <summary>Releases the reader and discards incomplete outputs.</summary>
    public void Dispose() => Close(false).GetAwaiter().GetResult();
    /// <summary>Asynchronously releases the reader and discards incomplete outputs.</summary>
    public ValueTask DisposeAsync() => Close(true);
    private async ValueTask Close(bool async)
    {
        Enter();
        try { await Abort(null, async).ConfigureAwait(false); }
        finally { Exit(); }
    }

    // Adapted from Dapper.AOT 1.1.0 AotGridReader. Tokenize on the first row and reuse its state within one rowset.
    private sealed class RowDecoder<T>(RowFactory<T> factory) : IDisposable
    {
        private int[]? buffer;
        private object? state;
        internal T Read(DbDataReader reader)
        {
            int width = reader.FieldCount;
            if (buffer is null)
            {
                buffer = ArrayPool<int>.Shared.Rent(width);
                state = factory.Tokenize(reader, buffer.AsSpan(0, width), 0);
            }
            return factory.Read(reader, buffer.AsSpan(0, width), 0, state);
        }
        public void Dispose()
        {
            if (buffer is null) return;
            ArrayPool<int>.Shared.Return(buffer);
            buffer = null;
        }
    }
}
