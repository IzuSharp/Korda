namespace Korda.Orm;

internal enum PhysicalLocatorKind { SqliteQualified, SqliteUnqualified, PostgresTid, PostgresOid }

internal sealed record PhysicalLocatorNode(PhysicalLocatorKind Locator, TableNode Table, ColumnNode Column)
    : SqlNode(NodeKind.PhysicalLocator);
