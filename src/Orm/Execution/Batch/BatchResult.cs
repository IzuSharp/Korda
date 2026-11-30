using System.Collections.Immutable;

namespace Korda.Orm.Execution;

/// <summary>The selected submission path.</summary>
public enum BatchExecutionKind
{
    /// <summary>A provider DbBatch.</summary>
    ProviderBatch,
    /// <summary>Individually submitted commands.</summary>
    Sequential
}

/// <summary>The observable outcome of batch execution.</summary>
public enum BatchOutcome
{
    /// <summary>Execution and mandatory cleanup succeeded.</summary>
    Completed,
    /// <summary>The owned transaction was rolled back.</summary>
    RolledBack,
    /// <summary>Failed before dispatch.</summary>
    Failed,
    /// <summary>The provider outcome is uncertain.</summary>
    Unknown
}

/// <summary>The affected count reported for an entry, when available.</summary>
public sealed record BatchCommandResult(int Index, int? RecordsAffected);

/// <summary>The actual submission path, counts and transaction outcome.</summary>
public sealed record BatchResult(BatchExecutionKind Kind, int? RecordsAffected,
    ImmutableArray<BatchCommandResult> Commands, BatchOutcome Outcome);

internal sealed record BatchFailureContext(BatchExecutionKind Kind, bool DispatchStarted, int? FailedIndex,
    int ClaimedCount, ImmutableArray<BatchCommandResult> ConfirmedCommands, BatchOutcome Outcome);
