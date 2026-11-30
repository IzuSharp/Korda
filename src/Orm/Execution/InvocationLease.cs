namespace Korda.Orm.Execution;

internal sealed class InvocationLease
{
    private const int Idle = 0, Active = 1, Disposed = 2;
    private int state;

    internal void CheckDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref state) == Disposed, nameof(OrmSession));

    internal void Enter()
    {
        int before = Interlocked.CompareExchange(ref state, Active, Idle);
        ObjectDisposedException.ThrowIf(before == Disposed, nameof(OrmSession));
        if (before == Active) throw new KordaOrmException("KORM-EXEC-002", "Enter", "The session already has an active operation.");
    }

    internal void Release() => Volatile.Write(ref state, Idle);

    internal bool Dispose()
    {
        int before = Interlocked.CompareExchange(ref state, Disposed, Idle);
        if (before == Active) throw new KordaOrmException("KORM-EXEC-003", "Dispose", "The session cannot be disposed while an operation is active.");
        return before == Idle;
    }
}
