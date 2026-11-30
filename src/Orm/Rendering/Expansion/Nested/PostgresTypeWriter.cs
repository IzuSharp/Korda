namespace Korda.Orm;

internal static class PostgresTypeWriter
{
    internal static void Write(RangeContainsNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", "RangeContains", "Range membership requires a PostgreSQL range operator.") { Profile = writer.Profile };
        writer.Write("(");
        writer.Visit(node.Range, 0);
        writer.Write(" @> ");
        writer.Visit(node.Value, 0);
        writer.Write(")");
    }
}
