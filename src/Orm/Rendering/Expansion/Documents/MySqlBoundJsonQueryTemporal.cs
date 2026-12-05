namespace Korda.Orm;

internal static class MySqlBoundJsonQueryTemporal
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { } type || MySqlJsonTemporal.Store(MySqlJsonTemporal.Optional(type) ?? type) is not { } store ||
            node.Arguments is not [ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } document, var path] ||
            writer is not RenderContext context || !context.IsSingleProjection(node) ||
            node.OnEmpty.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject ||
            node.OnError.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject)
            return false;
        var chain = path is LiteralNode { Value: TypedLiteral.TextValue text }
            ? MySqlJsonMemberChain.Parse(text.Value, includeSimplePaths: true) : null;
        var pathParameter = path as ParameterNode;
        JsonTemporalMemberConstraint member;
        if (chain is { Steps: [MySqlJsonMemberChain.Member single] })
            member = new(single.Selection.Name, type, true);
        else if (pathParameter is { ConversionId: null, Constraint: ParameterValueConstraint.None })
            member = new(null, type, true) { PathSlot = pathParameter.Slot };
        else return false;

        if (!ExpansionLowering.Emulated(context.Capabilities, "document.returning", "json-query.frozen-temporal",
                "document.mysql-family.temporal-json-item", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(writer.Profile, "document.returning.unimplemented-or-invalid-rule");

        // Retain the original document and validate all its JSONB tokens before selecting a member.
        // The bind restriction only establishes the selected string's lexical form.
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        void Document() => writer.Write(context.CollectParameter(document.Slot, -1, document.Type,
            ParameterValueConstraint.MySqlJsonTemporalMember, member));
        writer.Write("(WITH ");
        if (mysql)
        {
            // Materialize the original parameter before MySQL's JSON_TABLE rewrite.
            writer.Write("frozen_source AS (SELECT ");
            Document();
            writer.Write(" AS raw_doc LIMIT 1),frozen_input AS (SELECT ");
            MySqlJsonNumericDocument.Write(writer, () => writer.Write("frozen_source.raw_doc"), MySqlJsonNumericDocument.Result.Document);
            writer.Write(" AS doc FROM frozen_source LIMIT 1),");
        }
        writer.Write("frozen_words AS (SELECT j.present,JSON_TYPE(j.v) kind,JSON_UNQUOTE(j.v) word FROM ");
        void Input()
        {
            if (mysql) writer.Write("(SELECT doc FROM frozen_input)");
            // MariaDB resolves JSON_TABLE input CTEs inside its own query block.
            else MySqlJsonNumericDocument.Write(writer, Document, MySqlJsonNumericDocument.Result.Document);
        }
        if (pathParameter is not null) MySqlBoundJsonPath.Write(document, pathParameter, false, writer, mysql, Input);
        else chain!.Write(document, false, writer, mysql, Input);
        writer.Write(" AS j LIMIT 1),frozen_item AS (SELECT present,kind,");
        // The lexical-preserving MySQL walk adds a terminal tilde to JSON strings containing escapes.
        writer.Write(mysql ? "IF(RIGHT(word,1)='~',LEFT(word,CHAR_LENGTH(word)-1),word)" : "word");
        writer.Write(" AS item FROM frozen_words LIMIT 1) SELECT CAST(CASE WHEN ");
        if (mysql) writer.Write("(SELECT raw_doc FROM frozen_source)");
        else writer.Write(context.CollectParameter(document.Slot, -1, document.Type, ParameterValueConstraint.None));
        writer.Write(" IS NULL THEN NULL WHEN present=0 THEN ");
        MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnEmpty, true, "frozen_item.present", store, writer);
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
        if (type.Facets.Precision is < 6 and int precision)
        {
            var rounded = MySqlJsonTemporal.RoundConstructed("item", store, precision, utcInstant: false);
            value = rounded.Value;
            valid = "CASE WHEN " + valid + " THEN NOT (" + rounded.Invalid + ") ELSE FALSE END";
        }
        else if (type.Id.Value == "timestamp")
            valid += " AND REPLACE(item,'T',' ')<='" + MySqlJsonTemporal.LastTimestampText + "'";
        writer.Write(valid + " THEN " + value + " ELSE ");
        MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnError, false, "frozen_item.present", store, writer);
        writer.Write(" END AS " + store + ") FROM frozen_item)");
        return true;
    }
}
