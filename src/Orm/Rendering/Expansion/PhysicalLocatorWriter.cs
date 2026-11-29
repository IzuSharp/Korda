namespace Korda.Orm;

internal static class PhysicalLocatorWriter
{
    internal static void Write(PhysicalLocatorNode node, ISqlWriter writer, DialectCapabilitySet capabilities)
    {
        bool postgres = node.Locator is PhysicalLocatorKind.PostgresTid or PhysicalLocatorKind.PostgresOid;
        if (writer.Profile.Family != (postgres ? DatabaseFamily.PostgreSql : DatabaseFamily.Sqlite))
            throw ExpansionSelect.Unsupported(writer.Profile, "table.physical-row-locator");
        if (node.Locator == PhysicalLocatorKind.PostgresTid)
        {
            var conversion = node.Column.ConversionId;
            var key = conversion is null ? "postgresql.tid" : "postgresql.tid:" + conversion;
            var row = capabilities.Require("relation.rowid", key);
            if (!node.Table.PostgresHeap || row.State != SqlCapabilityState.Native ||
                !row.RequiredCodecIds.Contains(conversion ?? "postgresql.tid.exact.v1"))
                throw ExpansionSelect.Unsupported(writer.Profile, "postgresql.tid.exact-codec");
        }
        if (!postgres) PhysicalRowLocators.RequireSqlite(node.Table, node.Column.Name.Segments[0]);
        if (node.Locator == PhysicalLocatorKind.SqliteUnqualified)
        {
            writer.Write(writer.Identifier(node.Column.Name));
            return;
        }
        if (node.Locator == PhysicalLocatorKind.PostgresOid) writer.Write("CAST(");
        writer.Visit(node.Column, 0);
        if (node.Locator == PhysicalLocatorKind.PostgresOid) writer.Write(" AS bigint)");
    }
}
