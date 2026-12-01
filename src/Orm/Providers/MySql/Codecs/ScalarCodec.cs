using System.Data;
using System.Data.Common;
using System.Numerics;
using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

// MySqlConnector 3.0.0 (95875a195369f0dd804f63ded2f95da3fed59ec2), public
// MySqlParameter, MySqlDbColumn and typed MySqlDataReader transport. No protocol code.
internal interface IMySqlWireCodec
{
    void CheckWire(MySqlDbColumn column);
}

internal sealed class ScalarCodec<T>(string id, MySqlDbType native, Func<MySqlDbColumn, bool> accepts,
    Func<MySqlDataReader, int, T> read, Func<T, object?> encode, Func<object, T> output)
    : IProviderWriteCodec<T>, IProviderReadCodec<T>, IProviderOutputCodec<T>, IMySqlWireCodec
{
    public void ValidateType(SqlTypeDescriptor type)
    {
        if (IntegerCodecs.Owns(id) && type.Facets != new TypeFacets()) throw Diagnostics.Facet();
        if (id == "interval-day-second" && type.Id.Value == id && type.Facets.Precision > 6)
            throw new KordaOrmException("KORM-DIALECT-001", id, "The elapsed interval exceeds the server's microsecond precision.");
        if (type.Id.Value != id || type.Facets.ElementType is not null || type.Facets.Domain is not null ||
            type.Facets.Length is not null && id is not ("text" or "binary") ||
            type.Facets.Precision is not null && (id switch
            {
                "decimal" => type.Facets.Precision is 0 or > 28,
                "timestamp" or "timestamptz" or "time" or "interval-day-second" => type.Facets.Precision > 6 || type.Facets.Scale is not null,
                _ => true
            })) throw Diagnostics.Facet();
    }

    public void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        ParameterConstraintValidator.Validate(type, value, occurrence);
        ValidateType(type.Descriptor);
        CheckValue(type.Descriptor, value);
    }

    private static void CheckValue(SqlTypeDescriptor type, T value)
    {
        ParameterCapture.ValidateValue(type, value);
        TemporalCodecs.CheckRange(type, value);
        if (value is float single && !float.IsFinite(single)) throw Diagnostics.Facet();
        if (value is BigInteger integer && BigInteger.Abs(integer) >= IntegerCodecs.ExclusiveLimit)
            throw new KordaOrmException("KORM-BIND-005", "Bind", "MySQL-family DECIMAL(65,0) supports at most 65 integral digits.");
        if (value is JsonText json) _ = json.ToString();
    }

    public DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        ValidateValue(type, value, occurrence);
        return Parameter(target, type, occurrence.Name, ParameterDirection.Input, value);
    }

    private DbParameter Parameter(in ParameterTarget target, SqlType<T> type, string name, ParameterDirection direction, T input)
    {
        if (target.Parameters is not MySqlParameterCollection || target.CreateParameter() is not MySqlParameter parameter)
            throw OrmSession.Incompatible();
        parameter.ParameterName = name;
        parameter.MySqlDbType = native switch
        {
            MySqlDbType.Text when type.Descriptor.Facets.Length is not null => MySqlDbType.VarChar,
            MySqlDbType.Blob when type.Descriptor.Facets.Length is not null => MySqlDbType.VarBinary,
            _ => native
        };
        parameter.Direction = direction;
        if (type.Descriptor.Facets.Precision is int p && id == "decimal")
        {
            parameter.Precision = checked((byte)p);
            parameter.Scale = checked((byte)(type.Descriptor.Facets.Scale ?? 0));
        }
        if (id == "decimal-integer")
        {
            parameter.Precision = 65;
            parameter.Scale = 0;
        }
        parameter.Value = direction == ParameterDirection.Output || input is null ? DBNull.Value : encode(input);
        return parameter;
    }

    public void CheckWire(MySqlDbColumn column)
    {
        if (!accepts(column)) throw ProviderCodecCatalog.Mismatch(column.ColumnName!, column.ColumnOrdinal!.Value);
    }

    public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
    {
        var column = ReaderCodec.Column(reader, ordinal);
        // A projected parameter can have the protocol's NULL-only column type. The declared reader
        // handles its DBNull and reports KORM-MAP-003 for a required result.
        if (column.ProviderType == MySqlDbType.Null) return;
        // A projected SQL predicate has a declared Boolean identity even when its wire
        // integer is wider than the prepared TINYINT parameter or stored column.
        if (id == "boolean" && IntegerCodecs.IntegralWire(column)) return;
        CheckWire(column);
    }

    public Func<DbDataReader, int, T> Bind(SqlTypeDescriptor type)
    {
        ValidateType(type);
        return (reader, ordinal) =>
        {
            if (reader.IsDBNull(ordinal)) return ReadNull(type, ordinal);
            try
            {
                T value = read((MySqlDataReader)reader, ordinal);
                CheckValue(type, value);
                return value;
            }
            catch (Exception e) when (e is InvalidCastException or OverflowException or FormatException or ArgumentException or KordaOrmException { Code: not "KORM-MAP-002" } or MySqlConversionException)
            {
                throw ConversionError(ordinal, e);
            }
        };
    }

    public void ValidateDirection(SqlType<T> type, ParameterDirection direction)
    {
        ValidateType(type.Descriptor);
        if (direction is not (ParameterDirection.Output or ParameterDirection.InputOutput)) throw OrmSession.Incompatible();
    }

    public DbParameter CreateOutput(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence)
    {
        ValidateDirection(type, direction);
        if (direction == ParameterDirection.InputOutput) ValidateValue(type, input, occurrence);
        return Parameter(target, type, occurrence.Name, direction, input);
    }

    public T ReadOutput(DbParameter parameter, SqlType<T> type)
    {
        if (parameter is not MySqlParameter) throw OrmSession.Incompatible();
        if (parameter.Value is DBNull or null) return ReadNull(type.Descriptor, null);
        try
        {
            T value = output(parameter.Value);
            CheckValue(type.Descriptor, value);
            return value;
        }
        catch (Exception e) when (e is InvalidCastException or OverflowException or FormatException or ArgumentException or KordaOrmException)
        {
            throw ConversionError(null, e);
        }
    }

    private static T ReadNull(SqlTypeDescriptor type, int? ordinal) => type.Nullability != SqlNullability.NonNull && default(T) is null
        ? default! : throw new KordaOrmException("KORM-MAP-003", "Read", "A required result was NULL.") { ColumnOrdinal = ordinal };

    private KordaOrmException ConversionError(int? ordinal, Exception inner) =>
        new(id == "interval-day-second" ? "KORM-MAP-002" : "KORM-TYPE-005", "Read", "A MySQL result cannot be represented exactly by the declared type.", inner) { ColumnOrdinal = ordinal };
}
