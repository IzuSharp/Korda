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
        writer.Write(") AS " + writer.Identifier(node.Identity) + ")");
    }

    internal static void Write(UdtMemberNode node, ISqlWriter writer)
    {
        PostgreSql(writer, "composite.member");
        writer.Write("("); writer.Visit(node.Source, 0); writer.Write(")");
        foreach (var member in node.Path) writer.Write("." + writer.Identifier(member.Name));
    }

    internal static void Write(SequenceValueNode node, ISqlWriter writer)
    {
        if (node.ResultType.Id.Value == "decimal-integer") RequireBigIntegerResult(node, writer.Profile);
        if (writer.Profile.Family == DatabaseFamily.MariaDb)
        {
            if (node.ResultType.Id.Value is not ("int64" or "decimal-integer") || node.Action == SequenceAction.Current && node.ResultType.Nullability != SqlNullability.Nullable)
                throw new KordaOrmException("KORM-DIALECT-001", "Sequence", "MariaDB sequence results are BIGINT and PREVIOUS VALUE can be SQL NULL.") { Profile = writer.Profile };
            writer.Write(node.Action == SequenceAction.Next ? "NEXT VALUE FOR " : "PREVIOUS VALUE FOR ");
            writer.Write(writer.Identifier(node.Sequence));
            return;
        }
        PostgreSql(writer, "sequence.value");
        string target = node.ResultType.Id.Value switch { "int16" => "smallint", "int32" => "integer", "int64" or "decimal-integer" => "bigint",
            _ => throw new KordaOrmException("KORM-TYPE-003", "Sequence", "An integer sequence result is required.") };
        writer.Write(node.Action == SequenceAction.Next ? "CAST(nextval(CAST(" : "CAST(currval(CAST(");
        // regclass parses a qualified name. Quote each identifier first, then let the dialect quote the complete text literal.
        writer.Visit(SqlSemanticBuilder.Literal(new TypedLiteral.TextValue(writer.Identifier(node.Sequence)), SqlTypes.Text.Descriptor), 0);
        writer.Write(" AS regclass)) AS " + target + ")");
    }

    private static void RequireBigIntegerResult(SequenceValueNode node, SqlProfile profile)
    {
        string operation = node.Action == SequenceAction.Next ? "sequence.next" : "sequence.current";
        string? codec = profile.Family switch
        {
            DatabaseFamily.PostgreSql => "postgresql.decimal-integer.exact.v1",
            DatabaseFamily.MariaDb => "mariadb.decimal-integer.exact.v1",
            _ => null
        };
        var row = profile.Rules?.DescribeCapabilities(profile).Require(operation, operation + ".decimal-integer");
        if (codec is null || row?.State != SqlCapabilityState.Native || !row.RequiredCodecIds.Contains(codec))
            throw new KordaOrmException("KORM-DIALECT-001", operation, "An exact integral result reader is required for this sequence.") { Profile = profile };
    }

    private static void PostgreSql(ISqlWriter writer, string role)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", role, "This operation requires PostgreSQL composite or sequence semantics.") { Profile = writer.Profile };
    }
}
