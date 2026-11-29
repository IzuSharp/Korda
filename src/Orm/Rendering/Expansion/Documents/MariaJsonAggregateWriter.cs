namespace Korda.Orm;

// jOOQ JSONArrayAgg.groupConcatEmulation, MySQL 8.4, and MariaDB 11.8.10
// Item_func_json_arrayagg / Item_func_json_objectagg and
// Item_func_json_array / Item_func_json_object. The byte guard shares the server's
// serialization and the effective row set with the actual aggregate.
internal static class MariaJsonAggregateWriter
{
    internal static void ValidateScopes(SqlNode root, SqlProfile profile) => StoredAggregateInputs.Validate(root, profile);

    // MariaDB excludes these derived relations from derived_merge. A simple SELECT
    // or its CTE reference can inline volatile projections at each use of the column.
    internal static bool Materialized(QueryNode query) => query is SetNode ||
        query is SelectNode select && (select.Limit is not null || !select.GroupBy.IsEmpty ||
            select.Distinct.Kind != SelectDistinctKind.All || select.Projection.Any(p => QueryExpressions.ContainsAggregate(p.Expression)));

    internal static bool RequiresCheckedMySqlArray(SqlNode node) =>
        node is AggregateCallNode { Operation: AggregateId.JsonArrayAgg } aggregate &&
        (aggregate.Distinct || !aggregate.WithinGroup.IsEmpty);

    internal static string Validate(AggregateCallNode node, SqlProfile profile)
    {
        if (node.Operation == AggregateId.JsonArrayAgg && (node.Distinct || !node.WithinGroup.IsEmpty))
        {
            if (node.Filter is not null) throw Unsupported(profile, "filtered-array");
            if (node.DocumentNulls == DocumentNullPolicy.Absent) throw Unsupported(profile, "omitted-null-array");
            if (node.Returning is not null) throw Unsupported(profile, "array-returning");
        }
        else if (node.Distinct || node.Filter is not null || node.Returning is not null || node.DocumentNulls == DocumentNullPolicy.Absent)
            throw Unsupported(profile, "options");
        bool obj = node.Operation == AggregateId.JsonObjectAgg;
        if (obj && !node.WithinGroup.IsEmpty) throw Unsupported(profile, "object-order");
        foreach (var argument in node.Arguments)
            SqlSemanticBuilder.RequireDuplicable(argument, "document.aggregate.repeated-input", profile);
        foreach (var sort in node.WithinGroup)
            if (sort.Nulls != NullOrder.Unspecified)
                SqlSemanticBuilder.RequireDuplicable(sort.Expression, "document.aggregate.repeated-order", profile);
        var value = node.Arguments[^1];
        var type = SqlSemanticBuilder.RelationalFieldType(value);
        string? kind = type?.Id.Value;
        if (kind is not ("json" or "boolean" or "int16" or "int32" or "int64" or "text"))
            throw Unsupported(profile, "scalar-encoding");
        if (node.Distinct && (kind is not ("int16" or "int32" or "int64") ||
            type!.Facets.Domain is not null || type.Facets.ElementType is not null ||
            SqlSemanticBuilder.EffectiveConversion(value) is not (null or "cast.int16.checked" or "cast.int32.checked")))
            throw Unsupported(profile, "distinct-input");
        if (node.Distinct && node.WithinGroup.Any(s => !QueryExpressions.Equivalent(value,s.Expression)))
            throw Unsupported(profile, "distinct-order");
        return kind;
    }

