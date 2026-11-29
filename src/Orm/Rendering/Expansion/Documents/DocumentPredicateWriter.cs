namespace Korda.Orm;

internal static class DocumentPredicateWriter
{
    internal static void Write(PredicateNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family == DatabaseFamily.PostgreSql)
        {
            writer.Write("("); writer.Visit(node.Arguments[0], 0);
            writer.Write(node.Operation switch { PredicateOperation.IsJson => " IS JSON)", PredicateOperation.IsDocument => " IS DOCUMENT)",
                _ => throw new KordaOrmException("KORM-MODEL-001", "Document", "Unknown document predicate.") });
            return;
        }
        if (node.Operation != PredicateOperation.IsJson)
            throw new KordaOrmException("KORM-DIALECT-001", "xml.is-document", "This profile cannot test XML document identity.") { Profile = writer.Profile };
        if (writer.Profile.Family == DatabaseFamily.Sqlite)
        {
            // Older SQLite json_valid(NULL) returns zero. CASE preserves SQL UNKNOWN and evaluates the input once.
            writer.Write("(SELECT CASE WHEN input IS NULL THEN NULL ELSE json_valid(input) END FROM (SELECT ");
            writer.Visit(node.Arguments[0], 0); writer.Write(" AS input))");
        }
        else { writer.Write("JSON_VALID("); writer.Visit(node.Arguments[0], 0); writer.Write(")"); }
    }
}
