using System.Data;
using System.Data.Common;
using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

/// <summary>MySqlConnector transport for verified MySQL 8.4 and MariaDB 11.8 profiles.</summary>
public sealed class MySqlServices : ProviderServices
{
    private static readonly ProviderCodecCatalog MySqlDefaults = ScalarCodecs.Build(DatabaseFamily.MySql);
    private static readonly ProviderCodecCatalog MariaDefaults = ScalarCodecs.Build(DatabaseFamily.MariaDb);
    private readonly ProviderCodecCatalog codecs;
    private readonly MySqlParameterEncoder encoder;

    /// <summary>Returns the immutable default codecs for the specified server family.</summary>
    public static ProviderCodecCatalog DefaultCodecs(DatabaseFamily family)
    {
        ServerProfile.RequireFamily(family);
        return family == DatabaseFamily.MySql ? MySqlDefaults : MariaDefaults;
    }

    /// <summary>Builds services from a verified profile and a complete catalog based on its family defaults.</summary>
    public MySqlServices(SqlProfile profile, ProviderCodecCatalog codecs)
    {
        ServerProfile.ValidateProfile(ExecutionArgument.NotNull(profile));
        this.codecs = ExecutionArgument.NotNull(codecs);
        var basis = DefaultCodecs(profile.Family);
        foreach (var entry in basis.Writes)
            if (!codecs.Writes.TryGetValue(entry.Key, out var available) || !entry.Value.All(available.Contains))
                throw OrmSession.Incompatible();
        foreach (var entry in basis.Reads)
            if (!codecs.Reads.TryGetValue(entry.Key, out var available) || !entry.Value.All(available.Contains))
                throw OrmSession.Incompatible();
        Profile = profile;
        encoder = new(codecs);
        Commands = new LayoutCommandFactory(encoder, this);
    }

    /// <inheritdoc/>
    public override SqlProfile Profile { get; }
    /// <inheritdoc/>
    public override ProviderCapabilities Capabilities { get; } = new(true, true, true);
    /// <inheritdoc/>
    public override Dapper.CommandFactory<BoundArguments> Commands { get; }
    /// <inheritdoc/>
    public override ParameterEncoder Parameters => encoder;

    /// <inheritdoc/>
    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction)
    {
        if (connection is not MySqlConnection { State: ConnectionState.Open } ||
            transaction is not null && (transaction is not MySqlTransaction || transaction.Connection != connection))
            throw OrmSession.Incompatible();
    }

    /// <inheritdoc/>
    public override void ValidateParameter(SqlTypeDescriptor type) => codecs.GetWrite(type).ValidateDescriptor(type);
    /// <inheritdoc/>
    public override void ValidateValue<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        ParameterConstraintValidator.Validate(type, value, occurrence);
        codecs.GetWrite<T>(type.Descriptor.Id).ValidateValue(type, value, occurrence);
    }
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
        if (codecs.Reads.TryGetValue(new(sourceType.Id, conversionId), out var entries))
            foreach (var entry in entries)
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
        var column = ReaderCodec.Column(reader, ordinal);
        var type = ReaderCodec.Requested<T>(column, Profile.Family, member);
        var codec = codecs.GetRead<T>(type.Id, member.ConversionId);
        if (codec is not IMySqlWireCodec wire) throw ProviderCodecCatalog.MissingRead();
        wire.CheckWire(column);
        return codec.Bind(type);
    }

    /// <inheritdoc/>
    public override Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal) =>
        BindDynamicReader(ReaderCodec.Canonical(ReaderCodec.Column(reader, ordinal), Profile.Family));
    /// <inheritdoc/>
    public override void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member) =>
        codecs.GetRead(expected, member).ValidateColumn(reader, ordinal, expected, member);
    /// <inheritdoc/>
    public override PreparedParameterWriter<T> PrepareWriter<T>(SqlType<T> type) => new(type, codecs.GetWrite<T>(type.Descriptor.Id));
    /// <inheritdoc/>
    public override ParameterNameRules GetParameterNameRules(CommandType commandType) => commandType switch
    {
        CommandType.Text => new(true, true, StringComparer.OrdinalIgnoreCase),
        CommandType.StoredProcedure => new(true, false, StringComparer.OrdinalIgnoreCase),
        _ => throw OrmSession.Incompatible()
    };
    /// <inheritdoc/>
    public override ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection) =>
        connection is MySqlConnection ? new(true, true, true, true, true, false) : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override int GetDefaultCommandTimeout(DbConnection connection) => connection is MySqlConnection mysql
        ? (int)Math.Min(new MySqlConnectionStringBuilder(mysql.ConnectionString).DefaultCommandTimeout, int.MaxValue / 1000)
        : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override DbParameter CreateBatchParameter(DbBatchCommand command)
        => command is MySqlBatchCommand ? new MySqlParameter() : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction) => encoder.Output(type).ValidateDirection(type, direction);
    /// <inheritdoc/>
    public override T ReadOutput<T>(DbParameter parameter, SqlType<T> type) => encoder.Output(type).ReadOutput(parameter, type);
}
