using System.Data;
using System.Data.Common;

using Korda.Orm.Execution;
using Npgsql;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

/// <summary>PostgreSQL parameter, storage-class and execution policies for a verified profile.</summary>
public sealed class PostgreSqlServices : ProviderServices
{
    private readonly ProviderCodecCatalog codecs;
    internal override bool HasProviderScalar<T>() => typeof(T) == typeof(SqlRange<int>) || typeof(T) == typeof(SqlRange<int>?) ||
        typeof(T) == typeof(SqlRange<long>) || typeof(T) == typeof(SqlRange<long>?) ||
        typeof(T) == typeof(NpgsqlRange<int>) || typeof(T) == typeof(NpgsqlRange<int>?) ||
        typeof(T) == typeof(NpgsqlRange<long>) || typeof(T) == typeof(NpgsqlRange<long>?) ||
        typeof(T) == typeof(NpgsqlRange<DateOnly>) || typeof(T) == typeof(NpgsqlRange<DateOnly>?) ||
        typeof(T) == typeof(NpgsqlRange<decimal>) || typeof(T) == typeof(NpgsqlRange<decimal>?) ||
        typeof(T) == typeof(NpgsqlRange<DateTime>) || typeof(T) == typeof(NpgsqlRange<DateTime>?) ||
        typeof(T) == typeof(NpgsqlRange<DateTimeOffset>) || typeof(T) == typeof(NpgsqlRange<DateTimeOffset>?) ||
        ArrayRow<T, int>() || ArrayRow<T, int?>() || ArrayRow<T, long>() || ArrayRow<T, long?>() || ArrayRow<T, string>();
    private static bool ArrayRow<TRow, TElement>() =>
        typeof(TRow) == typeof(SqlArray<TElement>) || typeof(TRow) == typeof(SqlArray<TElement>?);

    /// <summary>The standard closed PostgreSQL codecs.</summary>
    public static ProviderCodecCatalog DefaultCodecs { get; } = ScalarCodecs.Build();

    /// <summary>Uses an immutable PostgreSQL profile and codec catalog without opening a connection.</summary>
    public PostgreSqlServices(SqlProfile profile, ProviderCodecCatalog codecs)
    {
        Profile = RoutineProfileSettings.ForProvider(PostgreSqlProfile.Create(), profile) ?? throw OrmSession.Incompatible();
        if (!PostgreSqlIdentifierSettings.HasCompleteFacts(Profile)) throw OrmSession.Incompatible();
        this.codecs = codecs ?? throw OrmSession.Incompatible();
        Parameters = new PostgreSqlParameterEncoder(codecs);
        Commands = new LayoutCommandFactory(Parameters, this);
    }

