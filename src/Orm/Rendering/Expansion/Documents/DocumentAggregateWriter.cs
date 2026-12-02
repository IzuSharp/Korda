namespace Korda.Orm;

// jOOQ 3.21.10 JSONArrayAgg, JSONObjectAgg and XMLAgg (3c58109e7ab69772de75e640852935ee7e284177).
internal static class DocumentAggregateWriter
{
    internal static void Write(AggregateCallNode node, ISqlWriter writer, OverNode? window = null)
    {
        bool pg = writer.Profile.Family == DatabaseFamily.PostgreSql;
        bool sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        bool xml = node.Operation == AggregateId.Xmlagg;
        bool obj = node.Operation is AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg;
        bool binary = node.Operation is AggregateId.JsonbObjectAgg or AggregateId.JsonbArrayAgg;
        if (!xml && !obj && node.Operation is not (AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg))
            throw Unsupported("document.aggregate.operation");
        if (!pg && (xml || binary)) throw Unsupported("document.aggregate.type");
        if (writer.Profile.Family == DatabaseFamily.MariaDb ||
            writer.Profile.Family == DatabaseFamily.MySql && MariaJsonAggregateWriter.RequiresCheckedMySqlArray(node))
        {
            MariaJsonAggregateWriter.Write(node, writer);
            return;
        }
        if (!pg && !sqlite && (node.Filter is not null || node.Distinct || !node.WithinGroup.IsEmpty))
            throw Unsupported("document.aggregate.order-filter-distinct");
        if (obj && (node.Distinct || !node.WithinGroup.IsEmpty)) throw Unsupported("document.object-aggregate.order-distinct");
        bool standard = !xml && pg && (node.Returning is not null || node.DocumentNulls == DocumentNullPolicy.Absent);
        if (!pg && (node.Returning is not null || node.DocumentNulls == DocumentNullPolicy.Absent))
            throw Unsupported("document.aggregate.options");
        if (standard && node.Distinct) throw Unsupported("document.aggregate.distinct-options");
        if (pg && node.Distinct && SqlSemanticBuilder.RelationalFieldType(node.Arguments[0])?.Id.Value == "json")
            throw Unsupported("document.aggregate.json-equality");
        if (pg && node.Distinct && node.WithinGroup.Any(key => !node.Arguments.Contains(key.Expression)))
            throw Unsupported("document.aggregate.distinct-order");
        if (window is not null && (node.Distinct || !node.WithinGroup.IsEmpty))
            throw Unsupported("document.aggregate.sqlite-window-options");
        if (sqlite)
        {
            // SQLite returns [] or {} for an empty group. SQL/JSON aggregates return SQL NULL.
            writer.Write("NULLIF(");
        }
        string name = xml ? "xmlagg" : standard || !pg && !sqlite ? obj ? "JSON_OBJECTAGG" : "JSON_ARRAYAGG" :
            sqlite ? obj ? "json_group_object" : "json_group_array" :
            obj ? binary ? "jsonb_object_agg" : "json_object_agg" : binary ? "jsonb_agg" : "json_agg";
        writer.Write(name + "(");
        if (node.Distinct) writer.Write("DISTINCT ");
        for (int i = 0; i < node.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(standard && obj ? " VALUE " : ", ");
            var value = node.Arguments[i];
            bool json = SqlSemanticBuilder.RelationalFieldType(value)?.Id.Value is "json" or "pg.jsonb";
            if (!pg && json) writer.Write(sqlite ? "json(" : "CAST(");
            writer.Visit(value, 0);
            if (!pg && json) writer.Write(sqlite ? ")" : " AS JSON)");
        }
        for (int i = 0; i < node.WithinGroup.Length; i++)
        {
            var sort = node.WithinGroup[i];
            writer.Write(i == 0 ? " ORDER BY " : ", ");
            writer.Visit(sort.Expression, 0);
            writer.Write(sort.Direction.SqlSuffix());
            if (sort.Nulls != NullOrder.Unspecified) writer.Write(sort.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
        }
        if (standard)
        {
            writer.Write(node.DocumentNulls == DocumentNullPolicy.Absent ? " ABSENT ON NULL" : " NULL ON NULL");
            writer.Write(" RETURNING " + JsonConstructorResult.PostgresType(node.Returning ?? node.ResultType, writer.Profile));
        }
        writer.Write(")");
        if (node.Filter is not null)
        {
            writer.Write(" FILTER (WHERE ");
            writer.Visit(node.Filter, 0); writer.Write(")");
        }
        // The frame belongs to the aggregate. NULLIF then translates its empty SQL/JSON result.
        if (window is not null) AggregateSqlWriter.Over(window.WindowName, window.InlineWindow, writer);
        if (sqlite) writer.Write(obj ? ", '{}')" : ", '[]')");
        KordaOrmException Unsupported(string role) => new("KORM-DIALECT-001", role, "This profile has no verified form for the document aggregate and its options.") { Profile = writer.Profile };
    }
}
