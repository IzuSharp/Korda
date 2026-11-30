using System.Runtime.CompilerServices;
using Korda.Orm.Execution;

internal static partial class Program
{
    private static async Task OverlappingStreamAsync(OrmSession session)
    {
        using var method = new CancellationTokenSource();
        using var enumerator = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = 0;

        async IAsyncEnumerable<long> Rows([EnumeratorCancellation] CancellationToken token)
        {
            try
            {
                entered.SetResult();
                await Task.Delay(Timeout.Infinite, token);
                yield return 1;
            }
            finally { disposed++; }
        }

        var stream = new SingleUseStream<long>(token =>
        {
            session.Enter();
            return Rows(token).GetAsyncEnumerator();
        }, session, method.Token);
        var iter = stream.GetAsyncEnumerator(enumerator.Token);
        var move = iter.MoveNextAsync().AsTask();
        await entered.Task;
        Code("KORM-EXEC-005", () => iter.MoveNextAsync());
        Code("KORM-EXEC-005", () => iter.DisposeAsync());
        Code("KORM-EXEC-002", session.Enter);
        enumerator.Cancel();
        try { _ = await move; throw new InvalidDataException("An in-flight move ignored cancellation."); }
        catch (OperationCanceledException) { }
        Require(!await iter.MoveNextAsync(), "A failed move reopened the upstream reader.");
        await iter.DisposeAsync();
        Require(disposed == 1, "The upstream did not dispose exactly once.");
        session.Enter();
        session.Release();
    }
}