    /// <inheritdoc/>
    public override SqlProfile Profile { get; }
    /// <inheritdoc/>
    public override ProviderCapabilities Capabilities { get; } = new(true, true, true);
    /// <inheritdoc/>
    public override Dapper.CommandFactory<BoundArguments> Commands { get; }
    /// <inheritdoc/>
    public override ParameterEncoder Parameters { get; }
    /// <inheritdoc/>
    public override void ValidateConnection(DbConnection connection, DbTransaction? transaction)
    {
        if (connection is not NpgsqlConnection pg || transaction is not null &&
            (transaction is not NpgsqlTransaction || transaction.Connection != connection)) throw OrmSession.Incompatible();
        // Npgsql refreshes server ParameterStatus after SET and transaction rollback.
        if (Profile.Settings.ContainsKey(SqlProfile.PostgreSqlTimeZone) &&
            (pg.State != ConnectionState.Open || pg.PostgresParameters.GetValueOrDefault(SqlProfile.PostgreSqlTimeZone) != "UTC"))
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
        if (reader is not NpgsqlDataReader pg || member.ClrType != typeof(T)) throw ProviderCodecCatalog.MissingRead();
        var wire = pg.GetPostgresType(ordinal);
        SqlTypeDescriptor type;
        if (wire is Npgsql.PostgresTypes.PostgresEnumType)
            type = new(EnumId(wire), typeof(T), member.IsNullable ? SqlNullability.Nullable : SqlNullability.NonNull, new());
        else if (ExtensionType(wire) is { } extension)
            type = extension with { Nullability = member.IsNullable ? SqlNullability.Nullable : SqlNullability.NonNull };
        else if (RangeType(wire, member.IsNullable) is { } range)
            type = range;
        else if (wire.Namespace == "pg_catalog" && wire.InternalName == "tid")
            type = member.IsNullable ? SqlTypes.NullableTupleId.Descriptor : SqlTypes.TupleId.Descriptor;
        else if (wire.Namespace == "pg_catalog" && wire.InternalName is "inet" or "cidr")
        {
            var id = wire.InternalName == "inet" ? AdvancedTypeCatalog.Inet.Type.Descriptor.Id : AdvancedTypeCatalog.Cidr.Type.Descriptor.Id;
            type = new(id, typeof(T), member.IsNullable ? SqlNullability.Nullable : SqlNullability.NonNull, new());
        }
        else
        {
            try { type = Sql.GetDataType<T>().Descriptor; }
            catch (KordaOrmException) { throw ProviderCodecCatalog.MissingRead(); }
            type = type with { Nullability = member.IsNullable ? SqlNullability.Nullable : SqlNullability.NonNull };
        }
        if ((typeof(T) == typeof(DateTime) || typeof(T) == typeof(DateTime?)) &&
            wire.Namespace == "pg_catalog" && wire.InternalName == "timestamptz")
            type = type with { Id = new("timestamptz") };
        var codec = codecs.GetRead<T>(type.Id, member.ConversionId);
        codec.ValidateType(type);
        codec.ValidateColumn(reader, ordinal, new(ordinal, reader.GetName(ordinal), type, member.ConversionId), member);
        return codec.Bind(type);
    }
    /// <inheritdoc/>
    public override Func<DbDataReader, int, DynamicCell> BindRawDynamicReader(DbDataReader reader, int ordinal)
    {
        if (reader is not NpgsqlDataReader) throw ProviderCodecCatalog.MissingRead();
        var pg = ((NpgsqlDataReader)reader).GetPostgresType(ordinal);
        if (pg is Npgsql.PostgresTypes.PostgresEnumType)
        {
            var id = EnumId(pg);
            // A raw row has no CLR declaration. Two explicit maps for the same SQL enum are ambiguous.
            Type? carrier = null;
            foreach (var entry in codecs.Reads.GetValueOrDefault(new(id, "enum.labels"), []))
            {
                if (Nullable.GetUnderlyingType(entry.ClrType)?.IsEnum != true) continue;
                if (carrier is not null) throw ProviderCodecCatalog.MissingRead();
                carrier = entry.ClrType;
            }
            const string textLabels = "postgresql.enum.text-labels.v1";
            if (codecs.Reads.GetValueOrDefault(new(id, textLabels), []).Any(entry => entry.ClrType == typeof(string)))
            {
                if (carrier is not null) throw ProviderCodecCatalog.MissingRead();
                return BindDynamicReader(new(id, typeof(string), SqlNullability.Nullable, new()), textLabels);
            }
            if (carrier is null) throw ProviderCodecCatalog.MissingRead();
            return BindDynamicReader(new(id, carrier, SqlNullability.Nullable, new()), "enum.labels");
        }
        if (ExtensionType(pg) is { } extension)
            return BindDynamicReader(extension with { Nullability = SqlNullability.Nullable });
        if (RangeType(pg, nullable: true) is { } range) return BindDynamicReader(range);
        if (pg.Namespace != "pg_catalog") throw ProviderCodecCatalog.MissingRead();
        return BindDynamicReader(pg.InternalName switch
        {
            "int2" => SqlTypes.NullableInt16.Descriptor,
            "int4" => SqlTypes.NullableInt32.Descriptor,
            "int8" => SqlTypes.NullableInt64.Descriptor,
            "bool" => SqlTypes.NullableBoolean.Descriptor,
            "float4" => SqlTypes.NullableFloat32.Descriptor,
            "float8" => SqlTypes.NullableFloat64.Descriptor,
            "numeric" => SqlTypes.NullableDecimal.Descriptor,
            "text" or "varchar" or "bpchar" => SqlTypes.NullableText.Descriptor,
            "bytea" => SqlTypes.NullableBinary.Descriptor,
            "uuid" => SqlTypes.NullableUuid.Descriptor,
            "date" => SqlTypes.NullableDate.Descriptor,
            "time" => SqlTypes.NullableTime.Descriptor,
            "timestamp" => SqlTypes.NullableTimestamp.Descriptor,
            "timestamptz" => SqlTypes.NullableTimestampTz.Descriptor,
            "inet" => AdvancedTypeCatalog.Inet.Type.AsNullable().Descriptor,
            "cidr" => AdvancedTypeCatalog.Cidr.Type.AsNullable().Descriptor,
            "json" => Sql.GetDataType<JsonText?>().Descriptor,
            "jsonb" => Sql.GetDataType<JsonbText?>().Descriptor,
            _ => throw ProviderCodecCatalog.MissingRead()
        });
    }
    private static SqlTypeDescriptor? RangeType(Npgsql.PostgresTypes.PostgresType wire, bool nullable)
    {
        if (wire is not Npgsql.PostgresTypes.PostgresRangeType { Subtype: { Namespace: "pg_catalog" } subtype }) return null;
        if (wire.Namespace == "pg_catalog")
        {
            if (wire.InternalName == "int4range") return nullable ? AdvancedTypeCatalog.Int4Range.Type.AsNullable().Descriptor : AdvancedTypeCatalog.Int4Range.Type.Descriptor;
            if (wire.InternalName == "int8range") return nullable ? AdvancedTypeCatalog.Int8Range.Type.AsNullable().Descriptor : AdvancedTypeCatalog.Int8Range.Type.Descriptor;
        }
        var name = Sql.Name(wire.Namespace, wire.InternalName);
        return subtype.InternalName switch
        {
            "int4" => DriverRange(SqlTypes.Int32, name, nullable), "int8" => DriverRange(SqlTypes.Int64, name, nullable),
            "date" => DriverRange(SqlTypes.Date, name, nullable), "numeric" => DriverRange(SqlTypes.Decimal, name, nullable),
            "timestamp" => DriverRange(SqlTypes.Timestamp, name, nullable), "timestamptz" => DriverRange(SqlTypes.TimestampTz, name, nullable),
            _ => null
        };
    }

