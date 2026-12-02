namespace Korda.Orm;

// PostgreSQL 18 disallows outer columns and subqueries inside SQL/JSON DEFAULT.
// Keep the path result tagged until its selected default runs in the owning SELECT.
internal static class PostgresJsonPathDefaults
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        bool query = node.Operation is FunctionId.JsonQuery or FunctionId.JsonbQuery;
        string? result = query
            ? node.ResultType == Sql.NullableJsonType.Descriptor ? "json" : node.ResultType == Sql.NullableJsonbType.Descriptor ? "jsonb" : null
            : node.Operation is FunctionId.JsonValue or FunctionId.JsonbValue && node.ResultType == SqlTypes.NullableText.Descriptor &&
                node.Wrapper == JsonWrapper.Default ? "text" : null;
        if (result is null || !LazyOutcome(node.OnEmpty) || !LazyOutcome(node.OnError) ||
            !(RequiresOuterScope(node.OnEmpty.DefaultValue) || RequiresOuterScope(node.OnError.DefaultValue)))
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
        writer.Write("((coalesce(nullif(coalesce((SELECT CASE WHEN j IS NULL THEN ARRAY[NULL::text] " +
            "WHEN jsonb_typeof(j)<>'array' THEN ARRAY[]::text[] WHEN jsonb_array_length(j)=0 THEN NULL::text[] ");
        if (!wraps) writer.Write("WHEN jsonb_array_length(j)<>1 THEN ARRAY[]::text[] ");
        if (!query) writer.Write("WHEN jsonb_typeof(j->0) IN ('object','array') THEN ARRAY[]::text[] ");
        writer.Write(query ? "ELSE ARRAY[JSON_QUERY(d,p RETURNING " + result + wrapper + ")::text] " :
            "ELSE ARRAY[JSON_VALUE(d,p RETURNING text)] ");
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
            else writer.Write("NULL");
        }
    }

    private static bool LazyOutcome(DocumentOutcome outcome) =>
        outcome.Policy is DocumentOnOutcome.Default or DocumentOnOutcome.Null or DocumentOnOutcome.Value;

    private static bool RequiresOuterScope(SqlNode? node) =>
        node is ColumnNode or ScalarSubqueryNode || node is not null && QueryExpressions.Children(node).Any(RequiresOuterScope);
}
