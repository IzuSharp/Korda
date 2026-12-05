using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonIntervalResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { Id.Value: "interval-day-second" } target ||
            node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            SqliteJsonSequenceWriter.Parse(path.Value, out bool strict) is not { } steps) return false;
        var canonical = target with { Facets = target.Facets with { Precision = 6 } };
        int precision = target.Facets.Precision ?? 6;
        if (precision is < 0 or > 6 || canonical != SqlTypes.DayToSecond.Descriptor && canonical != SqlTypes.NullableDayToSecond.Descriptor ||
            !Supported(node.OnEmpty, precision) || !Supported(node.OnError, precision)) return false;
        bool itemError = MySqlJsonNumericDocument.CanValidateRoot(document, writer.Profile.Family) &&
            AlwaysFailsInterval(path.Value, strict);
        var selected = itemError ? (SqlJsonFixedMatch.Error, 0L) :
            SqlJsonIntervalLiteral.Select(document, steps, strict, node.Operation == FunctionId.JsonQuery, precision);
        if (selected is null) return false;
        var (match, micros) = selected.Value;
        string? wire = match == SqlJsonFixedMatch.Value ? micros.ToString(CultureInfo.InvariantCulture) : null;

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string rule = itemError ? "noninterval-item" : "literal-day-to-second";
        string availability = "json-path." + rule;
        string codec = profile.Family == DatabaseFamily.MySql ? "mysql.interval-day-second.micros.v1" : "mariadb.interval-day-second.micros.v1";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability,
                "document.mysql-family." + rule, ExpansionPhase.Dialect) ||
            !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains(codec))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        if (profile.Family == DatabaseFamily.MariaDb)
        {
            // The text protocol narrows CAST(small_value AS SIGNED) to Int32. An exact
            // intermediate fixes its width for the signed 64-bit microsecond reader.
            writer.Write("CAST(");
            MySqlJsonQueryTemporalWriter.WriteResult(node, writer, "DECIMAL(20,0)", wire, match, validateRoot: itemError);
            writer.Write(" AS SIGNED)");
        }
        else MySqlJsonQueryTemporalWriter.WriteResult(node, writer, "SIGNED", wire, match, validateRoot: itemError);
        return true;
    }

    private static bool AlwaysFailsInterval(string path, bool strict)
    {
        // type() returns a JSON type name. Strict single-member/index access either
        // selects one item or raises a structural error. Neither the type name nor a
        // boolean result can be read as an interval, with or without an array wrapper.
        // Lax member/index access and filters can instead produce an empty sequence.
        var text = path.AsSpan().Trim(" \t\r\n");
        if (text.SequenceEqual("$.type()") || text.SequenceEqual("lax $.type()")) return true;
        if (!strict || !text.StartsWith("strict ", StringComparison.Ordinal)) return false;
        int methodLength = text.EndsWith(".type()", StringComparison.Ordinal) ? 7 :
            text.EndsWith(".boolean()", StringComparison.Ordinal) ? 10 : 0;
        if (methodLength == 0) return false;
        var selector = text[7..^methodLength].Trim(" \t\r\n");
        // Escaped quoted members can cause an independent JSON path input error.
        return !selector.Contains('"') && SingleTargetJsonPath.Normalize(selector.ToString(), DatabaseFamily.MySql) is not null;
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
