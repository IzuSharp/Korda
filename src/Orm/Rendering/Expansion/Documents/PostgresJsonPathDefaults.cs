namespace Korda.Orm;

// PostgreSQL 18 disallows outer columns and subqueries inside SQL/JSON DEFAULT.
// Keep the selected default in its owning SELECT, including when it returns NULL.
internal static class PostgresJsonPathDefaults
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        bool query = node.Operation is FunctionId.JsonQuery or FunctionId.JsonbQuery;
        bool scalar = node.Operation is FunctionId.JsonValue or FunctionId.JsonbValue;
        if ((!query && !scalar) || !(RequiresOuterScope(node.OnEmpty.DefaultValue) || RequiresOuterScope(node.OnError.DefaultValue)))
            return false;
        if (node.Arguments is not [var document, var path] ||
            !SqlSemanticBuilder.Effects(document).CanDuplicate || !SqlSemanticBuilder.Effects(path).CanDuplicate)
            return false;

        string? marker;
        if (query)
        {
            if (node.ResultType != Sql.NullableJsonType.Descriptor && node.ResultType != Sql.NullableJsonbType.Descriptor) return false;
            marker = "'{}'";
        }
        else
        {
            marker = ScalarMarker(node.ResultType);
            if (marker is null || node.Wrapper != JsonWrapper.Default) return false;
        }
        string result = query ? JsonFunctionWriter.ReturningType(node.ResultType) : JsonFunctionWriter.ValueReturningType(node.ResultType);
        string wrapper = node.Wrapper switch
        {
            JsonWrapper.Unconditional => " WITH UNCONDITIONAL WRAPPER",
            JsonWrapper.Conditional => " WITH CONDITIONAL WRAPPER",
            JsonWrapper.Without => " WITHOUT WRAPPER",
            _ => ""
        };
        string native = (query ? "JSON_QUERY" : "JSON_VALUE") + "(d,p RETURNING " + result + wrapper;
        // PostgreSQL json has no equality operator. Its text representation preserves
        // the original serialization. Keep other values typed to preserve full precision.
        string carrier = query ? "text" : result;
        string array = carrier + "[]";
        string error = "ARRAY[(" + native + " ERROR ON EMPTY ERROR ON ERROR))::" + carrier + "]";
        string onError = node.OnError.Policy == DocumentOnOutcome.Error ? error : "ARRAY[]::" + array;
        string onEmpty = node.OnEmpty.Policy == DocumentOnOutcome.Error ? error : "NULL::" + array;
        string probe = "DEFAULT CAST(" + marker + " AS " + result + ")";
        // Only probe when the native result is SQL NULL. A non-null probe default
        // then identifies its outcome without colliding with a legitimate result,
        // even if a successful conversion returns the marker itself or SQL NULL.
        writer.Write("((coalesce(nullif(coalesce((SELECT CASE WHEN v IS NOT NULL THEN ARRAY[v::" + carrier + "] WHEN " +
            native + " " + probe + " ON EMPTY NULL ON ERROR) IS NOT NULL THEN " + onEmpty + " WHEN " +
            native + " NULL ON EMPTY " + probe + " ON ERROR) IS NOT NULL THEN " + onError + " ELSE ARRAY[v::" + carrier +
            "] END FROM (SELECT d,p," + native + " NULL ON EMPTY NULL ON ERROR) AS v FROM (SELECT ");
        writer.Visit(document, 0);
        writer.Write(" AS d, CAST(");
        writer.Visit(path, 0);
        writer.Write(" AS jsonpath) AS p OFFSET 0) inputs OFFSET 0) collected), ARRAY[");
        WriteDefault(node.OnEmpty);
        writer.Write("]::" + array + "), ARRAY[]::" + array + "), ARRAY[");
        WriteDefault(node.OnError);
        writer.Write("]::" + array + "))[1])::" + result);
        return true;

        void WriteDefault(DocumentOutcome outcome)
        {
            if (outcome.DefaultValue is { } fallback)
            {
                writer.Write("CAST(");
                writer.Visit(fallback, 0);
                writer.Write(" AS " + carrier + ")");
            }
            else writer.Write(outcome.Policy switch
            {
                DocumentOnOutcome.EmptyArray when query => "'[]'",
                DocumentOnOutcome.EmptyObject when query => "'{}'",
                _ => "NULL"
            });
        }
    }

    private static string? ScalarMarker(SqlTypeDescriptor type)
    {
        if (type == SqlTypes.NullableText.Descriptor) return "''";
        if (type == SqlTypes.NullableBoolean.Descriptor) return "false";
        if (type == SqlTypes.NullableInt16.Descriptor || type == SqlTypes.NullableInt32.Descriptor ||
            type == SqlTypes.NullableInt64.Descriptor || type == SqlTypes.NullableFloat32.Descriptor ||
            type == SqlTypes.NullableFloat64.Descriptor) return "0";
        if (type == SqlTypes.NullableUuid.Descriptor) return "'00000000-0000-0000-0000-000000000000'";
        if (type == SqlTypes.NullableDate.Descriptor) return "'2000-01-01'";
        if (type.Facets.Precision is not (>= 0 and <= 6)) return null;
        var standard = type with { Facets = type.Facets with { Precision = 6 } };
        if (standard == SqlTypes.NullableTime.Descriptor) return "'12:00:00'";
        if (standard == SqlTypes.NullableOffsetTime.Descriptor) return "'12:00:00+00'";
        if (standard == SqlTypes.NullableTimestamp.Descriptor) return "'2000-01-01 12:00:00'";
        if (standard == SqlTypes.NullableTimestampTz.Descriptor) return "'2000-01-01 12:00:00+00'";
        return null;
    }

    private static bool RequiresOuterScope(SqlNode? node) =>
        node is ColumnNode or ScalarSubqueryNode || node is not null && QueryExpressions.Children(node).Any(RequiresOuterScope);
}
