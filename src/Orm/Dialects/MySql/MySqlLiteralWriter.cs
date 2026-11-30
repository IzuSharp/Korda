using System.Globalization;

namespace Korda.Orm;

internal static class MySqlLiteralWriter
{
    internal static bool Write(LiteralNode literal, ISqlWriter writer)
    {
        switch (literal.Type.Id.Value, literal.Value)
        {
            case ("binary", TypedLiteral.BytesValue bytes):
                writer.Write("X'" + Convert.ToHexString(bytes.Value.AsSpan()) + "'");
                return true;
            case ("date", TypedLiteral.DateValue date):
                if (date.Value.Year < 1000) throw OutsideRange(writer, "date");
                writer.Write("DATE '" + date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'");
                return true;
            case ("time", TypedLiteral.TimeValue time):
                Temporal(time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture), time.Value.Ticks);
                return true;
            case ("timestamp", TypedLiteral.TimestampValue local):
                if (local.Value.Year < 1000 || local.Value > LocalMaximum) throw OutsideRange(writer, "timestamp");
                Temporal(local.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture), local.Value.Ticks);
                return true;
            case ("timestamptz", TypedLiteral.InstantValue instant):
                Instant(instant.Value.UtcDateTime);
                return true;
            case ("timestamptz", TypedLiteral.TimestampValue { Value.Kind: DateTimeKind.Utc } instant):
                Instant(instant.Value);
                return true;
            case ("uuid", TypedLiteral.GuidValue guid):
                writer.Write("'" + guid.Value.ToString("D") + "'");
                return true;
            default:
                return false;
        }

        void Instant(DateTime value)
        {
            if (value < InstantMinimum || value > InstantMaximum) throw OutsideRange(writer, "timestamptz");
            Temporal(value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture), value.Ticks);
        }

        void Temporal(string value, long ticks)
        {
            int precision = literal.Type.Facets.Precision ?? 6;
            if (precision > 6 || ticks % TimeSpan.TicksPerMicrosecond != 0)
                throw OutsideRange(writer, literal.Type.Id.Value);
            string name = literal.Type.Id.Value == "time" ? "TIME" : "DATETIME";
            writer.Write(FormattableString.Invariant($"CAST('{value}' AS {name}({precision}))"));
        }
    }

    private static readonly DateTime LocalMaximum = new DateTime(9999, 12, 31, 23, 59, 59).AddMicroseconds(499999);
    private static readonly DateTime InstantMinimum = DateTime.UnixEpoch.AddSeconds(1);
    private static readonly DateTime InstantMaximum = DateTime.UnixEpoch.AddSeconds(int.MaxValue).AddMicroseconds(499999);

    private static KordaOrmException OutsideRange(ISqlWriter writer, string id) =>
        new("KORM-DIALECT-001", "mysql.literal." + id, "The literal is outside the exact MySQL storage range.")
            { Profile = writer.Profile };
}
