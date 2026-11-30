using Korda.Orm;

internal static class XmlModelCases
{
    internal static void Run(string directory, SqlProfile profile)
    {
        DocumentCaptureCases.Run();
        var xml = SqlXml.Type;
        var nullable = SqlTypes.NullableReference(xml);
        var raw = SqlXml.ValueOf("<r/>");
        Check(SqlXml.OrNull(null) == null && SqlXml.ValueOf(null).Data == "null" &&
            SqlXml.ValueOf("<unparsed").ToString() == "<unparsed" &&
            raw.Equals(SqlXml.ValueOf("<r/>")) && raw.GetHashCode() == SqlXml.ValueOf("<r/>").GetHashCode() &&
            !raw.Equals(SqlXml.ValueOf("<r></r>")), "lexical XML wrapper");
        var input = Sql.Literal(12, SqlTypes.Int32);
        var fields = new List<IField> { input.As("id") };
        var attributes = Sql.XmlAttributes(fields);
        var forest = Sql.XmlForest(xml, fields);
        fields.Clear();
        var doc = Sql.XmlElement("r", attributes, xml, new List<IField> { input });
        var attr = doc.GetXmlElementAttributes().GetAttributes().Single();
        Check(attr.AsField(SqlTypes.Int32).Node is AliasNode { Alias: "id" } &&
            doc.GetXmlElementContent().Single().Type == SqlTypes.Int32.Descriptor &&
            doc.GetXmlElementName().Segments.SequenceEqual(["r"]) && forest.GetXmlForestFields().Single().Type == input.TypeDescriptor,
            "XML names and frozen member sequence");
        var text = Sql.Literal("new", SqlTypes.Text);
        var comment = Sql.XmlComment("old", xml);
        var newComment = comment.WithXmlCommentText(text);
        Check(newComment.GetXmlCommentText().AsField(SqlTypes.Text).Node == text.Node &&
            ReferenceEquals(newComment.Captured, ParameterValues.Empty), "comment operand capture pruning");
        var pi = Sql.XmlPi("old", xml).WithXmlPiTarget(new(["target"])).WithXmlPiContent(input);
        Check(pi.GetXmlPiContent()!.AsField(SqlTypes.Int32).Node == input.Node &&
            pi.WithXmlPiContent(null).GetXmlPiContent() == null, "optional PI content");
        var path = Sql.Literal("/r/text()", SqlTypes.Text);
        var query = Sql.XmlQuery(path).PassingByRef(doc, nullable);
        var existsRef = Sql.XmlExists(path).PassingByRef(doc);
        var existsValue = Sql.XmlExists(path).PassingByValue(doc);
        Check(Sql.XmlExists("/r").PassingByValue(raw).GetXmlExistsPassingMode() == XmlPassingMode.ByReference &&
            existsValue.GetXmlExistsPassingMode() == XmlPassingMode.ByValue && existsRef.GetXmlExistsPassingMode() == XmlPassingMode.ByReference &&
            Sql.XmlExists(path).Passing(raw).GetXmlExistsPassingMode() == XmlPassingMode.Default &&
            Sql.XmlQuery(path).Passing(raw).GetXmlQueryPassingMode() == XmlPassingMode.Default &&
            Sql.XmlQuery(path).PassingByRef(raw).GetXmlQueryPassingMode() == XmlPassingMode.ByReference, "XPath passing overloads");
        Check(query.GetXmlQueryPath().AsField(SqlTypes.Text).Node == path.Node &&
            query.GetXmlQueryPassing().AsField(xml).Node == doc.Node && existsRef.GetXmlExistsPassing().Type == xml.Descriptor &&
            existsValue.GetXmlExistsPath().AsField(SqlTypes.Text).Node == path.Node, "XPath model");
        var ser = Sql.XmlSerializeContent(raw, SqlTypes.Text).WithXmlSerializeValue(doc).WithXmlSerializeIsContent(false)
            .WithXmlSerializeType(SqlTypes.NullableText);
        Check(!ser.GetXmlSerializeIsContent() && ser.GetXmlSerializeType() == SqlTypes.NullableText &&
            ser.GetXmlSerializeValue().AsField(xml).Node == doc.Node && ReferenceEquals(ser.Captured, ParameterValues.Empty), "XML serialization model");
        Check(Sql.XmlParseContent("text", xml).GetXmlParseIsContent() &&
            Sql.XmlParseDocument("<r/>", xml).GetXmlParseContent().Type == SqlTypes.Text.Descriptor, "parse operands");
        var oldInput = Sql.XmlComment("old", xml);
        var agg = Sql.XmlAgg(oldInput, nullable).OrderBy(new List<SortField> { input.Desc() }).WithXmlAggField(doc);
        Check(agg.GetXmlAggField().AsField(xml).Node == doc.Node && ((AggregateCallNode)agg.Node).WithinGroup.Length == 1 &&
            ReferenceEquals(agg.Captured, ParameterValues.Empty), "aggregate modifiers and captures");
        var predicate = oldInput.IsNotDocument().WithXmlDocumentField(doc);
        Check(predicate.Node is NotNode && predicate.GetXmlDocumentField().Type == xml.Descriptor, "negated document predicate");
        Reject("KORM-QUERY-004", () => input.GetXmlPiContent());
        Reject("KORM-TYPE-003", () => ser.WithXmlSerializeType(SqlTypes.Int32));
        Reject("KORM-SCOPE-002", () => Sql.XmlForest(xml, new List<IField> { input.As("id"), input.As("id") }));
        var writer = new TestWriter(profile);
        var changedForest = forest.WithXmlForestFields(new[] { text.As("text") });
        var values = new SqlNode[] { ser.Node, pi.Node, existsRef.Node, existsValue.Node, query.Node, changedForest.Node };
        File.WriteAllText(Path.Combine(directory, "postgres-xml-model.sql"), "SELECT json_build_array(" +
            string.Join(", ", values.Select(writer.Render)) + ");");

        var name = new SqlName(["qualified", "fn"]);
        var routine = new SqlFunctionSignature<int>(name, SqlTypes.Int32, "fixture.fn", RoutineVolatility.Immutable,
            SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor);
        var args = new List<IField> { input, comment.GetXmlCommentText().AsField(SqlTypes.Text) };
        var call = Sql.Function(name, routine, args);
        args.Clear();
        var operands = call.GetFunctionArguments();
        Check(operands.Length == 2 && operands[0].AsField(SqlTypes.Int32).Node == input.Node &&
            !ReferenceEquals(operands[1].AsField(SqlTypes.Text).Captured, ParameterValues.Empty), "routine argument snapshots");
        Reject("KORM-SCOPE-001", () => Sql.Function("qualified.fn", routine, input, text));
        Reject("KORM-QUERY-004", () => Sql.AggregateDistinct(name, routine, input, text).GetFunctionArguments());
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException ex) when (ex.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
