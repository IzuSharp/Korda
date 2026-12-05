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
            !CanProbeDocument(document) || !SqlSemanticBuilder.Effects(path).CanDuplicate)
            return false;

        bool enumLabel = SqlTypeInspection.PostgresEnumResultName(node.ResultType) is not null;
        string? marker = enumLabel ? null : ProbeDefault(node.ResultType);
        if (!enumLabel && marker is null || scalar && node.Wrapper != JsonWrapper.Default) return false;
        string result = JsonFunctionWriter.PathReturningType(node.ResultType, writer);
        string wrapper = node.Wrapper switch
        {
            JsonWrapper.Unconditional => " WITH UNCONDITIONAL WRAPPER",
            JsonWrapper.Conditional => " WITH CONDITIONAL WRAPPER",
            JsonWrapper.Without => " WITHOUT WRAPPER",
            _ => ""
        };
        string native = (query ? "JSON_QUERY" : "JSON_VALUE") + "(d,p RETURNING " + result + wrapper;
        // PostgreSQL json and xml have no equality operator. Their text representation preserves
        // the original serialization. Keep other values typed to preserve full precision.
        // Storing the array itself inside ARRAY[...] would change its rank, and
        // PostgreSQL cannot aggregate a NULL array. Its native text I/O preserves
        // all bounds, dimensions, quoting and SQL NULL elements across the marker.
        string carrier = result is "json" or "jsonb" or "xml" || PostgresResultArrays.StoreName(node.ResultType) is not null ? "text" : result;
        string array = carrier + "[]";
        string onError = SelectedOutcome(node.OnError, false);
        string onEmpty = SelectedOutcome(node.OnEmpty, true);
        string probe = "DEFAULT CAST(" + marker + " AS " + result + ")";
        // A named enum can be empty or use any spelling for its labels. Classify the
        // selected JSON sequence without inventing a default label. Only VALUE can
        // successfully yield SQL NULL from one matched JSON null.
        const string sequence = "JSON_QUERY(d,p RETURNING jsonb WITH UNCONDITIONAL WRAPPER NULL ON EMPTY DEFAULT '[]' ON ERROR)";
        string emptyInput = enumLabel ? sequence + " IS NULL" : native + " " + probe + " ON EMPTY NULL ON ERROR) IS NOT NULL";
        string invalidInput = enumLabel ? (scalar ? sequence + " <> '[null]'::pg_catalog.jsonb" : "TRUE") :
            native + " NULL ON EMPTY " + probe + " ON ERROR) IS NOT NULL";
        // PostgreSQL 18.0 can retain a JSON-valued subquery's previous SQL NULL flag
        // across rescans. CASE establishes the observed result for the current row.
        string observed = "CASE WHEN d IS NOT NULL THEN " + native + " NULL ON EMPTY NULL ON ERROR) END";
        // Only probe when the native result is SQL NULL. A non-null probe default
        // then identifies its outcome without colliding with a legitimate result,
        // even if a successful conversion returns the marker itself or SQL NULL.
        writer.Write("((coalesce(nullif(coalesce((SELECT CASE WHEN d IS NULL THEN ARRAY[NULL::" + carrier +
            "] WHEN v IS NOT NULL THEN ARRAY[v::" + carrier + "] WHEN " +
            emptyInput + " THEN " + onEmpty + " WHEN " + invalidInput + " THEN " + onError + " ELSE ARRAY[v::" + carrier +
            "] END FROM (SELECT d,p," + observed + " AS v FROM (SELECT ");
        writer.Visit(document, 0);
        writer.Write(" AS d, CAST(");
        writer.Visit(path, 0);
        writer.Write(" AS jsonpath) AS p OFFSET 0) inputs OFFSET 0) collected), ARRAY[");
        WriteDefault(node.OnEmpty);
        writer.Write("]::" + array + "), ARRAY[]::" + array + "), ARRAY[");
        WriteDefault(node.OnError);
        writer.Write("]::" + array + "))[1])::" + result);
        return true;

        // A selected EMPTY ARRAY or EMPTY OBJECT can itself fail conversion
        // for this result type. Let the server return its exact error and SQLSTATE.
        string SelectedOutcome(DocumentOutcome outcome, bool empty)
        {
            string? clause = outcome.Policy switch
            {
                DocumentOnOutcome.Error => "ERROR",
                DocumentOnOutcome.EmptyArray when query => "EMPTY ARRAY",
                DocumentOnOutcome.EmptyObject when query => "EMPTY OBJECT",
                _ => null
            };
            if (clause is null) return empty ? "NULL::" + array : "ARRAY[]::" + array;
            string policies = empty ? clause + " ON EMPTY NULL ON ERROR" : "NULL ON EMPTY " + clause + " ON ERROR";
            return "ARRAY[(" + native + " " + policies + "))::" + carrier + "]";
        }

        void WriteDefault(DocumentOutcome outcome)
        {
            if (outcome.DefaultValue is { } fallback)
            {
                // An explicit varchar(n) cast truncates non-space characters. Use
                // the server's SQL/JSON coercion for a selected correlated default.
                if (JsonConstructorResult.CharacterLimit(node.ResultType) is not null)
                {
                    writer.Write("JSON_VALUE(pg_catalog.json_build_array(");
                    writer.Visit(fallback, 0);
                    writer.Write("), '$[0]' RETURNING " + result + " ERROR ON ERROR)");
                    return;
                }
                writer.Write("CAST(");
                writer.Visit(fallback, 0);
                writer.Write(" AS " + carrier + ")");
            }
            else writer.Write("NULL");
        }
    }

    private static bool CanProbeDocument(SqlNode document)
    {
        if (SqlSemanticBuilder.Effects(document).CanDuplicate) return true;
        // A plain constructor visits these inputs once in the OFFSET 0 input query.
        // A literal object key also rules out a per-row null-key exception.
        return document is JsonConstructionNode { Returning: null } constructor &&
            constructor.Operation is FunctionId.JsonObject or FunctionId.JsonbObject or FunctionId.JsonArray or FunctionId.JsonbArray &&
            constructor.Members.All(member => member.Key is LiteralNode { Value: TypedLiteral.TextValue } &&
                CanProbeDocument(member.Value)) && constructor.Arguments.All(CanProbeDocument);
    }

    private static string? ProbeDefault(SqlTypeDescriptor type)
    {
        if (type == Sql.JsonType.Descriptor || type == Sql.NullableJsonType.Descriptor ||
            type == Sql.JsonbType.Descriptor || type == Sql.NullableJsonbType.Descriptor) return "'{}'";
        if (JsonConstructorResult.Binary(type) || type == SqlTypes.Text.Descriptor || type == SqlTypes.NullableText.Descriptor ||
            JsonConstructorResult.CharacterLimit(type) is not null) return "''";
        if (JsonFunctionWriter.PathNumericType(type) is not null) return "0";
        if (type == SqlTypes.Boolean.Descriptor || type == SqlTypes.NullableBoolean.Descriptor) return "false";
        if (type == SqlTypes.Int16.Descriptor || type == SqlTypes.NullableInt16.Descriptor ||
            type == SqlTypes.Int32.Descriptor || type == SqlTypes.NullableInt32.Descriptor ||
            type == SqlTypes.Int64.Descriptor || type == SqlTypes.NullableInt64.Descriptor ||
            type == SqlTypes.Float32.Descriptor || type == SqlTypes.NullableFloat32.Descriptor ||
            type == SqlTypes.Float64.Descriptor || type == SqlTypes.NullableFloat64.Descriptor) return "0";
        if (PostgresResultArrays.StoreName(type) is not null) return "'{}'";
        if (PostgresExtensionTypes.Name(type) is not null) return "''";
        if (PostgresIntegerRangeResult.Name(type) is not null) return "'empty'";
        if (PostgresNetworkTypes.Name(type) is not null) return "'127.0.0.1/32'";
        if (type == SqlXml.Type.Descriptor || type == SqlTypes.NullableReference(SqlXml.Type).Descriptor) return "'<v/>'";
        if (type == SqlTypes.TupleId.Descriptor || type == SqlTypes.NullableTupleId.Descriptor) return "'(0,1)'";
        if (type == SqlTypes.Uuid.Descriptor || type == SqlTypes.NullableUuid.Descriptor) return "'00000000-0000-0000-0000-000000000000'";
        if (type == SqlTypes.Date.Descriptor || type == SqlTypes.NullableDate.Descriptor) return "'2000-01-01'";
        var standard = type with { Facets = type.Facets with { Precision = 6 } };
        if ((standard == SqlTypes.DayToSecond.Descriptor || standard == SqlTypes.NullableDayToSecond.Descriptor) &&
            type.Facets.Precision is null or >= 0 and <= 6) return "'0 seconds'";
        if (type.Facets.Precision is not (>= 0 and <= 6)) return null;
        if (standard == SqlTypes.Time.Descriptor || standard == SqlTypes.NullableTime.Descriptor) return "'12:00:00'";
        if (standard == SqlTypes.OffsetTime.Descriptor || standard == SqlTypes.NullableOffsetTime.Descriptor) return "'12:00:00+00'";
        if (standard == SqlTypes.Timestamp.Descriptor || standard == SqlTypes.NullableTimestamp.Descriptor) return "'2000-01-01 12:00:00'";
        if (standard == SqlTypes.TimestampTz.Descriptor || standard == SqlTypes.NullableTimestampTz.Descriptor) return "'2000-01-01 12:00:00+00'";
        return null;
    }

    private static bool RequiresOuterScope(SqlNode? node) =>
        node is ColumnNode or ScalarSubqueryNode || node is not null && QueryExpressions.Children(node).Any(RequiresOuterScope);
}
