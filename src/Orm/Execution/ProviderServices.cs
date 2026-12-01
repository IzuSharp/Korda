using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>The session operations supported by a provider.</summary>
public sealed record ProviderCapabilities(bool AsyncIo, bool InFlightCancellation, bool Savepoints);

/// <summary>Driver-specific closed readers, writers and connection policy.</summary>
public abstract class ProviderServices
{
    // Providers can own additional closed scalar carriers without introducing a dependency
    // from the execution assembly to their optional type adapters.
    internal virtual bool HasProviderScalar<T>() => false;

    /// <summary>The immutable dialect and driver settings.</summary>
    public abstract SqlProfile Profile { get; }
    /// <summary>The provider's session capabilities.</summary>
    public abstract ProviderCapabilities Capabilities { get; }
    /// <summary>Validates the connection and transaction association without executing SQL.</summary>
    public abstract void ValidateConnection(DbConnection connection, DbTransaction? transaction);
    /// <summary>The mature runtime command factory for this provider.</summary>
    public abstract Dapper.CommandFactory<BoundArguments> Commands { get; }
    /// <summary>The typed parameter factory for ordinary and batch commands.</summary>
    public abstract ParameterEncoder Parameters { get; }
    /// <summary>Checks the declared input descriptor before acquiring the session.</summary>
    public abstract void ValidateParameter(SqlTypeDescriptor type);
    /// <summary>Checks the already frozen input value.</summary>
    public abstract void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence);
    /// <summary>Checks compatibility between a projected column and a closed member.</summary>
    public abstract void ValidateResult(ResultColumn column, RowMember member);
    /// <summary>Binds a closed reader for a projected value.</summary>
    public abstract Func<DbDataReader, int, T> BindReader<T>(SqlTypeDescriptor sourceType, string? conversionId = null);
    /// <summary>Binds the statically typed cell reader for a dynamic projection.</summary>
    public abstract Func<DbDataReader, int, DynamicCell> BindDynamicReader(SqlTypeDescriptor sourceType, string? conversionId = null);
    /// <summary>Binds a raw scalar reader after inspecting the actual reader.</summary>
    public abstract Func<DbDataReader, int, T> BindRawReader<T>(DbDataReader reader, int ordinal, RowMember member);
    /// <summary>Binds a typed dynamic cell reader from actual provider metadata.</summary>
    public abstract Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal);
    /// <summary>Checks the physical column before the first row is materialized.</summary>
    public abstract void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member);
    /// <summary>Prepares a closed input writer from the provider catalog.</summary>
    public abstract PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type);
    /// <summary>Gets the name and position rules for a command.</summary>
    public abstract ParameterNameRules GetParameterNameRules(CommandType commandType);
    /// <summary>Gets the execution capabilities for the selected driver connection.</summary>
    public abstract ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection);
    /// <summary>Gets the configured driver timeout without creating a command.</summary>
    public abstract int GetDefaultCommandTimeout(DbConnection connection);
    /// <summary>Creates a fresh provider parameter for a batch entry without its own factory.</summary>
    public abstract DbParameter CreateBatchParameter(DbBatchCommand command);
    /// <summary>Checks output direction and codec support before command creation.</summary>
    public abstract void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction);
    /// <summary>Reads an output through its closed provider codec.</summary>
    public abstract T ReadOutput<T>(DbParameter parameter, SqlType<T> type);
}

/// <summary>Creates fresh provider parameters from frozen typed inputs.</summary>
public abstract class ParameterEncoder
{
    /// <summary>Creates an unattached ordinary command parameter.</summary>
    public DbParameter Create<T>(DbCommand command, SqlType<T> type, T value, ParameterOccurrence occurrence)
        => Create(ParameterTarget.For(command), type, value, occurrence);
    /// <summary>Creates an unattached input for the specified target.</summary>
    public abstract DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence);
    /// <summary>Creates a typed output or input/output parameter.</summary>
    public abstract DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence);
}
