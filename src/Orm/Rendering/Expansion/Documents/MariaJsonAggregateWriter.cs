namespace Korda.Orm;

// MariaDB 11.8.10 Item_func_json_arrayagg / Item_func_json_objectagg and
// Item_func_json_array / Item_func_json_object. The byte guard shares the server's
// serialization and the effective row set with the actual aggregate.
internal static class MariaJsonAggregateWriter
{
    internal static void ValidateScopes(SqlNode root, SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.MariaDb) return;
        var seen = new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        var stored = new HashSet<RelationId>();
        var ctes = new Dictionary<CteId, QueryNode>();
        var references = new List<CteReferenceNode>();
        var aggregates = new List<AggregateCallNode>();
        Inspect(root);
        foreach (var reference in references)
            if (ctes.TryGetValue(reference.Cte, out var body) && Materialized(body)) stored.Add(reference.Relation);
        foreach (var aggregate in aggregates)
            foreach (var argument in aggregate.Arguments.Concat(aggregate.WithinGroup
                .Where(sort => sort.Nulls != NullOrder.Unspecified).Select(sort => sort.Expression)))
                CheckColumns(argument);

        void Inspect(SqlNode node)
        {
            if (!seen.Add(node)) return;
            switch (node)
            {
                case TableNode table: stored.Add(table.Relation); break;
                case DerivedTableNode derived when Materialized(derived.Query): stored.Add(derived.Relation); break;
                case CteDefinitionNode { Body: QueryNode body } definition: ctes[definition.Id] = body; break;
                case CteReferenceNode reference: references.Add(reference); break;
                case AggregateCallNode aggregate when Document(aggregate): aggregates.Add(aggregate); break;
                case OverNode over when Document(over.Function):
                case WindowCallNode window when Document(window.Function):
                    throw Unsupported(profile, "window");
            }
            foreach (var child in QueryExpressions.Children(node)) Inspect(child);
        }

        void CheckColumns(SqlNode node)
        {
            if (node is ColumnNode column && !stored.Contains(column.Relation))
                throw Unsupported(profile, "unmaterialized-input");
            foreach (var child in QueryExpressions.Children(node)) CheckColumns(child);
        }
    }

    private static bool Document(SqlNode node) =>
        node is AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonObjectAgg };

    // MariaDB excludes these derived relations from derived_merge. A simple SELECT
    // or its CTE reference can inline volatile projections at each use of the column.
    private static bool Materialized(QueryNode query) => query is SetNode ||
        query is SelectNode select && (select.Limit is not null || !select.GroupBy.IsEmpty ||
            select.Distinct.Kind != SelectDistinctKind.All || select.Projection.Any(p => QueryExpressions.ContainsAggregate(p.Expression)));

    internal static void Write(AggregateCallNode node, ISqlWriter writer)
    {
        if (node.Distinct || node.Filter is not null || node.Returning is not null || node.DocumentNulls == DocumentNullPolicy.Absent)
            throw Unsupported(writer.Profile, "options");
        bool obj = node.Operation == AggregateId.JsonObjectAgg;
        if (obj && !node.WithinGroup.IsEmpty) throw Unsupported(writer.Profile, "object-order");
        foreach (var argument in node.Arguments)
            SqlSemanticBuilder.RequireDuplicable(argument, "document.aggregate.repeated-input", writer.Profile);
        foreach (var sort in node.WithinGroup)
            if (sort.Nulls != NullOrder.Unspecified)
                SqlSemanticBuilder.RequireDuplicable(sort.Expression, "document.aggregate.repeated-order", writer.Profile);
        var value = node.Arguments[^1];
        string? kind = SqlSemanticBuilder.RelationalFieldType(value)?.Id.Value;
        if (kind is not ("json" or "boolean" or "int16" or "int32" or "int64" or "text"))
            throw Unsupported(writer.Profile, "scalar-encoding");
        if (obj)
        {
            var key = node.Arguments[0];
            if (SqlSemanticBuilder.RelationalFieldType(key)?.Id.Value != "text") throw Unsupported(writer.Profile, "key-encoding");
            WriteObject(() => Utf8Text(() => writer.Visit(key, 0), writer), Value, writer);
        }
        else WriteArray(Value, Order, writer);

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
                writer.Visit(sort.Expression, 0);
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
        w.Write("CASE WHEN CHARSET("); operand(); w.Write(") = 'binary' AND BINARY ");
        Utf8(); w.Write(" <> BINARY "); operand(); Overflow(w); w.Write(" "); Utf8(); w.Write(" END");
    }

    internal static void WriteArray(Action value, Action order, ISqlWriter w)
    {
        void Cell() { w.Write("JSON_ARRAY("); value(); w.Write(")"); }
        // Each cell includes two brackets. Its payload plus a separator is length-1.
        // The empty group has a NULL SUM and returns SQL NULL through GROUP_CONCAT.
        w.Write("CASE WHEN COUNT(*) <> COUNT("); Cell();
        w.Write(") OR SUM(OCTET_LENGTH("); Cell();
        w.Write(") - 1) - 1 > LEAST(@@session.group_concat_max_len, @@session.max_allowed_packet - 2)");
        Overflow(w);
        // Add brackets after GROUP_CONCAT. Native JSON_ARRAYAGG declares only the
        // payload width, truncating a valid boundary result when materialized.
        w.Write(" CONCAT('[', GROUP_CONCAT(SUBSTRING("); Cell(); w.Write(", 2, CHAR_LENGTH(");
        Cell(); w.Write(") - 2)"); order(); w.Write(" SEPARATOR ','), ']') END");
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
        new("KORM-DIALECT-001", "document.aggregate." + reason, "The MariaDB document aggregate requires a proved input and result width.") { Profile = profile };
}
