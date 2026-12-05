using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Numerics;
using Korda.Orm.Execution;
using Npgsql;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

// Npgsql 11.0.0 (4d174200), NpgsqlParameter<T>.TypedValue and NpgsqlDataReader.GetFieldValue<T>.
// The explicitly closed wire type is shared by ordinary and native batch commands.
internal sealed class PgCodec<T, TStore>(string id, NpgsqlDbType dbType, string[] storageNames,
    Func<T, TStore> encode, Func<TStore, T> decode, SqlTypeId? element = null,
    Func<DbDataReader,int,TStore>? read = null, Func<NpgsqlParameter>? createOutput = null, string wireSchema = "pg_catalog",
    bool nativeEnum = false, bool qualifiedExtension = false, Action<T>? validateInput = null, string? rangeSubtype = null)
    : IProviderReadCodec<T>, IProviderWriteCodec<T>, IProviderOutputCodec<T>
{
    public void ValidateType(SqlTypeDescriptor type)
    {
        if (id == "interval-day-second" && type.Facets.Precision is < 0 or > 6)
            throw new KordaOrmException("KORM-DIALECT-001", "Bind", "PostgreSQL day-to-second intervals support precision 0 through 6.");
        if ((nativeEnum || qualifiedExtension) && type.Facets != new TypeFacets()) throw Diagnostics.Conflict();
        if (id is ("int8" or "uint8" or "uint16" or "uint32" or "decimal-integer") && type.Facets != new TypeFacets())
            throw Diagnostics.Conflict();
        if (type.Id.Value != id || type.ClrIdentity != ClrTypeIdentity.FromRuntime(typeof(T)) ||
            type.Facets.ElementType != element || type.Facets.Length.HasValue && id is not ("text" or "binary") ||
            id == "timetz" && (type.Facets.Precision ?? 6) > 6 ||
            id == "decimal" && type.Facets.Precision is < 1 or > 28 ||
            id is "timestamp" or "timestamptz" or "time" && type.Facets.Precision is not (>= 0 and <= 6))
            throw Diagnostics.Conflict();
    }
    void IProviderReadCodec<T>.ValidateType(SqlTypeDescriptor type)
    {
        if (type.ClrIdentity != ClrTypeIdentity.FromRuntime(typeof(T))) throw ProviderCodecCatalog.MissingRead();
        ValidateType(type);
    }
    public void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (type.Descriptor != occurrence.Type) throw Diagnostics.Conflict();
        ParameterCapture.ValidateValue(type.Descriptor, value);
        if (value is not null) validateInput?.Invoke(value);
        if (nativeEnum && value is not null) _ = encode(value);
        if (value is ImmutableDictionary<string,string?> entries)
        {
            foreach (var (key, entry) in entries)
            {
                ParameterCapture.ValidateValue(SqlTypes.Text.Descriptor, key);
                ParameterCapture.ValidateValue(SqlTypes.NullableText.Descriptor, entry);
                if (key.Contains('\0') || entry?.Contains('\0') == true) throw Diagnostics.Facet();
            }
        }
        if (value is System.Net.IPNetwork network && network.BaseAddress.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 &&
            network.BaseAddress.ScopeId != 0) throw Diagnostics.Facet();
        if (value is BigInteger integer && BigInteger.Abs(integer) >= ScalarCodecs.NumericRange.ExclusiveLimit)
            throw new KordaOrmException("KORM-BIND-005", "Bind", "PostgreSQL NUMERIC supports at most 131072 integral digits.");
        if (value is SqlOffsetTime clock && (clock.NanosecondsOfDay % 1000 != 0 || clock.OffsetSeconds is <= -57_600 or >= 57_600))
            throw Diagnostics.Facet();
        if (value is string text && text.Contains('\0') ||
            value is DateOnly date && (date == DateOnly.MaxValue || date == DateOnly.MinValue) ||
            value is DateTime stamp && (stamp == DateTime.MinValue || stamp == DateTime.MaxValue))
            throw Diagnostics.Facet();
    }
    public DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        ParameterConstraintValidator.Validate(type, value, occurrence);
        ValidateType(type.Descriptor);
        ValidateValue(type, value, occurrence);
        var parameter = new NpgsqlParameter<TStore>();
        Initialize(parameter, target, type, occurrence, ParameterDirection.Input);
        parameter.TypedValue = value is null ? default : encode(value);
        return parameter;
    }
    private void Initialize(NpgsqlParameter parameter, in ParameterTarget target, SqlType<T> type, ParameterOccurrence occurrence, ParameterDirection direction)
    {
        if (target.Parameters is not NpgsqlParameterCollection) throw OrmSession.Incompatible();
        parameter.ParameterName = occurrence.Name;
        parameter.Direction = direction;
        if (wireSchema == "pg_catalog" && !nativeEnum && !qualifiedExtension && rangeSubtype is null)
            parameter.NpgsqlDbType = id == "text" && type.Descriptor.Facets.Length.HasValue ? NpgsqlDbType.Varchar : dbType;
        else
            parameter.DataTypeName = wireSchema + "." + storageNames[0];
        parameter.Precision = (byte)(type.Descriptor.Facets.Precision ?? 0);
        parameter.Scale = (byte)(type.Descriptor.Facets.Scale ?? 0);
    }
    public void ValidateDirection(SqlType<T> type, ParameterDirection direction)
    {
        ValidateType(type.Descriptor);
        if (direction is not (ParameterDirection.Output or ParameterDirection.InputOutput)) throw OrmSession.Incompatible();
    }
    public DbParameter CreateOutput(in ParameterTarget target, SqlType<T> type, ParameterDirection direction, T input, ParameterOccurrence occurrence)
    {
        ValidateDirection(type, direction);
        // Npgsql reads typed outputs using GetFieldValue<T>. Nullable storage preserves SQL NULL
        // and the requested wire carrier even when GetValue would select a different default.
        var parameter = createOutput?.Invoke() ?? new NpgsqlParameter();
        Initialize(parameter, target, type, occurrence, direction);
        if (direction == ParameterDirection.InputOutput)
        {
            ValidateValue(type, input, occurrence);
            if (input is not null) parameter.Value = encode(input);
            else if (createOutput is null) parameter.Value = DBNull.Value;
        }
        return parameter;
    }
    public T ReadOutput(DbParameter parameter, SqlType<T> type)
    {
        if (parameter.Value is null or DBNull) return Null(type.Descriptor);
        if (parameter.Value is not TStore stored) throw ProviderCodecCatalog.MissingRead();
        return ConvertValue(type.Descriptor, stored);
    }
    public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member) => CheckWire(reader, ordinal);
    private void CheckWire(DbDataReader reader, int ordinal)
    {
        if (reader is not NpgsqlDataReader pg) throw ProviderCodecCatalog.MissingRead();
        var wire = pg.GetPostgresType(ordinal);
        if (wire.Namespace != wireSchema || !storageNames.Contains(wire.InternalName, StringComparer.Ordinal))
            throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal);
        if (rangeSubtype is not null && (wire is not Npgsql.PostgresTypes.PostgresRangeType { Subtype: { Namespace: "pg_catalog" } subtype } ||
            subtype.InternalName != rangeSubtype)) throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal);
        if (nativeEnum ? wire is not Npgsql.PostgresTypes.PostgresEnumType :
            rangeSubtype is null && (qualifiedExtension || wireSchema != "pg_catalog") && wire is not Npgsql.PostgresTypes.PostgresBaseType)
            throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal);
        if (id is ("int8" or "uint8" or "uint16" or "uint32" or "decimal-integer") &&
            (pg.GetDataTypeOID(ordinal) != wire.OID || pg.GetFieldType(ordinal) == typeof(string)))
            throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal);
        // In Npgsql 11 an unknown-result text field reports string even when its backend OID is tid.
        if (id == "postgresql.tid" && (pg.GetDataTypeOID(ordinal) != wire.OID || pg.GetFieldType(ordinal) != typeof(NpgsqlTid)))
            throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal);
    }
    public Func<DbDataReader, int, T> Bind(SqlTypeDescriptor type) => (reader, i) =>
    {
        CheckWire(reader, i);
        if (reader.IsDBNull(i)) return Null(type);
        try { return ConvertValue(type, read is null ? reader.GetFieldValue<TStore>(i) : read(reader,i)); }
        catch (Exception error) when (error is InvalidCastException or OverflowException or FormatException)
        { throw Conversion(error); }
        // Npgsql 11.0.0's NUMERIC reader throws IndexOutOfRangeException for
        // ±Decimal.MaxValue with display scale 1. Its coefficient and scale
        // do not fit together in a CLR decimal. CheckWire validated the ordinal.
        catch (IndexOutOfRangeException error) when (id == "decimal" &&
            ((NpgsqlDataReader)reader).GetPostgresType(i).InternalName == "numeric")
        { throw Conversion(error); }
    };
    private T ConvertValue(SqlTypeDescriptor type, TStore value)
    {
        try
        {
            var result = decode(value);
            ParameterCapture.ValidateValue(type, result);
            if (result is DateOnly date && (date == DateOnly.MinValue || date == DateOnly.MaxValue) ||
                result is DateTime stamp && (stamp == DateTime.MinValue || stamp == DateTime.MaxValue))
                throw new OverflowException();
            return result;
        }
        catch (Exception error) when (error is FormatException or OverflowException or ArgumentException or KordaOrmException { Code: not "KORM-TYPE-008" })
        { throw Conversion(error); }
    }
    private static T Null(SqlTypeDescriptor type) => type.Nullability == SqlNullability.NonNull || default(T) is not null
        ? throw new KordaOrmException("KORM-MAP-003", "Read", "SQL NULL cannot populate the required column.") : default!;
    private KordaOrmException Conversion(Exception error) => new(
        id == "interval-day-second" ? "KORM-MAP-002" : "KORM-TYPE-005", "Read", $"Invalid PostgreSQL {id} value.", error);
}