    internal static void Write(AggregateCallNode node, ISqlWriter writer, int enclosingBytes = 0)
    {
        string kind = Validate(node,writer.Profile);
        bool obj = node.Operation == AggregateId.JsonObjectAgg;
        var value = node.Arguments[^1];
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        if (mysql) writer.Write("CAST(");
        if (obj)
        {
            var key = node.Arguments[0];
            if (SqlSemanticBuilder.RelationalFieldType(key)?.Id.Value != "text") throw Unsupported(writer.Profile, "key-encoding");
            WriteObject(() => Utf8Text(() => writer.Visit(key, 0), writer), Value, writer);
        }
        else if (node.Distinct) WriteDistinctInteger(Value, Order, writer, enclosingBytes);
        else WriteArray(Value, Order, writer, enclosingBytes);
        if (mysql) writer.Write(" AS JSON)");

        void Value() => WriteValue(kind, () => writer.Visit(value, 0), writer);
        void Order()
        {
            for (int i = 0; i < node.WithinGroup.Length; i++)
            {
                var sort = node.WithinGroup[i];
                writer.Write(i == 0 ? " ORDER BY " : ", ");
                if (sort.Nulls != NullOrder.Unspecified)
                {
                    writer.Write("("); writer.Visit(sort.Expression, 0);
                    writer.Write(sort.Nulls == NullOrder.First ? " IS NULL) DESC, " : " IS NULL) ASC, ");
                }
                CheckedGroupConcat.WriteOrderKey(sort.Expression,writer);
                writer.Write(sort.Direction == SortDirection.Descending ? " DESC" : " ASC");
            }
        }
    }

    internal static void WriteValue(string kind, Action operand, ISqlWriter writer)
    {
        if (kind == "text") Utf8Text(operand, writer);
        else if (kind == "json") { writer.Write("JSON_EXTRACT("); Utf8Text(operand, writer); writer.Write(", '$')"); }
        else if (kind == "boolean")
        {
            writer.Write("JSON_EXTRACT(CASE WHEN "); operand(); writer.Write(" IS NULL THEN 'null' WHEN ");
            operand(); writer.Write(" THEN 'true' ELSE 'false' END, '$')");
        }
        else operand();
    }

    // UTF-16 and UTF-32 SQL strings store the structural punctuation in multiple
    // bytes. Serialize both the guard and its result in UTF-8. Binary-backed text
    // must round-trip as strict UTF-8 before the server may transcode it.
    private static void Utf8Text(Action operand, ISqlWriter w)
    {
        void Utf8() { w.Write("CONVERT("); operand(); w.Write(" USING utf8mb4)"); }
        w.Write("CASE WHEN CHARSET("); operand(); w.Write(") = 'binary' AND CAST(");
        Utf8(); w.Write(" AS BINARY) <> CAST("); operand(); w.Write(" AS BINARY)"); Overflow(w); w.Write(" "); Utf8(); w.Write(" END");
    }

    internal static void WriteArray(Action value, Action order, ISqlWriter w, int enclosingBytes = 0)
    {
        void Cell() { w.Write("JSON_ARRAY("); value(); w.Write(")"); }
        // Each cell includes two brackets. Its payload plus a separator is length-1.
        // The empty group has a NULL SUM and returns SQL NULL through GROUP_CONCAT.
        w.Write("CASE WHEN COUNT(*) <> COUNT("); Cell();
        w.Write(")");
        if (w.Profile.Family == DatabaseFamily.MySql)
        {
            // MySQL emits a space after each comma in its native JSON serialization.
            // The full wire array is exactly the sum of the bracketed singleton widths.
            // On an oversized singleton MySQL may return length zero with warning 1301.
            w.Write(" OR COUNT(*)<>COUNT(OCTET_LENGTH("); Cell(); w.Write(")) OR MIN(OCTET_LENGTH("); Cell();
            w.Write("))<3 OR SUM(OCTET_LENGTH("); Cell(); w.Write("))+" + enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + ">@@session.max_allowed_packet");
        }
        w.Write(" OR SUM(OCTET_LENGTH("); Cell();
        w.Write(") - 1) - 1 > LEAST(@@session.group_concat_max_len, @@session.max_allowed_packet - 2)");
        Overflow(w);
        // Add brackets after GROUP_CONCAT. Native JSON_ARRAYAGG declares only the
        // payload width, truncating a valid boundary result when materialized.
        w.Write(" CONCAT('[', GROUP_CONCAT(SUBSTRING("); Cell(); w.Write(", 2, CHAR_LENGTH(");
        Cell(); w.Write(") - 2)"); order(); w.Write(" SEPARATOR ','), ']') END");
    }

