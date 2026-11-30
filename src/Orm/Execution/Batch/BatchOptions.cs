namespace Korda.Orm.Execution;

/// <summary>How commands are submitted to the provider.</summary>
public enum BatchTransport
{
    /// <summary>Use native batching when available.</summary>
    Auto,
    /// <summary>Require native batching before dispatch.</summary>
    NativeRequired,
    /// <summary>Submit individual commands in order.</summary>
    Sequential
}

/// <summary>Transaction ownership for a batch.</summary>
public enum BatchTransactionMode
{
    /// <summary>Run without a session transaction.</summary>
    None,
    /// <summary>Borrow the session's transaction.</summary>
    Existing,
    /// <summary>Begin and finish a new provider transaction.</summary>
    Atomic
}

/// <summary>Configures submission, transaction ownership and a common command timeout.</summary>
public sealed record BatchOptions(BatchTransport Transport = BatchTransport.Auto,
    BatchTransactionMode? TransactionMode = null, int? TimeoutSeconds = null);
