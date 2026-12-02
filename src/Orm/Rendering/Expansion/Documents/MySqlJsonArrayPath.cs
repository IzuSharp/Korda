namespace Korda.Orm;

// A terminal lax [*] on a fixed path either exposes its array elements or yields
// the one non-array item. JSON_TABLE materializes the parent and its presence once.
internal static class MySqlJsonArrayPath
{
    private const string Array = "JSON_TYPE(j.v)='ARRAY'";
    private const string Many = "(" + Array + " AND JSON_LENGTH(j.v)>1)";
    private const string Item = "(CASE WHEN " + Array +
        " THEN JSON_EXTRACT(j.v,'$[0]') ELSE COALESCE(j.v,'null') END)";

    internal static void Write(JsonConstructionNode node, SqlNode document, string path, ISqlWriter writer, int enclosingBytes)
    {
        bool query = node.Operation == FunctionId.JsonQuery;
        bool text = (node.Returning ?? node.ResultType) == SqlTypes.NullableText.Descriptor;
        if (!text && (node.Returning ?? node.ResultType) != Sql.NullableJsonType.Descriptor)
            throw Reject("path-cardinality", "A typed JSON_VALUE conversion is only verified on a single-target path.");
        if (!Allowed(node.OnEmpty) || !Allowed(node.OnError))
            throw Reject("default-scope", "The array sequence fallback requires a literal or a captured value.");

        bool wrapped = query && node.Wrapper is JsonWrapper.Conditional or JsonWrapper.Unconditional;
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        if (!text) writer.Write("JSON_EXTRACT(");
        writer.Write("(SELECT ");
        if (text) writer.Write("CAST(");
        writer.Write("CASE WHEN j.present=0 OR (" + Array + " AND JSON_LENGTH(j.v)=0) THEN ");
        Fallback(node.OnEmpty);
        if (!wrapped)
        {
            writer.Write(" WHEN " + Many);
            if (!query) writer.Write(" OR JSON_TYPE(" + Item + ") IN ('OBJECT','ARRAY')");
            writer.Write(" THEN ");
            Fallback(node.OnError);
        }
        if (wrapped)
        {
            writer.Write(" WHEN " + Many + " THEN ");
            Checked("j.v", false, true);
        }
        writer.Write(" ELSE ");
        if (query)
            Checked(Item, node.Wrapper == JsonWrapper.Unconditional, true);
        else
        {
            writer.Write("CASE WHEN JSON_TYPE(" + Item + ")='NULL' THEN NULL ELSE ");
            Checked(text ? "JSON_UNQUOTE(" + Item + ")" : Item, false, !text);
            writer.Write(" END");
        }
        writer.Write(" END");
        if (text) writer.Write(" AS CHAR CHARACTER SET utf8mb4)");
        writer.Write(" FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        writer.Visit(document, 0);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH '" + path + "', v JSON PATH '" + path +
            "' NULL ON EMPTY ERROR ON ERROR)) AS j)");
        if (!text) writer.Write(", '$')");

        void Checked(string value, bool wrap, bool json)
        {
            int reserve = checked(enclosingBytes + (wrap ? 2 : 0));
            string expanded = "JSON_EXTRACT(" + value + ",'$')";
            string measured = json && (mysql || reserve > 0) ? expanded : value;
            string width = "OCTET_LENGTH(" + measured + ")";
            // Both drivers can return an empty or NULL serialization when expansion
            // exceeds max_allowed_packet. A valid JSON lexeme occupies at least one byte.
            writer.Write("CASE WHEN " + width + " IS NULL OR " + width + " NOT BETWEEN " +
                (json ? "1" : "0") + " AND @@max_allowed_packet-" +
                reserve.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
            Error();
            writer.Write(" ELSE " + (wrap ? "JSON_ARRAY(JSON_EXTRACT(" + value + ",'$'))" : value) + " END");
        }

        void Error() => writer.Write("(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS k_error WHERE j.present>=0)");

        void Fallback(DocumentOutcome outcome)
        {
            switch (outcome.Policy)
            {
                case DocumentOnOutcome.Default or DocumentOnOutcome.Null: writer.Write("NULL"); break;
                case DocumentOnOutcome.Error: Error(); break;
                case DocumentOnOutcome.Value:
                    if (text) writer.Visit(outcome.DefaultValue!, 0);
                    else MySqlDocumentPathWriter.WriteFallback(outcome, mysql, writer, enclosingBytes);
                    break;
                case DocumentOnOutcome.EmptyArray when query: writer.Write("JSON_ARRAY()"); break;
                case DocumentOnOutcome.EmptyObject when query: writer.Write("JSON_OBJECT()"); break;
                default: throw Reject("default", "This outcome is not available for this JSON operation.");
            }
        }
    }

    private static bool Allowed(DocumentOutcome outcome) =>
        outcome.Policy != DocumentOnOutcome.Value || outcome.DefaultValue is LiteralNode or ParameterNode;

    private static KordaOrmException Reject(string role, string reason) => new("KORM-DIALECT-001", "document.json-table-path." + role, reason);
}
