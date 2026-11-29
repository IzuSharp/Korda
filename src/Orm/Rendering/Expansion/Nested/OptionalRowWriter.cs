namespace Korda.Orm;

internal static class OptionalRowWriter
{
    internal static void Write(NestedOptionalRowNode node, ISqlWriter writer)
    {
        bool pg = writer.Profile.Family == DatabaseFamily.PostgreSql, sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        var castType = pg ? "BIGINT" : sqlite ? "INTEGER" : "SIGNED";
        writer.Write(pg ? "jsonb_build_array(" : "JSON_ARRAY(");
        writer.Write("CAST(CASE WHEN "); Absent(); writer.Write(" THEN 0 ELSE 1 END AS " + castType + "), ");
        if (!pg) writer.Write(sqlite ? "json(" : mysql ? "CAST(" : "JSON_EXTRACT(");
        writer.Write("CASE WHEN "); Absent(); writer.Write(" THEN NULL ELSE ");
        MultisetAggregateWriter.WriteRow(new(node.Items,node.Shape),writer);
        writer.Write(" END");
        if (!pg) writer.Write(sqlite ? ")" : mysql ? " AS JSON)" : ", '$')");
        writer.Write(")");

        void Absent()
        {
            if (node.Shape.Presence == NestedPresencePolicy.Key && node.PresenceKey != null)
            {
                writer.Write("("); writer.Visit(node.PresenceKey, 0); writer.Write(") IS NULL");
                return;
            }
            if (node.Shape.Presence != NestedPresencePolicy.AllNull || node.PresenceKey != null)
                throw new KordaOrmException("KORM-NESTED-001","Nested.Optional","The declared presence policy and its key differ.");
            bool first = true;
            foreach (var cell in SqlSemanticBuilder.FlattenRequiredCells(node.Items))
            {
                if (!first) writer.Write(" AND "); first = false;
                writer.Write("("); writer.Visit(cell,0); writer.Write(") IS NULL");
            }
        }
    }
}