    private static void WriteDistinctInteger(Action value, Action order, ISqlWriter w, int enclosingBytes)
    {
        // A signed SQL integer has one decimal spelling and its JSON token occupies
        // 1..20 octets. Sum the actual distinct input widths via the five bits of
        // OCTET_LENGTH(JSON_ARRAY(v))-2. Count DISTINCT on v itself so equally wide
        // but different integers contribute independently. SQL NULL contributes
        // one four-byte JSON null and, when present, its own separator.
        void Cell() { w.Write("JSON_ARRAY("); value(); w.Write(")"); }
        w.Write("CASE WHEN COUNT(*)=0 THEN NULL WHEN (");
        for (int mask = 1; mask <= 16; mask *= 2)
        {
            if (mask != 1) w.Write("+");
            string bit = mask.ToString(System.Globalization.CultureInfo.InvariantCulture);
            w.Write(bit + "*COUNT(DISTINCT CASE WHEN ((OCTET_LENGTH(");
            Cell(); w.Write(")-2) & " + bit + ")<>0 THEN "); value(); w.Write(" END)");
        }
        w.Write("+COUNT(DISTINCT "); value(); w.Write(")+5*(COUNT(*)>COUNT("); value();
        w.Write("))-1)>LEAST(@@session.group_concat_max_len,CAST(@@session.max_allowed_packet AS DECIMAL(20,0))");
        if (w.Profile.Family == DatabaseFamily.MySql)
        {
            // A compact payload needs two brackets and a space for each of n-1
            // commas on the wire: canonical array width = compact + n + 1.
            w.Write("-COUNT(DISTINCT "); value(); w.Write(")-(COUNT(*)>COUNT("); value(); w.Write("))-1-" + enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
        }
        else w.Write("-2)");
        Overflow(w);
        w.Write(" CONCAT('[',GROUP_CONCAT(DISTINCT SUBSTRING("); Cell();
        w.Write(",2,CHAR_LENGTH("); Cell(); w.Write(")-2)"); order(); w.Write(" SEPARATOR ','),']') END");
    }

    private static void WriteObject(Action key, Action value, ISqlWriter w)
    {
        void Member()
        {
            w.Write("CASE WHEN "); key(); w.Write(" IS NOT NULL THEN JSON_OBJECT(");
            key(); w.Write(", "); value(); w.Write(") END");
        }
        // JSON_OBJECT and JSON_OBJECTAGG share key escaping and value serialization.
        // Single-member JSON_OBJECT inserts one extra space after the colon.
        // The braces and the native two-byte inter-member separators cancel.
        w.Write("CASE WHEN COUNT("); key(); w.Write(") <> COUNT("); Member();
        w.Write(") OR SUM(OCTET_LENGTH("); Member();
        w.Write(") - 1) > LEAST(@@session.group_concat_max_len, @@session.max_allowed_packet)");
        Overflow(w);
        w.Write(" JSON_OBJECTAGG("); key(); w.Write(", "); value(); w.Write(") END");
    }

    // The ordinary server cardinality error remains visible to the caller. No
    // JSON object is reserved as a sentinel and no database error is reclassified.
    private static void Overflow(ISqlWriter w) =>
        w.Write(" THEN (SELECT 1 FROM (SELECT 1 UNION ALL SELECT 2) AS korda_json_overflow) ELSE");

    private static KordaOrmException Unsupported(SqlProfile profile, string reason) =>
        new("KORM-DIALECT-001", "document.aggregate." + reason, "The document aggregate requires a proved input and result width.") { Profile = profile };
}
