using System.Globalization;

namespace Korda.Orm;

// Source-inspired MariaDB literal spelling. jOOQ 3.21.10 DefaultBinding,
// 3c58109e7ab69772de75e640852935ee7e284177 (Apache-2.0). Bound values bypass this writer.
internal static class MariaDbLiteralWriter
{
    internal static bool TryWrite(LiteralNode literal, ISqlWriter writer)
    {
        switch (literal.Value)
        {
            case TypedLiteral.BytesValue bytes when literal.Type.Id.Value == "binary":
                writer.Write("X'" + Convert.ToHexString(bytes.Value.AsSpan()) + "'");
                break;
            case TypedLiteral.DateValue date when literal.Type.Id.Value == "date":
                if (date.Value.Year < 1000) throw Unsupported();
                writer.Write("DATE '" + date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'");
                break;
            case TypedLiteral.TimeValue time when literal.Type.Id.Value == "time":
                Temporal("TIME", time.Value.Ticks, time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
                break;
            case TypedLiteral.TimestampValue local when literal.Type.Id.Value == "timestamp":
                if (local.Value.Year < 1000) throw Unsupported();
                Temporal("DATETIME", local.Value.Ticks, local.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
                break;
            case TypedLiteral.InstantValue instant when literal.Type.Id.Value == "timestamptz" && instant.Value.Offset == TimeSpan.Zero:
                Instant(instant.Value.UtcDateTime);
                break;
            case TypedLiteral.TimestampValue { Value.Kind: DateTimeKind.Utc } utc when literal.Type.Id.Value == "timestamptz":
                Instant(utc.Value);
                break;
            case TypedLiteral.GuidValue uuid when literal.Type.Id.Value == "uuid":
                writer.Write("CAST('" + uuid.Value.ToString("D") + "' AS UUID)");
                break;
            default:
                return false;
        }
        return true;

        void Instant(DateTime value)
        {
            if (value < DateTime.UnixEpoch.AddSeconds(1) || value > DateTime.UnixEpoch.AddSeconds(int.MaxValue).AddMicroseconds(499999))
                throw Unsupported();
            Temporal("DATETIME", value.Ticks, value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
        }

        void Temporal(string target, long ticks, string text)
        {
            int precision = literal.Type.Facets.Precision ?? 6;
            if (precision is < 0 or > 6) throw Unsupported();
            long quantum = TimeSpan.TicksPerSecond;
            for (int i = 0; i < precision; i++) quantum /= 10;
            if (ticks % quantum != 0) throw Unsupported();
            writer.Write(FormattableString.Invariant($"CAST('{text}' AS {target}({precision}))"));
        }

        KordaOrmException Unsupported()
        {
            string feature = "mariadb.literal." + literal.Type.Id.Value;
            return MariaDbLowering.Unsupported(writer.Profile, feature, feature, "Literal.Value");
        }
    }
}
