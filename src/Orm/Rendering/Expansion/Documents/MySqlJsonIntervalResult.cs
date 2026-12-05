using System.Globalization;
using System.Text.Json;
using FixedMatch = Korda.Orm.MySqlJsonQueryTemporalWriter.FixedMatch;

namespace Korda.Orm;

internal static class MySqlJsonIntervalResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { Id.Value: "interval-day-second" } target ||
            node.Arguments is not [LiteralNode document, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            document.Type != Sql.JsonType.Descriptor && document.Type != Sql.NullableJsonType.Descriptor ||
            SqliteJsonSequenceWriter.Parse(path.Value, out bool strict) is not { } steps ||
            steps.Any(step => step.Kind is not ('.' or '['))) return false;
        var canonical = target with { Facets = target.Facets with { Precision = 6 } };
        int precision = target.Facets.Precision ?? 6;
        if (precision is < 0 or > 6 || canonical != SqlTypes.DayToSecond.Descriptor && canonical != SqlTypes.NullableDayToSecond.Descriptor ||
            !Supported(node.OnEmpty, precision) || !Supported(node.OnError, precision)) return false;
        var match = FixedMatch.SqlNull;
        string? wire = null;
        if (document.Value is TypedLiteral.TextValue raw)
        {
            using var json = JsonDocument.Parse(raw.Value);
            if (SqliteJsonLiteralInput.TrySelectPortable(json.RootElement, steps, out var item))
            {
                bool query = node.Operation == FunctionId.JsonQuery;
                if (query)
                    while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
                if (item.ValueKind == JsonValueKind.Null)
                    match = query ? FixedMatch.Error : FixedMatch.SqlNull;
                else if (item.ValueKind is JsonValueKind.True or JsonValueKind.False ||
                    !query && item.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
                    match = FixedMatch.Error;
                else if (SqlJsonIntervalLiteral.TryMicroseconds(item, precision, out long value))
                {
                    wire = value.ToString(CultureInfo.InvariantCulture);
                    match = FixedMatch.Value;
                }
                else return false;
            }
            else if (steps.Count > 0 && steps[^1].Kind == '.' &&
                SqliteJsonLiteralInput.TrySelectPortable(json.RootElement, steps.GetRange(0, steps.Count - 1), out var parent) &&
                parent.ValueKind == JsonValueKind.Object && !parent.TryGetProperty(SqliteJsonFixedInput.MemberName(steps[^1].Path), out _))
                match = strict ? FixedMatch.Error : FixedMatch.Empty;
            else return false;
        }
        else if (document.Value is not TypedLiteral.NullValue) return false;

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        const string availability = "json-path.literal-day-to-second";
        string codec = profile.Family == DatabaseFamily.MySql ? "mysql.interval-day-second.micros.v1" : "mariadb.interval-day-second.micros.v1";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability,
                "document.mysql-family.literal-day-to-second", ExpansionPhase.Dialect) ||
            !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains(codec))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        if (profile.Family == DatabaseFamily.MariaDb)
        {
            // The text protocol narrows CAST(small_value AS SIGNED) to Int32. An exact
            // intermediate fixes its width for the signed 64-bit microsecond reader.
            writer.Write("CAST(");
            MySqlJsonQueryTemporalWriter.WriteResult(node, writer, "DECIMAL(20,0)", wire, match);
            writer.Write(" AS SIGNED)");
        }
        else MySqlJsonQueryTemporalWriter.WriteResult(node, writer, "SIGNED", wire, match);
        return true;
    }

    private static bool Supported(DocumentOutcome outcome, int precision) => outcome.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null or DocumentOnOutcome.Error => true,
        // Captures and structural literals have already passed their descriptor's tick quantum.
        // The selected fallback is an interval value and receives no second typmod conversion.
        DocumentOnOutcome.Value when outcome.DefaultValue is ParameterNode or
            LiteralNode { Value: TypedLiteral.IntervalValue or TypedLiteral.NullValue } => true,
        DocumentOnOutcome.Value when precision == 6 => outcome.DefaultValue is ColumnNode,
        _ => false
    };
}
