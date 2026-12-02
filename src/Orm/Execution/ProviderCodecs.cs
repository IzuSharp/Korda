using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>A provider's closed codec for one input carrier.</summary>
public interface IProviderWriteCodec<T>
{
    /// <summary>Checks the SQL type and facets.</summary>
    void ValidateType(SqlTypeDescriptor type);
    /// <summary>Checks a frozen value before creating a command.</summary>
    void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence);
    /// <summary>Creates an unattached ordinary input parameter.</summary>
    DbParameter Create(DbCommand command, SqlType<T> type, T value, ParameterOccurrence occurrence)
        => Create(ParameterTarget.For(command), type, value, occurrence);
    /// <summary>Creates an unattached ordinary or batch input parameter.</summary>
    DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence);
}

/// <summary>A provider's closed codec for one result carrier.</summary>
public interface IProviderReadCodec<T>
{
    /// <summary>Checks the declared source type.</summary>
    void ValidateType(SqlTypeDescriptor sourceType);
    /// <summary>Checks an actual column before reading its first value.</summary>
    void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member);
    /// <summary>Binds the closed reader once for the invocation.</summary>
    Func<DbDataReader, int, T> Bind(SqlTypeDescriptor sourceType);
}

/// <summary>Optional output handling on a registered write codec.</summary>
public interface IProviderOutputCodec<T>
{
    /// <summary>Checks support for the requested output direction.</summary>
    void ValidateDirection(SqlType<T> type, ParameterDirection direction);
    /// <summary>Creates the provider's output parameter.</summary>
    DbParameter CreateOutput(in ParameterTarget target, SqlType<T> type, ParameterDirection direction,
        T input, ParameterOccurrence occurrence);
    /// <summary>Decodes an output value while its command is still alive.</summary>
    T ReadOutput(DbParameter parameter, SqlType<T> type);
}

internal readonly record struct ProviderReadKey(SqlTypeId Id, string? ConversionId);
internal interface IWriteEntry<T> { IProviderWriteCodec<T> Codec { get; } }
internal interface IReadEntry<T> { IProviderReadCodec<T> Codec { get; } }

internal abstract class ProviderWriteEntry
{
    internal abstract Type ClrType { get; }
    internal abstract void ValidateDescriptor(SqlTypeDescriptor type);
}

internal sealed class WriteEntry<T>(IProviderWriteCodec<T> codec) : ProviderWriteEntry, IWriteEntry<T>
{
    public IProviderWriteCodec<T> Codec { get; } = codec;
    internal override Type ClrType => typeof(T);
    internal override void ValidateDescriptor(SqlTypeDescriptor type) => Codec.ValidateType(type);
}

internal abstract class ProviderReadEntry
{
    internal abstract Type ClrType { get; }
    internal abstract void ValidateDescriptor(SqlTypeDescriptor sourceType);
    internal abstract void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member);
    internal abstract Func<DbDataReader, int, DynamicCell> BindDynamic(SqlTypeDescriptor sourceType);
}

internal sealed class ReadEntry<T>(IProviderReadCodec<T> codec) : ProviderReadEntry, IReadEntry<T>
{
    public IProviderReadCodec<T> Codec { get; } = codec;
    internal override Type ClrType => typeof(T);
    internal override void ValidateDescriptor(SqlTypeDescriptor sourceType) => Codec.ValidateType(sourceType);
    internal override void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
        => Codec.ValidateColumn(reader, ordinal, expected, member);
    internal override Func<DbDataReader, int, DynamicCell> BindDynamic(SqlTypeDescriptor sourceType)
    {
        if (sourceType.RuntimeClrType != typeof(T)) throw ProviderCodecCatalog.MissingRead();
        // Materialized cells can become parameters again through record membership.
        var type = SqlTypes.Define<T>(sourceType);
        var read = Codec.Bind(sourceType);
        return (reader, ordinal) => DynamicCells.Create(type, read(reader, ordinal));
    }
}
