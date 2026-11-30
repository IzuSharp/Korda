using System.Collections;

namespace Korda.Orm.Execution;

// The inner iterator owns session admission and release inside its first move and finally.
internal sealed class SingleUseRawStream<T>(Func<IEnumerable<T>> enumerate) : IEnumerable<T>
{
    private int claimed;

    public IEnumerator<T> GetEnumerator()
    {
        if (Interlocked.Exchange(ref claimed, 1) != 0)
            throw new KordaOrmException("KORM-EXEC-004", "Stream", "This stream can be enumerated only once.");
        return new Enumerator(enumerate().GetEnumerator());
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Enumerator(IEnumerator<T> inner) : IEnumerator<T>
    {
        private int busy;
        public T Current => inner.Current;
        object? IEnumerator.Current => Current;
        public void Reset() => throw new NotSupportedException();

        private void Enter()
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
                throw new KordaOrmException("KORM-EXEC-005", "Stream", "Stream operations cannot overlap.");
        }

        public bool MoveNext()
        {
            Enter();
            try { return inner.MoveNext(); }
            finally { Volatile.Write(ref busy, 0); }
        }

        public void Dispose()
        {
            Enter();
            try { inner.Dispose(); }
            finally { Volatile.Write(ref busy, 0); }
        }
    }
}
