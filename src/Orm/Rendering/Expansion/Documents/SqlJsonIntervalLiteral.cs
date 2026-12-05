using System.Text.Json;

namespace Korda.Orm;

internal enum SqlJsonFixedMatch { Error = -1, Empty = 0, Value = 1, SqlNull = 2 }

internal static class SqlJsonIntervalLiteral
{
    internal static (SqlJsonFixedMatch Match, long Microseconds)? Select(SqlNode source,
        IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool strict, bool query, int precision)
    {
        if (source is not LiteralNode literal ||
            literal.Type != Sql.JsonType.Descriptor && literal.Type != Sql.NullableJsonType.Descriptor ||
            steps.Any(step => step.Kind is not ('.' or '['))) return null;
        if (literal.Value is TypedLiteral.NullValue) return (SqlJsonFixedMatch.SqlNull, 0);
        if (literal.Value is not TypedLiteral.TextValue raw) return null;
        using var document = JsonDocument.Parse(raw.Value);
        if (!SqliteJsonLiteralInput.TrySelectPortable(document.RootElement, steps, out var item))
        {
            // A missing member is empty in lax mode and a structural error in strict mode.
            if (steps.Count > 0 && steps[^1].Kind == '.' &&
                SqliteJsonLiteralInput.TrySelectPortable(document.RootElement, steps.Take(steps.Count - 1).ToArray(), out var parent) &&
                parent.ValueKind == JsonValueKind.Object && !parent.TryGetProperty(SqliteJsonFixedInput.MemberName(steps[^1].Path), out _))
                return (strict ? SqlJsonFixedMatch.Error : SqlJsonFixedMatch.Empty, 0);
            return null;
        }
        if (query)
            while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
        if (item.ValueKind == JsonValueKind.Null)
            return (query ? SqlJsonFixedMatch.Error : SqlJsonFixedMatch.SqlNull, 0);
        if (item.ValueKind is JsonValueKind.True or JsonValueKind.False ||
            !query && item.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            return (SqlJsonFixedMatch.Error, 0);
        if (SqlJsonElapsedInput.TryIsoDuration(item, precision, out long? isoDuration))
            return !query && isoDuration.HasValue ? (SqlJsonFixedMatch.Value, isoDuration.Value) : (SqlJsonFixedMatch.Error, 0);
        return SqlJsonElapsedInput.TryMicroseconds(item, precision, out long micros) ? (SqlJsonFixedMatch.Value, micros) : null;
    }
}
