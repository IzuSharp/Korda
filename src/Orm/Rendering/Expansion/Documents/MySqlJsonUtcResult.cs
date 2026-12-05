using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class MySqlJsonUtcResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        bool query = node.Operation == FunctionId.JsonQuery;
        if ((!query && node.Operation != FunctionId.JsonValue) || node.Returning is not { } target ||
            MySqlJsonConstructedResult.UtcPrecision(target) is not int precision ||
            writer.Profile.Settings.GetValueOrDefault("time_zone") != "+00:00" ||
            node.Arguments is not [LiteralNode or ParameterNode or ColumnNode or JsonConstructionNode, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            MySqlJsonMemberChain.Parse(path.Value, includeSimplePaths: true) is not { } chain ||
            node.OnEmpty.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject ||
            node.OnError.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject)
            return false;

        var sourceType = node.Arguments[0] switch
        {
            ParameterNode { ConversionId: null } parameter => parameter.Type,
            JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null,
                Arguments: [ColumnNode { ConversionId: null } item] } when MySqlJsonConstructedResult.FixedWidthInteger(item.Type) =>
                Sql.JsonType.Descriptor,
            // MySQL can store binary JSON that exceeds the current connection's packet
            // limit. Text conversion then loses the input, including NULs in keys or values.
            ColumnNode { ConversionId: null } column when writer.Profile.Family == DatabaseFamily.MariaDb => column.Type,
            _ => null
        };
        bool rootTypeName = (sourceType == Sql.JsonType.Descriptor || sourceType == Sql.NullableJsonType.Descriptor) &&
            chain.Steps is [MySqlJsonMemberChain.ItemMethod { Size: false }];
        string? wire = null;
        string? missingContext = null;
        var match = SqlJsonFixedMatch.Error;
        if (!rootTypeName)
        {
            if (node.Arguments[0] is not LiteralNode document ||
                document.Type != Sql.JsonType.Descriptor && document.Type != Sql.NullableJsonType.Descriptor ||
                SqliteJsonSequenceWriter.Parse(path.Value, out bool strict) is not { } steps ||
                !TryLiteral(document, steps, strict, query, precision, out match, out wire, out missingContext)) return false;
        }

        if (missingContext is not null) throw MySqlJsonTemporal.MissingContext(writer, query, missingContext);

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string availability = rootTypeName ? "json-path.root-type-utc" : "json-path.literal-utc";
        string lowering = rootTypeName ? "document.mysql-family.root-type-utc" : "document.mysql-family.literal-utc";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability, lowering, ExpansionPhase.Dialect) ||
            !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains("clock.utc-datetime"))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        MySqlJsonQueryTemporalWriter.WriteResult(node, writer, FormattableString.Invariant($"DATETIME({precision})"), wire, match, rootTypeName: rootTypeName);
        return true;
    }

    private static bool TryLiteral(LiteralNode document, List<SqliteJsonSequenceWriter.Step> steps, bool strict,
        bool query, int precision, out SqlJsonFixedMatch match, out string? wire, out string? missingContext)
    {
        wire = null;
        missingContext = null;
        match = SqlJsonFixedMatch.SqlNull;
        if (document.Value is TypedLiteral.TextValue raw)
        {
            using var json = JsonDocument.Parse(raw.Value);
            if (SqliteJsonLiteralInput.TrySelectPortable(json.RootElement, steps, out var item))
            {
                // The reason applies to the selected string, before QUERY serializes any wrapper.
                if (item.ValueKind == JsonValueKind.String)
                {
                    string text = item.GetString()!;
                    missingContext = SqlJsonTemporalContext.Missing(text, "timestamptz", query);
                    if (missingContext is not null) return true;
                    // A serialized tab, CR or LF is an escape sequence in QUERY. The same
                    // decoded word needs transaction start in VALUE, but fails QUERY conversion.
                    if (query && SqlJsonTemporalContext.Missing(text, "timestamptz", false) == "temporal-transaction-start")
                    {
                        match = SqlJsonFixedMatch.Error;
                        return true;
                    }
                }
                if (query)
                    while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
                if (item.ValueKind == JsonValueKind.Null)
                    match = query ? SqlJsonFixedMatch.Error : SqlJsonFixedMatch.SqlNull;
                else if (!query && item.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
                    match = SqlJsonFixedMatch.Error;
                else if (item.ValueKind == JsonValueKind.String && SqliteJsonTemporalLiteral.InvalidCompactClockWithOffset(item.GetString().AsSpan()))
                    match = SqlJsonFixedMatch.Error;
                else if (AbsoluteWire(item, precision, query) is { } absolute)
                {
                    wire = absolute;
                    match = SqlJsonFixedMatch.Value;
                }
                else return false;
            }
            // A missing object member is an empty sequence in lax mode and a structural error in strict mode.
            else if (steps.Count > 0 && steps[^1].Kind == '.' &&
                SqliteJsonLiteralInput.TrySelectPortable(json.RootElement, steps.GetRange(0, steps.Count - 1), out var parent) &&
                parent.ValueKind == JsonValueKind.Object && !parent.TryGetProperty(SqliteJsonFixedInput.MemberName(steps[^1].Path), out _))
                match = strict ? SqlJsonFixedMatch.Error : SqlJsonFixedMatch.Empty;
            else return false;
        }
        else if (document.Value is not TypedLiteral.NullValue) return false;

        return true;
    }

    private static string? AbsoluteWire(JsonElement item, int precision, bool query)
    {
        // QUERY converts serialized JSON text, including escapes. VALUE converts the decoded string.
        if (query && item.ValueKind == JsonValueKind.String && item.GetString()!.Any(char.IsControl)) return null;
        var culture = CultureInfo.InvariantCulture;
        string? canonical = SqliteJsonTemporalLiteral.Canonical(item, "timestamptz", precision);
        if (!DateTime.TryParseExact(canonical, "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", culture, DateTimeStyles.None, out var input))
            return null;
        // PostgreSQL rounds ties away from its 2000 epoch. The input is JSON text; the
        // narrower UTC codec checks the actual result only if it crosses the reader boundary.
        long quantum = TimeSpan.TicksPerMicrosecond;
        for (int digit = precision; digit < 6; digit++) quantum *= 10;
        long bias = quantum / 2 - (input.Year < 2000 ? 1 : 0);
        long ticks = (input.Ticks + bias) / quantum * quantum;
        if (ticks > DateTime.MaxValue.Ticks) return null;
        var rounded = new DateTime(ticks);
        return MySqlJsonTemporal.TimestampFits(rounded) ? rounded.ToString("yyyy-MM-dd HH:mm:ss.ffffff", culture) : null;
    }
}
