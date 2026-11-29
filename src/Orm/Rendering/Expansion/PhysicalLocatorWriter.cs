namespace Korda.Orm;

internal static class PhysicalLocatorWriter
{
    internal static void Write(PhysicalLocatorNode node, ISqlWriter writer)
    {
        bool postgres = node.Locator is PhysicalLocatorKind.PostgresTid or PhysicalLocatorKind.PostgresOid;
        if (writer.Profile.Family != (postgres ? DatabaseFamily.PostgreSql : DatabaseFamily.Sqlite))
            throw ExpansionSelect.Unsupported(writer.Profile, "table.physical-row-locator");
        if (!postgres) PhysicalRowLocators.RequireSqlite(node.Table, node.Column.Name.Segments[0]);
        if (node.Locator == PhysicalLocatorKind.SqliteUnqualified)
        {
            writer.Write(writer.Quote(node.Column.Name));
            return;
        }
        if (node.Locator == PhysicalLocatorKind.PostgresOid) writer.Write("CAST(");
        writer.Visit(node.Column, 0);
        if (node.Locator == PhysicalLocatorKind.PostgresOid) writer.Write(" AS bigint)");
    }
}
