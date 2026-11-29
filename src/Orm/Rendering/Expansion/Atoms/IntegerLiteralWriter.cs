using System.Globalization;
using System.Numerics;

namespace Korda.Orm;

internal static class IntegerLiteralWriter
{
    internal static bool TryWrite(LiteralNode literal, ISqlWriter writer)
    {
        string id = literal.Type.Id.Value;
        if (id is not ("int8" or "uint8" or "uint16" or "uint32" or "decimal-integer")) return false;
        var family = writer.Profile.Family;
        bool wide = id == "decimal-integer";
        string storeType = family switch
        {
            DatabaseFamily.PostgreSql => id switch
            {
                "int8" or "uint8" => "smallint", "uint16" => "integer", "uint32" => "bigint", _ => "numeric"
            },
            DatabaseFamily.MySql or DatabaseFamily.MariaDb => wide ? "DECIMAL(65,0)" : id == "int8" ? "SIGNED" : "UNSIGNED",
            DatabaseFamily.Sqlite => "INTEGER",
            _ => throw new KordaOrmException("KORM-DIALECT-001", "integer.literal.profile", "Unknown exact integer transport.") { Profile = writer.Profile }
        };
        string token = literal.Value switch
        {
            TypedLiteral.NullValue => "NULL",
            TypedLiteral.IntegerValue signed when id == "int8" && signed.Value is >= sbyte.MinValue and <= sbyte.MaxValue =>
                signed.Value.ToString(CultureInfo.InvariantCulture),
            TypedLiteral.UnsignedValue unsigned when id is "uint8" or "uint16" or "uint32" &&
                unsigned.Value <= (id == "uint8" ? byte.MaxValue : id == "uint16" ? ushort.MaxValue : uint.MaxValue) =>
                unsigned.Value.ToString(CultureInfo.InvariantCulture),
            TypedLiteral.BigIntegerValue integer when wide => DecimalToken(integer.Value, writer.Profile),
            _ => throw new KordaOrmException("KORM-TYPE-005", "integer.literal.carrier", "Integer carrier and descriptor disagree.")
        };
        writer.Write("CAST(" + token + " AS " + storeType + ")");
        return true;
    }

    private static string DecimalToken(BigInteger value, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.Sqlite)
        {
            if (value < long.MinValue || value > long.MaxValue) throw Range(profile);
            return ((long)value).ToString(CultureInfo.InvariantCulture);
        }
        int limit = profile.Family == DatabaseFamily.PostgreSql ? 131072 : 65;
        // Reject a very large value before allocating or converting its decimal representation.
        if (BigInteger.Abs(value).GetBitLength() > (long)Math.Ceiling(limit * Math.Log2(10))) throw Range(profile);
        string digits = value.ToString(CultureInfo.InvariantCulture);
        if (digits.Length - (value.Sign < 0 ? 1 : 0) > limit) throw Range(profile);
        return "'" + digits + "'";
    }

    private static KordaOrmException Range(SqlProfile profile) => new("KORM-DIALECT-001", "integer.literal.range",
        "The integral magnitude exceeds the exact range of the selected profile.") { Profile = profile };
}
