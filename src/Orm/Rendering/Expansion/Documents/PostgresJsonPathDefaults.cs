namespace Korda.Orm;

// PostgreSQL 18 disallows outer columns and subqueries inside SQL/JSON DEFAULT.
// Keep the path result tagged until its selected default runs in the owning SELECT.
internal static class PostgresJsonPathDefaults
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        bool query = node.Operation is FunctionId.JsonQuery or FunctionId.JsonbQuery;
        string? result = node.Operation switch
        {
            FunctionId.JsonQuery or FunctionId.JsonbQuery when node.ResultType == Sql.NullableJsonType.Descriptor => "json",
            FunctionId.JsonQuery or FunctionId.JsonbQuery when node.ResultType == Sql.NullableJsonbType.Descriptor => "jsonb",
            FunctionId.JsonValue or FunctionId.JsonbValue when node.ResultType == SqlTypes.NullableText.Descriptor &&
                node.Wrapper == JsonWrapper.Default => "text",
            _ => null
        };
        if (result is null || !(RequiresOuterScope(node.OnEmpty.DefaultValue) || RequiresOuterScope(node.OnError.DefaultValue)))
            return false;
        if (node.Arguments is not [var document, var path] ||
            !SqlSemanticBuilder.Effects(document).CanDuplicate || !SqlSemanticBuilder.Effects(path).CanDuplicate)
            return false;

        // A singleton text array can carry every result including SQL NULL. A missing
        // path yields SQL NULL, while a failed match or nonscalar yields an empty array.
        // Neither default is in the FROM scope of the extracted document. Use the
        // original SQL/JSON item on success so DateStyle and the session time zone
        // still affect a datetime item converted to text. Visit each operand once.
        bool wraps = query && node.Wrapper is JsonWrapper.Unconditional or JsonWrapper.Conditional;
        string wrapper = node.Wrapper switch
        {
            JsonWrapper.Unconditional => " WITH UNCONDITIONAL WRAPPER",
            JsonWrapper.Conditional => " WITH CONDITIONAL WRAPPER",
            JsonWrapper.Without => " WITHOUT WRAPPER",
            _ => ""
        };
        string native = query ? "JSON_QUERY(d,p RETURNING " + result + wrapper : "JSON_VALUE(d,p RETURNING text";
        string success = "ARRAY[" + native + ")::text]";
        // Re-enter the original native operation for ERROR so PostgreSQL supplies
        // the same SQLSTATE and detail that the uncaptured clause would report.
        string nativeError = "ARRAY[" + native + " ERROR ON EMPTY ERROR ON ERROR)::text]";
        string failure = node.OnError.Policy == DocumentOnOutcome.Error ? nativeError : "ARRAY[]::text[]";
        string missing = node.OnEmpty.Policy == DocumentOnOutcome.Error ? nativeError : "NULL::text[]";
        writer.Write("((coalesce(nullif(coalesce((SELECT CASE WHEN j IS NULL THEN ARRAY[NULL::text] " +
            "WHEN jsonb_typeof(j)<>'array' THEN " + failure + " WHEN jsonb_array_length(j)=0 THEN " + missing + " ");
        if (!wraps) writer.Write("WHEN jsonb_array_length(j)<>1 THEN " + failure + " ");
        if (!query) writer.Write("WHEN jsonb_typeof(j->0) IN ('object','array') THEN " + failure + " ");
        writer.Write("ELSE " + success + " ");
        writer.Write("END FROM (SELECT d,p,JSON_QUERY(d,p RETURNING jsonb WITH UNCONDITIONAL WRAPPER EMPTY ARRAY ON EMPTY " +
            "EMPTY OBJECT ON ERROR) AS j FROM (SELECT ");
        writer.Visit(document, 0);
        writer.Write(" AS d, CAST(");
        writer.Visit(path, 0);
        writer.Write(" AS jsonpath) AS p OFFSET 0) inputs OFFSET 0) collected), ARRAY[");
        WriteDefault(node.OnEmpty);
        writer.Write("]::text[]), ARRAY[]::text[]), ARRAY[");
        WriteDefault(node.OnError);
        writer.Write("]::text[]))[1])::" + result);
        return true;

        void WriteDefault(DocumentOutcome outcome)
        {
            if (outcome.DefaultValue is { } fallback)
            {
                writer.Write("CAST(");
                writer.Visit(fallback, 0);
                writer.Write(" AS text)");
            }
            else writer.Write(outcome.Policy switch
            {
                DocumentOnOutcome.EmptyArray when query => "'[]'",
                DocumentOnOutcome.EmptyObject when query => "'{}'",
                _ => "NULL"
            });
        }
    }

    private static bool RequiresOuterScope(SqlNode? node) =>
        node is ColumnNode or ScalarSubqueryNode || node is not null && QueryExpressions.Children(node).Any(RequiresOuterScope);
}
