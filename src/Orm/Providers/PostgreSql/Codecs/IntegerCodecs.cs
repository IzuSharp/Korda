using System.Buffers.Binary;
using System.Data.Common;
using System.Globalization;
using System.Numerics;
using Npgsql;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    internal static class NumericRange
    {
        internal static readonly BigInteger ExclusiveLimit = BigInteger.Pow(10, 131072);
    }

    private void RegisterIntegerValues()
    {
        RegisterInteger<sbyte, short>("int8", NpgsqlDbType.Smallint);
        RegisterInteger<byte, short>("uint8", NpgsqlDbType.Smallint);
        RegisterInteger<ushort, int>("uint16", NpgsqlDbType.Integer);
        RegisterInteger<uint, long>("uint32", NpgsqlDbType.Bigint);
        string[] wires = ["int2", "int4", "int8", "numeric"];
        string[] aliases = ["postgresql.decimal-integer.exact.v1"];
        Add<BigInteger, BigInteger>("decimal-integer", NpgsqlDbType.Numeric, wires, value => value, value => value,
            aliases, read: ReadBigInteger, createOutput: static () => new NpgsqlParameter<BigInteger?>());
        Add<BigInteger?, BigInteger?>("decimal-integer", NpgsqlDbType.Numeric, wires, value => value, value => value,
            aliases, read: (reader, ordinal) => ReadBigInteger(reader, ordinal), createOutput: static () => new NpgsqlParameter<BigInteger?>());
    }

    private void RegisterInteger<T, TStore>(string id, NpgsqlDbType store)
        where T : struct, IBinaryInteger<T> where TStore : struct, IBinaryInteger<TStore>
    {
        string[] wires = ["int2", "int4", "int8"];
        static TStore DecodeWire(DbDataReader reader, int ordinal) => TStore.CreateChecked(ReadIntegral(reader, ordinal));
        Add<T, TStore>(id, store, wires, TStore.CreateChecked, T.CreateChecked, read: DecodeWire,
            createOutput: static () => new NpgsqlParameter<TStore?>());
        Add<T?, TStore?>(id, store, wires, value => TStore.CreateChecked(value!.Value), value => T.CreateChecked(value!.Value),
            read: (reader, ordinal) => DecodeWire(reader, ordinal), createOutput: static () => new NpgsqlParameter<TStore?>());
    }

    private static long ReadIntegral(DbDataReader reader, int ordinal) =>
        ((NpgsqlDataReader)reader).GetPostgresType(ordinal).InternalName switch
        {
            "int2" => reader.GetInt16(ordinal),
            "int4" => reader.GetInt32(ordinal),
            "int8" => reader.GetInt64(ordinal),
            _ => throw new InvalidCastException()
        };

    private static BigInteger ReadBigInteger(DbDataReader reader, int ordinal)
    {
        if (((NpgsqlDataReader)reader).GetPostgresType(ordinal).InternalName != "numeric")
            return new BigInteger(ReadIntegral(reader, ordinal));

        // PostgreSQL numeric_send uses an unsigned group count. Npgsql 11.0.0's
        // BigIntegerNumericConverter reads it as Int16. The final legal integral
        // group count (32,768) needs its original binary representation.
        const int header = 8, groups = 32768, maxBytes = header + groups * 2;
        long bytes = reader.GetBytes(ordinal, 0, null, 0, 0);
        if (bytes < maxBytes) return reader.GetFieldValue<BigInteger>(ordinal);
        if (bytes > maxBytes) throw new OverflowException("Nonintegral PostgreSQL NUMERIC.");
        var wire = new byte[maxBytes];
        if (reader.GetBytes(ordinal, 0, wire, 0, wire.Length) != maxBytes ||
            BinaryPrimitives.ReadUInt16BigEndian(wire) != groups ||
            BinaryPrimitives.ReadInt16BigEndian(wire.AsSpan(2)) != short.MaxValue)
            throw new FormatException("Expected 32768 integral base-10000 groups.");
        ushort sign = BinaryPrimitives.ReadUInt16BigEndian(wire.AsSpan(4));
        if (sign is not (0 or 0x4000)) throw new FormatException("Expected a finite PostgreSQL NUMERIC.");
        string digits = string.Create(groups * 4, wire, static (destination, source) =>
        {
            for (int i = 0; i < groups; i++)
            {
                ushort group = BinaryPrimitives.ReadUInt16BigEndian(source.AsSpan(header + i * 2));
                if (group > 9999) throw new FormatException("Invalid PostgreSQL NUMERIC digit.");
                group.TryFormat(destination.Slice(i * 4, 4), out _, "D4", CultureInfo.InvariantCulture);
            }
        });
        var magnitude = BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        return sign == 0 ? magnitude : -magnitude;
    }
}
