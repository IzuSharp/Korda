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
            ("text", TypedLiteral.TextValue text) when text.Value.Contains('\0') =>
                throw new KordaOrmException("KORM-TYPE-005", "Literal.Text", "PostgreSQL text cannot contain U+0000."),
            _ => null
        };
        if (token is null) return false;
        writer.Write(token);
        return true;
    }
}
