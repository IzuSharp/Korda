namespace Korda.Orm;

internal static class MySqlBoundJsonQueryTemporal
{
    internal static void CheckValueContext(JsonConstructionNode node, RenderContext context)
    {
        if (node is not { Operation: FunctionId.JsonValue, Returning: { } target,
                Arguments: [ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } document, var path] } ||
            target.Id.Value is not ("date" or "time" or "timestamp") || !SqliteJsonFrozenTemporal.Supports(target) ||
            context.FrozenProjectionRuns(node) != true) return;
        // This query will evaluate its sole projection. Constrain just the physical uses of the
        // original document, preserving the provider's existing VALUE conversion and parameter order.
        JsonTemporalMemberConstraint? member = path switch
        {
            LiteralNode { Value: TypedLiteral.TextValue literal } when SqliteMemberIndexPath.Accepts(literal.Value, allowNullCharacter: false, allowArrayWildcard: true)
                => new(null, target, false) { LiteralPath = literal.Value },
            ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } selector
                => new(null, target, false) { PathSlot = selector.Slot },
            _ => null
        };
        if (member is not null) context.RequireTemporalContext(document.Slot, member);
    }

    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { } type) return false;
        int? utc = MySqlJsonConstructedResult.UtcPrecision(type);
        bool query = node.Operation == FunctionId.JsonQuery;
        string? store = utc is { } precision ? FormattableString.Invariant($"DATETIME({precision})") :
            MySqlJsonTemporal.Store(MySqlJsonTemporal.Optional(type) ?? type);
        if (store is null || utc.HasValue && writer.Profile.Settings.GetValueOrDefault("time_zone") != "+00:00" ||
            node.Arguments is not [ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } document, var path] ||
            writer is not RenderContext context ||
            node.OnEmpty.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject ||
            node.OnError.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject)
            return false;
        var literalPath = (path as LiteralNode)?.Value as TypedLiteral.TextValue;
        var chain = literalPath is not null ? MySqlJsonMemberChain.Parse(literalPath.Value, includeSimplePaths: true) : null;
        var pathParameter = path as ParameterNode;
        bool unwrapped = query && node.Wrapper is JsonWrapper.Default or JsonWrapper.Without;
        bool? executes = context.FrozenProjectionRuns(node, out bool fromTable, allowStoredPathRows: path is ColumnNode && context.Profile.Family == DatabaseFamily.MySql);
        var storedPath = (fromTable || executes == false) && (!query || unwrapped) && type.Id.Value == "date" && context.Profile.Family == DatabaseFamily.MySql &&
            path is ColumnNode column && MySqlStoredJsonPath.Table(document, column, writer) is not null ? column : null;
        bool conditionalDate = fromTable && unwrapped && type.Id.Value == "date" &&
            chain is { Strict: false, Steps: [MySqlJsonMemberChain.Member] };
        if (!executes.HasValue && !conditionalDate && storedPath is null) return false;
        // MySQL's native VALUE already handles literal outcomes. A dynamic
        // fallback needs the full match count before choosing a date or a default.
        bool dynamicFallback = node.OnEmpty.DefaultValue is ParameterNode or ColumnNode ||
            node.OnError.DefaultValue is ParameterNode or ColumnNode;
        bool wildcard = unwrapped || !query && type.Id.Value == "date" &&
            (writer.Profile.Family == DatabaseFamily.MariaDb || dynamicFallback);
        JsonTemporalMemberConstraint member;
        if (chain is { Strict: false, Steps: [MySqlJsonMemberChain.Member single] })
            member = new(single.Selection.Name, type, query);
        else if (chain is not null && literalPath is not null && SqliteMemberIndexPath.Accepts(literalPath.Value, allowNullCharacter: false, allowArrayWildcard: wildcard))
            member = new(null, type, query) { LiteralPath = literalPath.Value };
        else if (pathParameter is { ConversionId: null, Constraint: ParameterValueConstraint.None })
            member = new(null, type, query) { PathSlot = pathParameter.Slot };
        else if (storedPath is not null)
            member = new(null, type, query);
        else return false;
        if (unwrapped) member = member with { UnwrappedQuery = true };

        bool calendar = type.Id.Value == "date";
        string availability = storedPath is not null ? (query ? "json-query.frozen-document-row-path-date" : "json-value.frozen-document-row-path-date") :
            conditionalDate ? "json-query.conditional-table-date" : utc.HasValue ? "json-path.frozen-utc" :
            query ? "json-query.frozen-temporal" : "json-value.frozen-date";
        string lowering = utc.HasValue ? "document.mysql-family.frozen-utc" : "document.mysql-family.temporal-json-item";
        if (!ExpansionLowering.Emulated(context.Capabilities, "document.returning", availability, lowering, ExpansionPhase.Dialect) ||
            utc.HasValue && !context.Capabilities.Require("document.returning", availability).RequiredCodecIds.Contains("clock.utc-datetime"))
            throw ExpansionSelect.Unsupported(writer.Profile, "document.returning.unimplemented-or-invalid-rule");

        // Retain the original document and validate all its JSONB tokens before selecting a member.
        // The bind restriction only establishes the selected string's lexical form.
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        var constraint = storedPath is not null ? ParameterValueConstraint.MySqlJsonRowPathDate :
            conditionalDate ? ParameterValueConstraint.MySqlJsonConditionalDateMember : ParameterValueConstraint.MySqlJsonTemporalMember;
        void Document() => WriteDocument(true);
        void WriteDocument(bool inspectMember)
        {
            bool validate = executes != false && inspectMember;
            var parameter = context.CollectParameter(document.Slot, -1, document.Type,
                validate ? constraint : ParameterValueConstraint.None, validate ? member : null);
            // MariaDB can materialize JSON_TABLE even under LIMIT 0 on the outer query.
            // Retain its typed parameter while keeping the unvisited document out of the input function.
            writer.Write(executes != false ? parameter : "CASE WHEN FALSE THEN " + parameter + " ELSE NULL END");
        }
        // Both servers can materialize a constant JSON_TABLE before reading the
        // outer table. Feed it a harmless SQL NULL on invalid input, and raise
        // the input error in the outer projection only when a row is visited.
        bool conditionalInput = conditionalDate || storedPath is not null;
        var documentResult = conditionalInput ? MySqlJsonNumericDocument.Result.DocumentOrNull : MySqlJsonNumericDocument.Result.Document;
        // The path guard contains an integer error expression. Retain the DATE wire
        // descriptor of the projection even when that branch is never selected.
        if (storedPath is not null) writer.Write("CAST(");
        if (conditionalInput)
        {
            writer.Write("CASE WHEN ABS(");
            MySqlJsonNumericDocument.Write(writer, Document, MySqlJsonNumericDocument.Result.RootTypeStatus);
            writer.Write(") IN (1,2) THEN ");
        }
        if (storedPath is not null)
            MySqlStoredJsonPath.WritePathGuard(storedPath, writer, () =>
            {
                writer.Write("CASE WHEN ");
                WriteDocument(false);
                writer.Write(" IS NULL THEN NULL ELSE ");
                MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnError, false,
                    "COALESCE(CHAR_LENGTH(" + MySqlStoredJsonPath.Column(storedPath, writer) + "),0)", store, writer);
                writer.Write(" END");
            });
        bool nestedDate = query && calendar;
        writer.Write(nestedDate ? "(WITH RECURSIVE " : "(WITH ");
        if (mysql)
        {
            // Materialize the original parameter before MySQL's JSON_TABLE rewrite.
            // Bare prepared text is materialized as VARCHAR(65535). Retain the whole source,
            // including invalid JSONB tokens after that boundary.
            writer.Write("frozen_source AS (SELECT CONCAT(CONVERT(");
            Document();
            writer.Write(" USING utf8mb4),REPEAT('',@@max_allowed_packet)) AS raw_doc LIMIT 1),frozen_input AS (SELECT ");
            MySqlJsonNumericDocument.Write(writer, () => writer.Write("frozen_source.raw_doc"), documentResult);
            writer.Write(" AS doc FROM frozen_source LIMIT 1),");
        }
        writer.Write(nestedDate ? "selected_date AS (SELECT j.present,j.v FROM " :
            "frozen_words AS (SELECT j.present,JSON_TYPE(j.v) kind,JSON_UNQUOTE(j.v) word FROM ");
        void Input()
        {
            if (mysql) writer.Write("(SELECT doc FROM frozen_input)");
            // MariaDB resolves JSON_TABLE input CTEs inside its own query block.
            else MySqlJsonNumericDocument.Write(writer, Document, documentResult);
        }
        if (storedPath is not null) MySqlBoundJsonPath.Write(document, storedPath, false, writer, mysql, Input);
        else if (pathParameter is not null) MySqlBoundJsonPath.Write(document, pathParameter, false, writer, mysql, Input);
        else chain!.Write(document, false, writer, mysql, Input);
        writer.Write(" AS j LIMIT 1),");
        if (nestedDate)
        {
            // PostgreSQL DATE input accepts a scalar inside nested singleton arrays. Keep
            // VALUE's container error and the selector's original cardinality separate.
            writer.Write("date_items(present,v) AS (SELECT present,v FROM selected_date UNION ALL " +
                "SELECT present,JSON_EXTRACT(v,'$[0]') FROM date_items WHERE JSON_TYPE(v)='ARRAY' AND JSON_LENGTH(v)=1)," +
                "frozen_words AS (SELECT present,JSON_TYPE(v) AS kind,JSON_UNQUOTE(v) AS word FROM date_items " +
                "WHERE COALESCE(JSON_TYPE(v),'NULL')<>'ARRAY' OR JSON_LENGTH(v)<>1 LIMIT 1),");
        }
        writer.Write("frozen_item AS (SELECT present,kind,");
        // The lexical-preserving MySQL walk adds a terminal tilde to JSON strings containing escapes.
        writer.Write(mysql ? "IF(RIGHT(word,1)='~',LEFT(word,CHAR_LENGTH(word)-1),word)" : "word");
        writer.Write(" AS item FROM frozen_words LIMIT 1)");
        if (utc.HasValue) MySqlBoundJsonUtcWire.WriteSource(writer);
        if (calendar) MySqlFrozenJsonDate.WriteSource(writer, query);
        writer.Write(" SELECT CAST(CASE WHEN ");
        if (mysql) writer.Write("(SELECT raw_doc FROM frozen_source)");
        else WriteDocument(false);
        writer.Write(" IS NULL THEN NULL WHEN present=0 THEN ");
        // Keep the caller's qualified fallback columns visible inside the scalar SELECT.
        string alias = conditionalInput ? MySqlJsonScalarScope.Prefix(node, writer,
            () => ExpansionSelect.Unsupported(writer.Profile, "document.json-table-path.default-scope")) + "j" : "frozen_item";
        MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnEmpty, true, alias + ".present", store, writer);
        if (!query) writer.Write(" WHEN present=1 AND (kind='NULL' OR kind IS NULL) THEN NULL");
        writer.Write(" WHEN present=1 AND kind='STRING' AND ");
        string valid = "TRUE";
        if (!MySqlJsonTemporal.IsTime(store))
        {
            const string year = "CAST(LEFT(item,4) AS UNSIGNED)", month = "CAST(SUBSTR(item,6,2) AS UNSIGNED)",
                day = "CAST(SUBSTR(item,9,2) AS UNSIGNED)";
            // Validate the calendar before invoking either server's mode-dependent temporal casts.
            valid = year + ">=1000 AND " + month + " BETWEEN 1 AND 12 AND " + day + " BETWEEN 1 AND CASE " +
                "WHEN " + month + "=2 THEN 28+(" + year + "%4=0 AND (" + year + "%100<>0 OR " + year +
                "%400=0)) WHEN " + month + " IN (4,6,9,11) THEN 30 ELSE 31 END";
        }
        string value = "item";
        if (utc is int output)
        {
            // The source CTE has already validated the calendar before forming this SQL instant.
            value = output == 6 ? "utc_value" : MySqlJsonTemporal.RoundConstructed("utc_value", store, output, utcInstant: false).Value;
            valid = "utc_value IS NOT NULL";
        }
        else if (type.Facets.Precision is < 6 and int digits)
        {
            var rounded = MySqlJsonTemporal.RoundConstructed("item", store, digits, utcInstant: false);
            value = rounded.Value;
            valid = "CASE WHEN " + valid + " THEN NOT (" + rounded.Invalid + ") ELSE FALSE END";
        }
        else if (type.Id.Value == "timestamp")
            valid += " AND REPLACE(item,'T',' ')<='" + MySqlJsonTemporal.LastTimestampText + "'";
        writer.Write(valid + " THEN " + value + " ELSE ");
        MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnError, false, alias + ".present", store, writer);
        string resultSource = utc.HasValue ? "utc_result AS frozen_item" : calendar ? "date_input AS " + alias : "frozen_item";
        writer.Write(" END AS " + store + ") FROM " + resultSource + ")");
        if (storedPath is not null) writer.Write(" END)");
        if (conditionalInput) writer.Write(" END");
        if (storedPath is not null) writer.Write(" AS DATE)");
        return true;
    }
}
