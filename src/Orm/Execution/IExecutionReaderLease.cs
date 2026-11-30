using System.Data.Common;

namespace Korda.Orm.Execution;

internal interface IExecutionReaderLease : IDisposable, IAsyncDisposable
{
    DbDataReader? Reader { get; }
    void FinishCurrent();
    ValueTask FinishCurrentAsync();
    bool OpenNextCommand();
    ValueTask<bool> OpenNextCommandAsync(CancellationToken cancellationToken);
    void Complete();
    ValueTask CompleteAsync(CancellationToken cancellationToken);
    void Abort(Exception? primary);
    ValueTask AbortAsync(Exception? primary);
}
