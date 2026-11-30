namespace Korda.Orm.Execution;

/// <summary>The enumerator factory acquires a session only when its first move starts.</summary>
internal sealed class SingleUseStream<T>(Func<CancellationToken, IAsyncEnumerator<T>> open,
    OrmSession session, CancellationToken methodToken) : IAsyncEnumerable<T>
{
    private int claimed;

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref claimed, 1) != 0) throw new KordaOrmException(
            "KORM-EXEC-004", "Stream", "This stream can be enumerated only once.");
        CancellationTokenSource? linked = null;
        if (methodToken.CanBeCanceled && cancellationToken.CanBeCanceled && methodToken != cancellationToken)
            linked = CancellationTokenSource.CreateLinkedTokenSource(methodToken, cancellationToken);
        return new Enumerator(open, session, linked?.Token ?? (methodToken.CanBeCanceled ? methodToken : cancellationToken), linked);
    }

    private sealed class Enumerator(Func<CancellationToken, IAsyncEnumerator<T>> open, OrmSession session,
        CancellationToken token, CancellationTokenSource? linked) : IAsyncEnumerator<T>
    {
        private IAsyncEnumerator<T>? upstream;
        private bool finished;
        private int moving;
        public T Current => upstream is null ? throw new InvalidOperationException() : upstream.Current;

        private void Claim()
        {
            if (Interlocked.CompareExchange(ref moving, 1, 0) != 0) throw new KordaOrmException(
                "KORM-EXEC-005", "Stream", "Stream operations cannot overlap.");
        }

        public ValueTask<bool> MoveNextAsync()
        {
            Claim();
            return Move();
        }

        private async ValueTask<bool> Move()
        {
            try
            {
                if (finished) return false;
                upstream ??= open(token);
                if (await upstream.MoveNextAsync().ConfigureAwait(false)) return true;
                await Finish().ConfigureAwait(false);
                return false;
            }
            catch (Exception primary)
            {
                try { await Finish().ConfigureAwait(false); }
                catch (Exception cleanup) { CommandInitialization.RecordCleanup(primary, cleanup); }
                throw;
            }
            finally { Volatile.Write(ref moving, 0); }
        }

        public ValueTask DisposeAsync()
        {
            Claim();
            return DisposeCore();
        }

        private async ValueTask DisposeCore()
        {
            try { await Finish().ConfigureAwait(false); }
            finally { Volatile.Write(ref moving, 0); }
        }

        private async ValueTask Finish()
        {
            if (finished) return;
            finished = true;
            try
            {
                if (upstream is not null)
                {
                    try { await upstream.DisposeAsync().ConfigureAwait(false); }
                    finally { session.Release(); }
                }
            }
            finally { linked?.Dispose(); }
        }
    }
}
