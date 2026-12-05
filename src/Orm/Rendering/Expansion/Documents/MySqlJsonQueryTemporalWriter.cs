using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class MySqlJsonQueryTemporalWriter
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (MySqlBoundJsonQueryTemporal.TryWrite(node, writer)) return true;
        if (node.Returning is not { } target ||
            MySqlJsonTemporal.Store(MySqlJsonTemporal.Optional(target) ?? target) is not { } store ||
            node.Arguments is not [LiteralNode or ParameterNode or ColumnNode, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            MySqlJsonMemberChain.Parse(path.Value, includeSimplePaths: true) is not { } chain)
            return false;

        var document = node.Arguments[0];
        bool typeName = chain.Steps.LastOrDefault() is MySqlJsonMemberChain.ItemMethod { Size: false };
        if (typeName && !chain.Steps.SkipLast(1).All(step => step is MySqlJsonMemberChain.Member or
                MySqlJsonMemberChain.Subscript or MySqlJsonMemberChain.ArrayElements or MySqlJsonMemberChain.Filter)) return false;
        if (node.OnEmpty.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject ||
            node.OnError.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject) return false;
        string? wire = null;
        if (!typeName)
        {
            if (document is not LiteralNode { Value: TypedLiteral.TextValue raw } ||
                SqliteJsonSequenceWriter.Parse(path.Value, out _) is not { } steps) return false;
            using var json = JsonDocument.Parse(raw.Value);
            if (!SqliteJsonLiteralInput.TrySelectPortable(json.RootElement, steps, out var selected) ||
                !TryLiteralWire(selected, store, out wire)) return false;
        }

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string availability = typeName ? "json-query.item-type-temporal" : "json-query.literal-temporal";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability,
                "document.mysql-family.temporal-json-item", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");

        WriteResult(node, writer, store, wire, FixedMatch.Value, typeName ? chain : null);
        return true;
    }

    internal enum FixedMatch { Error = -1, Empty = 0, Value = 1, SqlNull = 2 }

    internal static void WriteResult(JsonConstructionNode node, ISqlWriter writer, string store, string? wire,
        FixedMatch match, MySqlJsonMemberChain? chain = null, bool rootTypeName = false)
    {
        var profile = writer.Profile;
        var document = node.Arguments[0];
        var mariaColumn = profile.Family == DatabaseFamily.MariaDb ? document as ColumnNode : null;
        string alias = MySqlJsonScalarScope.Prefix(node, writer, Unsupported) + (mariaColumn is null ? "j" : "status");
        string present = alias + ".present";
        writer.Write("(SELECT CAST(CASE ");
        if (rootTypeName)
            writer.Write("WHEN " + present + "<-1 THEN ABS(" + present + ") ");
        writer.Write("WHEN " + present + "=0 THEN ");
        WriteOutcome(node.OnEmpty, true, present, store, writer);
        if (wire is not null)
            writer.Write(" WHEN " + present + "=1 THEN '" + wire + "'");
        if (match == FixedMatch.SqlNull || rootTypeName) writer.Write(" WHEN " + present + "=2 THEN NULL");
        writer.Write(" ELSE ");
        WriteOutcome(node.OnError, false, present, store, writer);
        writer.Write(" END AS " + store + ") FROM ");
        // A fixed literal and selector established the path outcome. Keep both
        // SQL defaults in their original lazy branches without sending a possibly
        // large or non-binary64 JSON sibling through MySQL's binary JSON parser.
        if (rootTypeName && document is JsonConstructionNode)
        {
            // A single fixed-width integer column produces a valid JSON array even for
            // SQL NULL. Visit the caller's expression; its root has exactly one type name.
            writer.Write("JSON_TABLE(");
            writer.Visit(document, 0);
            writer.Write(",'$' COLUMNS(present FOR ORDINALITY))");
        }
        else if (rootTypeName && mariaColumn is not null)
            MySqlJsonNumericDocument.WriteMariaRootTypeSource(mariaColumn, alias, writer);
        else if (rootTypeName)
        {
            // A valid document has exactly one type name. Validate the entire input once, even when the fallback is NULL.
            writer.Write("(SELECT ");
            MySqlJsonNumericDocument.Write(writer, () => MySqlJsonScalarText.WriteDocumentText(document, writer),
                MySqlJsonNumericDocument.Result.RootTypeStatus);
            writer.Write(" AS present LIMIT 1)");
        }
        else if (chain is null) writer.Write(FormattableString.Invariant($"(SELECT {(int)match} AS present)"));
        else if (mariaColumn is not null) MariaJsonColumnMembers.WriteCardinalitySource(mariaColumn, chain, writer);
        else chain.Write(document, false, writer, keepNumberText: profile.Family == DatabaseFamily.MySql);
        writer.Write(" AS " + alias + ")");
    }

    internal static void WriteOutcome(DocumentOutcome outcome, bool empty, string present, string store, ISqlWriter writer)
    {
        if (outcome.Policy == DocumentOnOutcome.Error)
        {
            if (writer.Profile.Family == DatabaseFamily.MariaDb)
                writer.Write("(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + present + " IS NOT NULL)");
            else if (empty)
                writer.Write("JSON_VALUE(JSON_OBJECT('present'," + present + "), '$.missing' RETURNING DATE ERROR ON EMPTY)");
            else writer.Write("CAST(18446744073709551615 AS UNSIGNED)+IF(" + present + " IS NULL,0,1)");
            return;
        }
        if (outcome.DefaultValue is LiteralNode { Value: TypedLiteral.InstantValue or TypedLiteral.IntervalValue })
        {
            writer.Visit(outcome.DefaultValue, 0);
            return;
        }
        MySqlJsonOutcome.WriteOutcome(writer, MySqlJsonOutcome.Fallback(outcome, store, Unsupported), outcome, store);
    }

    // PostgreSQL's temporal input ignores punctuation around a singleton value.
    // Distinct values inside an array, session-relative words and ambiguous date
    // formats require other semantic and physical-domain proofs.
    // A recognized input outside the provider's physical range takes ON ERROR.
    // An unknown spelling still needs a separate input grammar before admission.
    private static bool TryLiteralWire(JsonElement item, string store, out string? wire)
    {
        wire = null;
        while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
        string? text = item.ValueKind switch
        {
            JsonValueKind.String => item.GetString(),
            JsonValueKind.Number => item.GetRawText(),
            _ => null
        };
        if (text is null) return false;
        if (item.ValueKind == JsonValueKind.String && SqliteJsonTemporalLiteral.InvalidCompactClockWithOffset(text)) return true;
        bool time = MySqlJsonTemporal.IsTime(store);
        string kind = store == "DATE" ? "date" : time ? "time" : "timestamp";
        text = SqliteJsonTemporalLiteral.Canonical(item, kind) ?? text;
        var culture = CultureInfo.InvariantCulture;
        if (store == "DATE")
        {
            if (Date(text) is not { } date) return false;
            if (date.Year >= 1000) wire = date.ToString("yyyy-MM-dd", culture);
            return true;
        }

        int precision = store[^2] - '0';
        DateTime value;
        if (time)
        {
            if (!TimeOnly.TryParseExact(text, ["HH:mm:ss", "HH:mm:ss.FFFFFF"], culture, DateTimeStyles.None, out var clock))
                return false;
            // TimeOnly maps 24:00 to midnight. The SQL value is the end of
            // the day, outside the provider's time-of-day carrier.
            if (text.StartsWith("24:", StringComparison.Ordinal)) return true;
            value = DateOnly.MinValue.ToDateTime(clock);
        }
        else if (Date(text) is { } day) value = day.ToDateTime(TimeOnly.MinValue);
        else if (!DateTime.TryParseExact(text, ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFF",
                "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFF"], culture, DateTimeStyles.None, out value))
            return false;

        long scale = 10;
        for (int i = precision; i < 6; i++) scale *= 10;
        long bias = scale / 2 - (!time && value.Year < 2000 ? 1 : 0);
        long ticks = (value.Ticks + bias) / scale * scale;
        if (ticks > DateTime.MaxValue.Ticks || time && ticks >= TimeSpan.TicksPerDay) return true;
        var rounded = new DateTime(ticks);
        if (!time && (!MySqlJsonTemporal.TimestampFits(value) || !MySqlJsonTemporal.TimestampFits(rounded))) return true;
        wire = rounded.ToString(time ? "HH:mm:ss.ffffff" : "yyyy-MM-dd HH:mm:ss.ffffff", culture);
        return true;
    }

    private static DateOnly? Date(string text)
    {
        if (text == "epoch") return new DateOnly(1970, 1, 1);
        var culture = CultureInfo.InvariantCulture;
        if (DateOnly.TryParseExact(text, ["yyyy-MM-dd", "yyyyMMdd"], culture, DateTimeStyles.None, out var date))
            return date;
        if (text.Length != 8 || text[4] != '-' ||
            !int.TryParse(text.AsSpan(0, 4), NumberStyles.None, culture, out int year) || year < 1 ||
            !int.TryParse(text.AsSpan(5), NumberStyles.None, culture, out int ordinal) ||
            ordinal < 1 || ordinal > (DateTime.IsLeapYear(year) ? 366 : 365)) return null;
        return new DateOnly(year, 1, 1).AddDays(ordinal - 1);
    }

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "A temporal JSON_QUERY fallback requires a typed literal, parameter or visible column.");
}
