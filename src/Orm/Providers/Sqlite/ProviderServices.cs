using System.Data;
using System.Data.Common;
using System.Globalization;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

/// <summary>SQLite parameter, storage-class and execution policies for a verified profile.</summary>
public sealed class SqliteServices : ProviderServices
{
    private readonly ProviderCodecCatalog codecs;
    /// <summary>The standard closed SQLite codecs.</summary>
    public static ProviderCodecCatalog DefaultCodecs { get; } = ScalarCodecs.Build();

    /// <summary>Uses an immutable SQLite profile and codec catalog without opening a connection.</summary>
    public SqliteServices(SqlProfile profile, ProviderCodecCatalog codecs)
    {
        if (!int.TryParse(profile?.Settings.GetValueOrDefault("max_parameters"), NumberStyles.None,
            CultureInfo.InvariantCulture, out int limit) || limit < 1)
            throw OrmSession.Incompatible();
        Profile = RoutineProfileSettings.ForProvider(SqliteProfile.Create(limit), profile) ?? throw OrmSession.Incompatible();
        this.codecs = codecs ?? throw OrmSession.Incompatible();
        Parameters = new SqliteParameterEncoder(codecs);
        Commands = new LayoutCommandFactory(Parameters, this);
    }

    /// <inheritdoc/>
    public override SqlProfile Profile { get; }
    /// <inheritdoc/>
    public override ProviderCapabilities Capabilities { get; } = new(false, false, true);
    /// <inheritdoc/>
    public override Dapper.CommandFactory<BoundArguments> Commands { get; }
    /// <inheritdoc/>
    public override ParameterEncoder Parameters { get; }
    /// <inheritdoc/>
    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction)
    {
        if (connection is not SqliteConnection || transaction is not null &&
            (transaction is not SqliteTransaction || transaction.Connection != connection)) throw OrmSession.Incompatible();
        if (Profile.Settings.GetValueOrDefault(SqlProfile.SqliteMathFunctions) == "1" &&
            SQLitePCL.raw.sqlite3_compileoption_used("ENABLE_MATH_FUNCTIONS") == 0)
            throw OrmSession.Incompatible();
    }
    /// <inheritdoc/>
    public override void ValidateParameter(SqlTypeDescriptor type) => codecs.GetWrite(type).ValidateDescriptor(type);
    /// <inheritdoc/>
    public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        ParameterConstraintValidator.Validate(type, value, occurrence);
        var codec = codecs.GetWrite<T>(type.Descriptor.Id);
        codec.ValidateType(type.Descriptor);
        codec.ValidateValue(type, value, occurrence);
    }
    /// <inheritdoc/>
    public override PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type) => new(type, codecs.GetWrite<T>(type.Descriptor.Id));
    /// <inheritdoc/>
    public override void ValidateResult(ResultColumn column, RowMember member)
    {
        if (!member.IsNullable && column.Type.Nullability != SqlNullability.NonNull)
            throw ProviderCodecCatalog.Mismatch(column.Alias, column.Ordinal);
        codecs.GetRead(column, member).ValidateDescriptor(column.Type);
    }
    /// <inheritdoc/>
    public override Func<DbDataReader, int, T> BindReader<T>(SqlTypeDescriptor sourceType, string? conversionId = null)
    {
        var codec = codecs.GetRead<T>(sourceType.Id, conversionId);
        codec.ValidateType(sourceType);
        return codec.Bind(sourceType);
    }
    /// <inheritdoc/>
    public override Func<DbDataReader, int, DynamicCell> BindDynamicReader(SqlTypeDescriptor sourceType, string? conversionId = null)
    {
        foreach (var entry in codecs.Reads.GetValueOrDefault(new(sourceType.Id, conversionId), []))
            if (entry.ClrType == sourceType.RuntimeClrType)
            {
                entry.ValidateDescriptor(sourceType);
                return entry.BindDynamic(sourceType);
            }
        throw ProviderCodecCatalog.MissingRead();
    }
    /// <inheritdoc/>
    public override Func<DbDataReader, int, T> BindRawReader<T>(DbDataReader reader, int ordinal, RowMember member)
    {
        if (reader is not SqliteDataReader || member.ClrType != typeof(T)) throw ProviderCodecCatalog.MissingRead();
        SqlTypeDescriptor type;
        try { type = Sql.GetDataType<T>().Descriptor; }
        catch (KordaOrmException) { throw ProviderCodecCatalog.MissingRead(); }
        type = type with { Nullability = member.IsNullable ? SqlNullability.Nullable : SqlNullability.NonNull };
        var codec = codecs.GetRead<T>(type.Id, member.ConversionId);
        codec.ValidateType(type);
        if (codec is SqliteCodec<T> storage) storage.ValidateStorage(reader, ordinal, member.Alias);
        return codec.Bind(type);
    }
    /// <inheritdoc/>
    public override Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal)
    {
        if (reader is not SqliteDataReader) throw ProviderCodecCatalog.MissingRead();
        if (reader.IsDBNull(ordinal))
            return BindDynamicReader(reader.GetDataTypeName(ordinal).ToUpperInvariant() switch
            {
                "INTEGER" => SqlTypes.NullableInt64.Descriptor,
                "REAL" => SqlTypes.NullableFloat64.Descriptor,
                "TEXT" => SqlTypes.NullableText.Descriptor,
                _ => throw ProviderCodecCatalog.MissingRead()
            });
        var storage = reader.GetFieldType(ordinal);
        return BindDynamicReader(storage == typeof(long) ? SqlTypes.NullableInt64.Descriptor :
            storage == typeof(double) ? SqlTypes.NullableFloat64.Descriptor :
            storage == typeof(string) ? SqlTypes.NullableText.Descriptor :
            storage == typeof(byte[]) ? SqlTypes.NullableBinary.Descriptor : throw ProviderCodecCatalog.MissingRead());
    }
    /// <inheritdoc/>
    public override void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member) =>
        codecs.GetRead(expected, member).ValidateColumn(reader, ordinal, expected, member);
    /// <inheritdoc/>
    public override ParameterNameRules GetParameterNameRules(CommandType commandType) => commandType == CommandType.Text
        ? new(true, false, StringComparer.Ordinal) : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection)
    {
        ValidateConnection(connection, null);
        return new(false, true, false, false, false, false);
    }
    /// <inheritdoc/>
    public override int GetDefaultCommandTimeout(DbConnection connection) => connection is SqliteConnection sqlite
        ? sqlite.DefaultTimeout : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override DbParameter CreateBatchParameter(DbBatchCommand command) => throw new KordaOrmException(
        "KORM-BATCH-CAPABILITY", "Batch", "SQLite does not support native batches.");
    /// <inheritdoc/>
    public override void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction) => throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override T ReadOutput<T>(DbParameter parameter, SqlType<T> type) => throw OrmSession.Incompatible();
}
