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
        bool validatedSource = MySqlJsonNumericDocument.CanValidateRoot(document, writer.Profile.Family);
        bool itemError = validatedSource && AlwaysFailsInterval(path.Value, strict);
        var selector = path.Value.AsSpan().Trim(" \t\r\n");
        bool size = validatedSource && (selector is "$.size()" or "lax $.size()" or "strict $.size()") &&
            document is ColumnNode or JsonConstructionNode { NullPolicy: DocumentNullPolicy.Default or DocumentNullPolicy.Null };
        var selected = itemError || size ? (SqlJsonFixedMatch.Error, 0L) :
            SqlJsonIntervalLiteral.Select(document, steps, strict, node.Operation == FunctionId.JsonQuery, precision);
        if (selected is null) return false;
        var (match, micros) = selected.Value;
        string? wire = match == SqlJsonFixedMatch.Value ? micros.ToString(CultureInfo.InvariantCulture) : null;

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string rule = itemError ? "noninterval-item" : size ? "day-to-second-size" : "literal-day-to-second";
        string availability = "json-path." + rule;
        string codec = profile.Family == DatabaseFamily.MySql ? "mysql.interval-day-second.micros.v1" : "mariadb.interval-day-second.micros.v1";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability,
                "document.mysql-family." + rule, ExpansionPhase.Dialect) ||
            !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains(codec))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        Action<string>? sizeBranch = size ? present => WriteSizeBranch(document, strict, present, writer) : null;
        if (profile.Family == DatabaseFamily.MariaDb)
        {
            // The text protocol narrows CAST(small_value AS SIGNED) to Int32. An exact
            // intermediate fixes its width for the signed 64-bit microsecond reader.
            writer.Write("CAST(");
            MySqlJsonQueryTemporalWriter.WriteResult(node, writer, "DECIMAL(20,0)", wire, match, validateRoot: itemError || size, writeValueBranch: sizeBranch);
            writer.Write(" AS SIGNED)");
        }
        else MySqlJsonQueryTemporalWriter.WriteResult(node, writer, "SIGNED", wire, match, validateRoot: itemError || size, writeValueBranch: sizeBranch);
        return true;
    }

    private static void WriteSizeBranch(SqlNode document, bool strict, string present, ISqlWriter writer)
    {
        if (document is JsonConstructionNode array)
        {
            // Each integer, including a SQL NULL, produces one JSON array element.
            long micros = array.Arguments.Length * 1_000_000L;
            writer.Write(FormattableString.Invariant($" WHEN {present}=1 THEN {micros}"));
            return;
        }
        // A MariaDB JSON column retains its text and the complete JSONB input check
        // has already run. Strict size() fails on non-arrays, lax wraps them once.
        writer.Write(" WHEN " + present + "=-1 AND JSON_TYPE(");
        writer.Visit(document, 0);
        writer.Write(")='ARRAY' THEN CAST(JSON_LENGTH(");
        writer.Visit(document, 0);
        writer.Write(") AS SIGNED)*1000000");
        if (!strict) writer.Write(" WHEN " + present + "=-1 THEN 1000000");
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
