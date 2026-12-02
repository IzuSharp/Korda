namespace Korda.Orm;

internal static class DocumentLiteralWriter
{
    internal static bool TryWrite(LiteralNode literal, ISqlWriter writer)
    {
        var id = literal.Type.Id.Value;
        if (id is not ("json" or "pg.jsonb" or "xml")) return false;
        if (id != "json" && writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", "document.literal." + id,
                "The selected profile lacks the declared native document type.") { Profile = writer.Profile };
        if (literal.Value is not (TypedLiteral.TextValue or TypedLiteral.NullValue))
            throw new KordaOrmException("KORM-TYPE-005", "document.literal.carrier", "A document literal requires typed text or SQL NULL.");

        var (prefix, suffix) = writer.Profile.Family switch
        {
            DatabaseFamily.PostgreSql => ("CAST(", " AS " + (id == "pg.jsonb" ? "jsonb" : id) + ")"),
            DatabaseFamily.MySql => ("CAST(", " AS JSON)"),
            DatabaseFamily.MariaDb => ("JSON_EXTRACT(", ", '$')"),
            DatabaseFamily.Sqlite => ("json(", ")"),
            _ => throw new KordaOrmException("KORM-DIALECT-001", "document.literal.profile", "Unknown document transport.") { Profile = writer.Profile }
        };
        writer.Write(prefix);
        if (literal.Value is TypedLiteral.NullValue)
        {
            // MariaDB derives JSON_EXTRACT's output collation from the input. Keep a
            // SQL NULL distinguishable from a binary VAR_STRING with zero length.
            writer.Write(writer.Profile.Family == DatabaseFamily.MariaDb ? "CAST(NULL AS CHAR CHARACTER SET utf8mb4)" : "NULL");
        }
        else writer.Visit(new LiteralNode(literal.Value, SqlTypes.Text.Descriptor), 0);
        writer.Write(suffix);
        return true;
    }
}
