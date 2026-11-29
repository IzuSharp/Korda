using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

public sealed record ProviderCapabilities(
    bool AsyncIo, bool InFlightCancellation, bool Savepoints);

public sealed record BoundArguments(
    TemplateId TemplateId,
    ImmutableArray<ParameterOccurrence> Occurrences,
    ParameterValues Values);

public sealed record RowMember(int Index, string Alias, Type ClrType,
    bool IsNullable, string? ConversionId = null);

public abstract class ProviderServices
{
    public abstract PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type);
    public abstract ParameterEncoder Parameters { get; }
    public abstract ParameterNameRules GetParameterNameRules(CommandType commandType);
    public abstract ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection);
    public abstract int GetDefaultCommandTimeout(DbConnection connection);
    public abstract DbParameter CreateBatchParameter(DbBatchCommand command);
    public abstract void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction);
    public abstract T ReadOutput<T>(DbParameter parameter, SqlType<T> type);
    public abstract Func<DbDataReader, int, T> BindRawReader<T>(
        DbDataReader reader, int ordinal, RowMember member);
    public abstract SqlProfile Profile { get; }
    public abstract ProviderCapabilities Capabilities { get; }
    public abstract void ValidateConnection(DbConnection connection,
        DbTransaction? transaction);
    public abstract Dapper.CommandFactory<BoundArguments> Commands { get; }
    public abstract void ValidateParameter(SqlTypeDescriptor type);
    public abstract void ValidateValue<T>(SqlType<T> type, T value,
        ParameterOccurrence occurrence);
    public abstract void ValidateResult(ResultColumn column, RowMember member);
    public abstract Func<DbDataReader, int, T> BindReader<T>(
        SqlTypeDescriptor sourceType, string? conversionId = null);
    public abstract Func<DbDataReader, int, DynamicCell> BindDynamicReader(
        SqlTypeDescriptor sourceType, string? conversionId = null);
    public abstract Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(
        DbDataReader reader, int ordinal);
    public abstract void ValidateReaderColumn(DbDataReader reader, int ordinal,
        ResultColumn expected, RowMember member);
}

public abstract class ParameterEncoder
{
    public DbParameter Create<T>(DbCommand command, SqlType<T> type,
        T value, ParameterOccurrence occurrence)
        => Create(ParameterTarget.For(command), type, value, occurrence);
    public abstract DbParameter Create<T>(in ParameterTarget target, SqlType<T> type,
        T value, ParameterOccurrence occurrence);
    public abstract DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence);
}

public interface IProviderWriteCodec<T>
{
    void ValidateType(SqlTypeDescriptor type);
    void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence);
    DbParameter Create(DbCommand command, SqlType<T> type, T value,
        ParameterOccurrence occurrence)
        => Create(ParameterTarget.For(command), type, value, occurrence);
    DbParameter Create(in ParameterTarget target, SqlType<T> type, T value,
        ParameterOccurrence occurrence);
}

public interface IProviderReadCodec<T>
{
    void ValidateType(SqlTypeDescriptor sourceType);
    void ValidateColumn(DbDataReader reader, int ordinal,
        ResultColumn expected, RowMember member);
    Func<DbDataReader, int, T> Bind(SqlTypeDescriptor sourceType);
}

public sealed class LayoutCommandFactory : Dapper.CommandFactory<BoundArguments>
{
    public LayoutCommandFactory(ParameterEncoder encoder, ProviderServices services) => throw null!;
    public override DbCommand GetCommand(DbConnection connection, string sql,
        CommandType commandType, BoundArguments args) => throw null!;
    public override void AddParameters(in Dapper.UnifiedCommand command,
        BoundArguments args) => throw null!;
    public override void UpdateParameters(in Dapper.UnifiedCommand command,
        BoundArguments args) => throw null!;
    public override bool CanPrepare => throw null!;
    public override bool TryRecycle(DbCommand command) => throw null!;
}

public abstract class CompiledMapping<T>
{
    protected CompiledMapping(ImmutableArray<RowMember> members) => throw null!;
    public ImmutableArray<RowMember> Members => throw null!;
    public abstract Dapper.RowFactory<T> Bind(
        ResultShape shape, ProviderServices services);
    public abstract Dapper.RowFactory<T> BindRaw(ProviderServices services);
}

public static class Mapping<T>
{
    public static void Register(CompiledMapping<T> mapping) => throw null!;
    public static void RegisterGenerated(CompiledMapping<T> mapping, string mappingIdentity) => throw null!;
    public static CompiledMapping<T> Get() => throw null!;
}

public sealed class ProviderCodecCatalog
{
    internal ProviderCodecCatalog(
        ImmutableDictionary<SqlTypeId, ImmutableArray<ProviderWriteEntry>> writes,
        ImmutableDictionary<ProviderReadKey, ImmutableArray<ProviderReadEntry>> reads) => throw null!;
}

public sealed class ProviderCodecCatalogBuilder
{
    public ProviderCodecCatalogBuilder(ProviderCodecCatalog? basis = null) => throw null!;
    public ProviderCodecCatalogBuilder AddWrite<T>(SqlTypeId id,
        IProviderWriteCodec<T> codec) => throw null!;
    public ProviderCodecCatalogBuilder AddRead<T>(SqlTypeId id,
        string? conversionId, IProviderReadCodec<T> codec) => throw null!;
    public ProviderCodecCatalog Build() => throw null!;
}

internal readonly record struct ProviderReadKey(SqlTypeId Id, string? ConversionId);
internal interface IWriteEntry<T> { IProviderWriteCodec<T> Codec { get; } }
internal interface IReadEntry<T> { IProviderReadCodec<T> Codec { get; } }
internal abstract class ProviderWriteEntry
{
    internal abstract Type ClrType { get; }
    internal abstract void ValidateDescriptor(SqlTypeDescriptor type);
}
internal abstract class ProviderReadEntry
{
    internal abstract Type ClrType { get; }
    internal abstract void ValidateDescriptor(SqlTypeDescriptor sourceType);
    internal abstract void ValidateColumn(DbDataReader reader, int ordinal,
        ResultColumn expected, RowMember member);
    internal abstract Func<DbDataReader, int, DynamicCell> BindDynamic(
        SqlTypeDescriptor sourceType);
}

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
