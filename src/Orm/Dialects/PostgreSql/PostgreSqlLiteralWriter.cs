using System.Globalization;

namespace Korda.Orm;

internal static class PostgreSqlLiteralWriter
{
    internal static bool TryWrite(LiteralNode literal, ISqlWriter writer)
    {
        string? token = (literal.Type.Id.Value, literal.Value) switch
        {
            ("binary", TypedLiteral.BytesValue bytes) =>
                "decode('" + Convert.ToHexStringLower(bytes.Value.AsSpan()) + "', 'hex')",
            ("uuid", TypedLiteral.GuidValue uuid) => $"UUID '{uuid.Value:D}'",
            ("date", TypedLiteral.DateValue date) =>
                "DATE '" + date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'",
            ("time", TypedLiteral.TimeValue time) =>
                Temporal(literal.Type, time.Value.Ticks, time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture), writer),
            ("timestamp", TypedLiteral.TimestampValue timestamp) when timestamp.Value.Kind == DateTimeKind.Unspecified =>
                Temporal(literal.Type, timestamp.Value.Ticks, timestamp.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture), writer),
            ("timestamptz", TypedLiteral.InstantValue instant) when instant.Value.Offset == TimeSpan.Zero =>
                Temporal(literal.Type, instant.Value.Ticks, instant.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff'+00:00'", CultureInfo.InvariantCulture), writer),
            ("text", TypedLiteral.TextValue text) when text.Value.Contains('\0') =>
                throw new KordaOrmException("KORM-TYPE-005", "Literal.Text", "PostgreSQL text cannot contain U+0000."),
            _ => null
        };
        if (token is null) return false;
        writer.Write(token);
        return true;
    }

    private static string Temporal(SqlTypeDescriptor type, long ticks, string value, ISqlWriter writer)
    {
        // PostgreSQL time and timestamp store at most six fractional digits.
        if (ticks % 10 != 0)
            throw new KordaOrmException("KORM-TYPE-006", "Literal.Temporal", "PostgreSQL cannot preserve sub-microsecond precision.");
        return "CAST('" + value + "' AS " + PostgreSqlTypeNames.ForCast(type, writer) + ")";
    }
}
