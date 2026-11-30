namespace Korda.Orm.Execution;

/// <summary>The command and result features available for a provider connection.</summary>
public sealed record ProviderExecutionCapabilities(bool NativeBatch, bool MultipleResults, bool StoredProcedures,
    bool OutputParameters, bool InputOutputParameters, bool PerCommandRecordsAffected);
