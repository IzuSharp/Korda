namespace Korda.Orm;

// SQL/XML construction and passing roles follow XMLElement, XMLAttributesImpl,
// XMLParse, XMLQuery and XMLExists at jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177).
internal static class XmlFunctionWriter
{
    internal static void Write(FunctionNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", "XML", "This profile has no verified XML scalar function.") { Profile = writer.Profile };
        writer.Write(node.Function switch { FunctionId.Xmlcomment => "xmlcomment(", FunctionId.Xmlconcat => "xmlconcat(",
            _ => throw new KordaOrmException("KORM-MODEL-001", "XML", "Unexpected XML scalar function.") });
        for (int i = 0; i < node.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            writer.Visit(node.Arguments[i], 0);
        }
        writer.Write(")");
    }

    internal static void Write(XmlConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw new KordaOrmException("KORM-DIALECT-001", "XML", "The selected profile does not have the required typed SQL/XML grammar.") { Profile = writer.Profile };
        switch (node.Operation)
        {
            case XmlConstruction.Document:
            case XmlConstruction.Content:
                writer.Write(node.Operation == XmlConstruction.Document ? "XMLPARSE(DOCUMENT " : "XMLPARSE(CONTENT ");
                writer.Visit(node.Arguments[0], 0); break;
            case XmlConstruction.Element:
                writer.Write("XMLELEMENT(NAME "); writer.Write(writer.Identifier(node.Name!));
                if (!node.Members.IsEmpty) { writer.Write(", XMLATTRIBUTES("); Members(); writer.Write(")"); }
                foreach (var item in node.Arguments) { writer.Write(", "); writer.Visit(item, 0); }
                break;
            case XmlConstruction.Forest:
                writer.Write("XMLFOREST("); Members(); break;
            case XmlConstruction.Pi:
                writer.Write("XMLPI(NAME "); writer.Write(writer.Identifier(node.Name!));
                if (!node.Arguments.IsEmpty) { writer.Write(", "); writer.Visit(node.Arguments[0], 0); }
                break;
            case XmlConstruction.SerializeDocument:
            case XmlConstruction.SerializeContent:
                writer.Write(node.Operation == XmlConstruction.SerializeDocument ? "XMLSERIALIZE(DOCUMENT " : "XMLSERIALIZE(CONTENT ");
                writer.Visit(node.Arguments[0], 0);
                writer.Write(" AS text"); break;
            case XmlConstruction.Exists:
                writer.Write("XMLEXISTS("); writer.Visit(node.Arguments[0], 0);
                writer.Write(node.Passing switch { XmlPassing.ByValue => " PASSING BY VALUE ", XmlPassing.ByReference => " PASSING BY REF ", _ => " PASSING " });
                writer.Visit(node.Arguments[1], 0); break;
            case XmlConstruction.Query:
                if (node.Passing is not (XmlPassing.Default or XmlPassing.ByReference))
                    throw new KordaOrmException("KORM-DIALECT-001", "xml.query.passing", "The XPath lowering accepts the pinned default and reference passing conventions.");
                // PostgreSQL xpath() returns xml[]. Unnest inside the scalar SELECT;
                // preserve XPath document order explicitly in the aggregate.
                writer.Write("(SELECT xmlagg(xpath_item ORDER BY xpath_ordinal) FROM unnest(xpath(");
                writer.Visit(node.Arguments[0], 0); writer.Write(", "); writer.Visit(node.Arguments[1], 0);
                writer.Write(")) WITH ORDINALITY AS xpath_items(xpath_item, xpath_ordinal)");
                break;
            default: throw new KordaOrmException("KORM-MODEL-001", "XML", "Unexpected XML construction operation.");
        }
        writer.Write(")");

        void Members()
        {
            for (int i = 0; i < node.Members.Length; i++)
            {
                if (i != 0) writer.Write(", ");
                var member = node.Members[i];
                if (member.Key is not LiteralNode { Value: TypedLiteral.TextValue name })
                    throw new KordaOrmException("KORM-MODEL-001", "XML", "XML members require a structural name.");
                writer.Visit(member.Value, 0); writer.Write(" AS "); writer.Write(writer.Quote(new SqlName([name.Value])));
            }
        }
    }
}
