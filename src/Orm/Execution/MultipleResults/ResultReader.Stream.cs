using System.Collections;
using System.Data.Common;

namespace Korda.Orm.Execution;

public sealed partial class ResultReader
{
    /// <summary>Streams the current rowset once. Disposing its enumerator advances to the next result.</summary>
    public IEnumerable<T> Stream<T>() => new RowStream<T>(this, ResultIndex, default);
    /// <summary>Asynchronously streams the current rowset once.</summary>
    public IAsyncEnumerable<T> StreamAsync<T>(CancellationToken cancellationToken = default)
        => new RowStream<T>(this, ResultIndex, cancellationToken);

    private sealed class RowStream<T>(ResultReader owner, int index, CancellationToken methodToken)
        : IEnumerable<T>, IAsyncEnumerable<T>
    {
        private int claimed;
        private Cursor Claim(CancellationToken enumeratorToken)
        {
            if (Interlocked.Exchange(ref claimed, 1) != 0) throw ResultSequenceContract.Error("BUSY", index);
            var linked = methodToken.CanBeCanceled && enumeratorToken.CanBeCanceled && methodToken != enumeratorToken
                ? CancellationTokenSource.CreateLinkedTokenSource(methodToken, enumeratorToken) : null;
            return new Cursor(owner, index, linked?.Token ?? (methodToken.CanBeCanceled ? methodToken : enumeratorToken), linked);
        }
        public IEnumerator<T> GetEnumerator() => Claim(default);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) => Claim(cancellationToken);

        private sealed class Cursor(ResultReader owner, int index, CancellationToken token, CancellationTokenSource? linked)
            : IEnumerator<T>, IAsyncEnumerator<T>
        {
            private DbDataReader? reader;
            private RowDecoder<T>? decoder;
            private bool hasSlot, finished;
            private int moving;
            public T Current { get; private set; } = default!;
            object? IEnumerator.Current => Current;
            public void Reset() => throw new NotSupportedException();
            public bool MoveNext() => Step(false, false).GetAwaiter().GetResult();
            public ValueTask<bool> MoveNextAsync() => Step(true, false);
            public void Dispose() => Step(false, true).GetAwaiter().GetResult();
            public async ValueTask DisposeAsync() => await Step(true, true).ConfigureAwait(false);

            private async ValueTask<bool> Step(bool async, bool dispose)
            {
                if (Interlocked.CompareExchange(ref moving, 1, 0) != 0) throw ResultSequenceContract.Error("BUSY", index);
                try
                {
                    if (finished) return false;
                    if (!hasSlot && !dispose)
                    {
                        owner.Enter();
                        hasSlot = true;
                        if (owner.ResultIndex != index)
                        {
                            Release();
                            throw ResultSequenceContract.Error("MISSING", index);
                        }
                        token.ThrowIfCancellationRequested();
                        reader = owner.Current;
                        decoder = new(owner.contract.Bind<T>(index));
                    }
                    if (hasSlot)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!dispose && (async ? await reader!.ReadAsync(token).ConfigureAwait(false) : reader!.Read()))
                        {
                            Current = decoder!.Read(reader);
                            return true;
                        }
                        await owner.Position(true, async, token).ConfigureAwait(false);
                    }
                    Release();
                    return false;
                }
                catch (Exception primary)
                {
                    try { if (hasSlot) await owner.Abort(primary, async).ConfigureAwait(false); }
                    finally { Release(); }
                    throw;
                }
                finally { Volatile.Write(ref moving, 0); }
            }

            private void Release()
            {
                if (finished) return;
                finished = true;
                decoder?.Dispose();
                reader = null;
                Current = default!;
                if (hasSlot) { hasSlot = false; owner.Exit(); }
                linked?.Dispose();
            }
        }
    }
}
