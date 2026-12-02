namespace Korda.Orm;

// PostgreSQL 18 disallows outer columns and subqueries inside SQL/JSON DEFAULT.
// Keep the path result tagged until its selected default runs in the owning SELECT.
internal static class PostgresJsonValueDefaults
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Operation is not (FunctionId.JsonValue or FunctionId.JsonbValue) ||
            node.ResultType != SqlTypes.NullableText.Descriptor || node.Wrapper != JsonWrapper.Default ||
            !LazyOutcome(node.OnEmpty) || !LazyOutcome(node.OnError) ||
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
        writer.Write("(coalesce(nullif(coalesce((SELECT CASE WHEN j IS NULL THEN ARRAY[NULL::text] " +
            "WHEN jsonb_typeof(j)<>'array' THEN ARRAY[]::text[] WHEN jsonb_array_length(j)=0 THEN NULL::text[] " +
            "WHEN jsonb_array_length(j)=1 AND jsonb_typeof(j->0) NOT IN ('object','array') " +
            "THEN ARRAY[JSON_VALUE(d,p RETURNING text)] ELSE ARRAY[]::text[] END " +
            "FROM (SELECT d,p,JSON_QUERY(d,p RETURNING jsonb WITH UNCONDITIONAL WRAPPER EMPTY ARRAY ON EMPTY " +
            "EMPTY OBJECT ON ERROR) AS j FROM (SELECT ");
        writer.Visit(document, 0);
        writer.Write(" AS d, CAST(");
        writer.Visit(path, 0);
        writer.Write(" AS jsonpath) AS p OFFSET 0) inputs OFFSET 0) collected), ARRAY[");
        WriteDefault(node.OnEmpty);
        writer.Write("]::text[]), ARRAY[]::text[]), ARRAY[");
        WriteDefault(node.OnError);
        writer.Write("]::text[]))[1]");
        return true;

        void WriteDefault(DocumentOutcome outcome)
        {
            if (outcome.DefaultValue is { } fallback) writer.Visit(fallback, 0);
            else writer.Write("NULL");
        }
    }

    private static bool LazyOutcome(DocumentOutcome outcome) =>
        outcome.Policy is DocumentOnOutcome.Default or DocumentOnOutcome.Null or DocumentOnOutcome.Value;

    private static bool RequiresOuterScope(SqlNode? node) =>
        node is ColumnNode or ScalarSubqueryNode || node is not null && QueryExpressions.Children(node).Any(RequiresOuterScope);
}
