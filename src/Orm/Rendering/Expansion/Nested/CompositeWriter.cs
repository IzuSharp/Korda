namespace Korda.Orm;

internal static class CompositeWriter
{
    internal static void Write(UdtConstructorNode node, ISqlWriter writer)
    {
        PostgreSql(writer, "composite.constructor");
        writer.Write("CAST(ROW(");
        for (int i = 0; i < node.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            writer.Visit(node.Arguments[i], 0);
        }
        writer.Write(") AS " + writer.Quote(node.Identity) + ")");
    }

    internal static void Write(UdtMemberNode node, ISqlWriter writer)
    {
        PostgreSql(writer, "composite.member");
        writer.Write("("); writer.Visit(node.Source, 0); writer.Write(")");
        foreach (var member in node.Path) writer.Write("." + writer.Quote(member.Name));
    }

    internal static void Write(SequenceValueNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family == DatabaseFamily.MariaDb)
        {
            if (node.ResultType.Id.Value != "int64" || node.Action == SequenceAction.Current && node.ResultType.Nullability != SqlNullability.Nullable)
                throw new KordaOrmException("KORM-DIALECT-001", "Sequence", "MariaDB sequence results are BIGINT and PREVIOUS VALUE can be SQL NULL.") { Profile = writer.Profile };
            writer.Write(node.Action == SequenceAction.Next ? "NEXT VALUE FOR " : "PREVIOUS VALUE FOR ");
            writer.Write(writer.Quote(node.Sequence));
            return;
        }
        PostgreSql(writer, "sequence.value");
        string target = node.ResultType.Id.Value switch { "int16" => "smallint", "int32" => "integer", "int64" => "bigint",
            _ => throw new KordaOrmException("KORM-TYPE-003", "Sequence", "An integer sequence result is required.") };
        writer.Write(node.Action == SequenceAction.Next ? "CAST(nextval(CAST(" : "CAST(currval(CAST(");
        // regclass parses a qualified name. Quote each identifier first, then let the dialect quote the complete text literal.
        writer.Visit(SqlSemanticBuilder.Literal(new TypedLiteral.TextValue(writer.Quote(node.Sequence)), SqlTypes.Text.Descriptor), 0);
        writer.Write(" AS regclass)) AS " + target + ")");
    }

    private static void PostgreSql(ISqlWriter writer, string role)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", role, "This operation requires PostgreSQL composite or sequence semantics.") { Profile = writer.Profile };
    }
}
