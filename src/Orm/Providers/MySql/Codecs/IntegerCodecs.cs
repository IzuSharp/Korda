using System.Globalization;
using System.Numerics;
using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

internal static class IntegerCodecs
{
    internal static readonly BigInteger ExclusiveLimit = BigInteger.Pow(10, 65);

    internal static bool Owns(string id) => id is "int8" or "uint8" or "uint16" or "uint32" or "decimal-integer";

    internal static bool IntegralWire(MySqlDbColumn column) => column.ProviderType is MySqlDbType.Byte or MySqlDbType.UByte
        or MySqlDbType.Int16 or MySqlDbType.UInt16 or MySqlDbType.Int24 or MySqlDbType.UInt24
        or MySqlDbType.Int32 or MySqlDbType.UInt32 or MySqlDbType.Int64 or MySqlDbType.UInt64;

    internal static T Read<T>(MySqlDataReader reader, int ordinal) where T : IBinaryInteger<T> =>
        ReaderCodec.Column(reader, ordinal).ProviderType switch
        {
            MySqlDbType.Byte => T.CreateChecked(reader.GetSByte(ordinal)),
            MySqlDbType.UByte => T.CreateChecked(reader.GetByte(ordinal)),
            MySqlDbType.Int16 => T.CreateChecked(reader.GetInt16(ordinal)),
            MySqlDbType.UInt16 => T.CreateChecked(reader.GetUInt16(ordinal)),
            MySqlDbType.Int24 or MySqlDbType.Int32 => T.CreateChecked(reader.GetInt32(ordinal)),
            MySqlDbType.UInt24 or MySqlDbType.UInt32 => T.CreateChecked(reader.GetUInt32(ordinal)),
            MySqlDbType.Int64 => T.CreateChecked(reader.GetInt64(ordinal)),
            MySqlDbType.UInt64 => T.CreateChecked(reader.GetUInt64(ordinal)),
            _ => throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal)
        };

    internal static BigInteger ReadBigInteger(MySqlDataReader reader, int ordinal) =>
        ScalarCodecs.DecimalWire(ReaderCodec.Column(reader, ordinal))
            ? Parse(reader.GetMySqlDecimal(ordinal).ToString())
            : Read<BigInteger>(reader, ordinal);

    internal static T IntegralOutput<T>(object value) where T : IBinaryInteger<T> => value switch
    {
        sbyte n => T.CreateChecked(n), byte n => T.CreateChecked(n), short n => T.CreateChecked(n), ushort n => T.CreateChecked(n),
        int n => T.CreateChecked(n), uint n => T.CreateChecked(n), long n => T.CreateChecked(n), ulong n => T.CreateChecked(n),
        _ => throw new InvalidCastException()
    };

    internal static BigInteger Output(object value) => value switch
    {
        MySqlDecimal exact => Parse(exact.ToString()),
        decimal exact when decimal.Truncate(exact) == exact => new BigInteger(exact),
        BigInteger integer => integer,
        _ => IntegralOutput<BigInteger>(value)
    };

    private static BigInteger Parse(string text)
    {
        var digits = text.AsSpan();
        int point = digits.IndexOf('.');
        if (point >= 0)
        {
            if (digits[(point + 1)..].ContainsAnyExcept('0')) throw new OverflowException("Non-integral MySQL DECIMAL.");
            digits = digits[..point];
        }
        return BigInteger.Parse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    }
}