    private static SqlTypeDescriptor DriverRange<T>(SqlType<T> element, SqlName name, bool nullable) where T : struct =>
        new(SqlSemanticBuilder.QualifiedTypeId("pg.range", name),
            nullable ? typeof(NpgsqlRange<T>?) : typeof(NpgsqlRange<T>), nullable ? SqlNullability.Nullable : SqlNullability.NonNull,
            new(ElementType: element.Descriptor.Id));

    private static SqlTypeId EnumId(Npgsql.PostgresTypes.PostgresType wire) =>
        SqlSemanticBuilder.QualifiedTypeId("pg.enum", Sql.Name(wire.Namespace, wire.InternalName));

    private static SqlTypeDescriptor? ExtensionType(Npgsql.PostgresTypes.PostgresType type)
    {
        if (type is not Npgsql.PostgresTypes.PostgresBaseType) return null;
        var descriptor = type.InternalName switch
        {
            "citext" => AdvancedTypeCatalog.Citext.Type.Descriptor,
            "ltree" => AdvancedTypeCatalog.Ltree.Type.Descriptor,
            "hstore" => AdvancedTypeCatalog.Hstore.Type.Descriptor,
            _ => null
        };
        if (descriptor is null || type.Namespace == "public") return descriptor;
        var name = Sql.Name(type.Namespace, type.InternalName);
        return descriptor with { Id = SqlSemanticBuilder.QualifiedTypeId("pg." + type.InternalName, name) };
    }

    /// <inheritdoc/>
    public override void ValidateReaderColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member) =>
        codecs.GetRead(expected, member).ValidateColumn(reader, ordinal, expected, member);
    /// <inheritdoc/>
    public override ParameterNameRules GetParameterNameRules(CommandType commandType) => commandType switch
    {
        CommandType.Text => new(true, true, StringComparer.OrdinalIgnoreCase),
        CommandType.StoredProcedure => new(true, false, StringComparer.OrdinalIgnoreCase),
        _ => throw OrmSession.Incompatible()
    };
    /// <inheritdoc/>
    public override ProviderExecutionCapabilities GetExecutionCapabilities(DbConnection connection)
    {
        ValidateConnection(connection, null);
        return new(true, true, true, true, true, true);
    }
    /// <inheritdoc/>
    public override int GetDefaultCommandTimeout(DbConnection connection) => connection is NpgsqlConnection pg
        ? pg.CommandTimeout : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override DbParameter CreateBatchParameter(DbBatchCommand command) => command is NpgsqlBatchCommand
        ? new NpgsqlParameter() : throw OrmSession.Incompatible();
    /// <inheritdoc/>
    public override void ValidateOutput<T>(SqlType<T> type, ParameterDirection direction) =>
        Output(type).ValidateDirection(type, direction);
    /// <inheritdoc/>
    public override T ReadOutput<T>(DbParameter parameter, SqlType<T> type) => Output(type).ReadOutput(parameter, type);
    private IProviderOutputCodec<T> Output<T>(SqlType<T> type) =>
        codecs.GetWrite<T>(type.Descriptor.Id) as IProviderOutputCodec<T> ?? throw OrmSession.Incompatible();
}
