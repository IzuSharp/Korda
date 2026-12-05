using System.Globalization;

namespace Korda.Orm;

internal static class SqliteLiteralWriter
{
    internal static bool Write(LiteralNode node, ISqlWriter writer)
    {
        string? token = node.Value switch
        {
            TypedLiteral.BooleanValue boolean => boolean.Value ? "1" : "0",
            TypedLiteral.BytesValue bytes => "X'" + Convert.ToHexString(bytes.Value.AsSpan()) + "'",
            TypedLiteral.DecimalValue number => Quoted((number.Value == 0 ? 0m : number.Value).ToString("G29", CultureInfo.InvariantCulture)),
            TypedLiteral.GuidValue uuid => Quoted(uuid.Value.ToString("D")),
            TypedLiteral.DateValue date => Quoted(date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            TypedLiteral.TimeValue time when Exact(time.Value.Ticks, node.Type) =>
                Quoted(time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture)),
            TypedLiteral.TimestampValue timestamp when timestamp.Value.Kind == DateTimeKind.Unspecified && Exact(timestamp.Value.Ticks, node.Type) =>
                Quoted(timestamp.Value.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", CultureInfo.InvariantCulture)),
            TypedLiteral.InstantValue instant when instant.Value.Offset == TimeSpan.Zero && Exact(instant.Value.Ticks, node.Type) =>
                Quoted(instant.Value.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture)),
            TypedLiteral.TimeValue or TypedLiteral.TimestampValue or TypedLiteral.InstantValue =>
                throw new KordaOrmException("KORM-TYPE-005", "Sqlite.Literal", "The temporal literal exceeds the declared SQLite representation."),
            TypedLiteral.TextValue text when text.Value.Contains('\0') =>
                throw SqliteCapabilityTable.Unsupported(writer.Profile, "Sqlite.Literal", "text literal containing U+0000", "Literal.Value"),
            _ => null
        };
        if (token is null) return false;
        writer.Write(token);
        return true;
    }

    private static bool Exact(long ticks, SqlTypeDescriptor type)
    {
        var precision = Math.Min(type.Facets.Precision ?? 6, 6);
        long unit = 10;
        for (int digits = precision; digits < 6; digits++) unit *= 10;
        return ticks % unit == 0;
    }

    // Only culture-invariant numeric, UUID and temporal tokens reach this helper.
    private static string Quoted(string token) => "'" + token + "'";
}
