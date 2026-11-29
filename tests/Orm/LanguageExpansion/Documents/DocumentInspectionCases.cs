using Korda.Orm;

internal static class DocumentInspectionCases
{
    internal static void Run(string directory)
    {
        var ints = Sql.ArrayType(SqlTypes.Int32);
        var array = Sql.Array(ints, Sql.Literal(17));
        var binary = Sql.JsonbArray(Sql.Literal(23));
        var length = Sql.JsonbArrayLength(binary);
        var xml = Sql.XmlParseContent(Sql.Literal("<r/>"), SqlXml.Type);
        var fields = length.GetJsonArrayLengthField().AsField(binary.Type).GetJsonArrayFields();
        var declaration = Sql.Composite<int>(Sql.Name("inspected_type"), static n => n,
            Sql.CompositeAttribute("member", SqlTypes.Int32));
        var composite = declaration.Constructor(Sql.Literal(29));
        var member = (Field<int>)composite.Arguments.Single();
        var old = Sql.Value(31, SqlTypes.Int32);
        var next = Sql.Value(37, SqlTypes.Int32);
        var expression = Sql.ArrayAppend(ints, Sql.Array(ints, old), next);
        var extracted = expression.GetArrayAppendAppend().AsField(SqlTypes.Int32);
        var oldSlot = new Param<int>(((ParameterNode)old.Node).Slot, "unused", SqlTypes.Int32);
        var newSlot = new Param<int>(((ParameterNode)next.Node).Slot, "survives", SqlTypes.Int32);
        if (extracted.Captured.GetCaptured(newSlot).Value != 37)
            throw new Exception("Extracted operand lost its captured value.");
        try { extracted.Captured.GetCaptured(oldSlot); throw new Exception("Extracted operand retained its sibling's value."); }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-001") { }
        var values = new SqlNode[] {
            array.GetArrayElements().Single().AsField(SqlTypes.Int32).Node,
            fields.Single().AsField(SqlTypes.Int32).Node,
            xml.GetXmlParseContent().AsField(SqlTypes.Text).Node, member.Node
        };
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = ExpansionFixtureProfiles.For(family);
            var cap = ExpansionCatalog.Describe(profile);
            foreach (var id in new[] { "model.e11.array.read-elements", "model.e13.jsonbarraylength.read-field",
                "model.e14.xmlparse.read-content", "model.n04.udtconstructor.read-args" })
            {
                var row = cap.Require(id, id);
                if (row.State != SqlCapabilityState.Native || !row.RequiredCodecIds.IsEmpty)
                    throw new Exception("A structural operand acquired its enclosing operation's dialect or codec gate: " + id);
            }
            var writer = new TestWriter(profile);
            var query = "SELECT " + string.Join(", ", values.Select(writer.Render));
            File.WriteAllText(Path.Combine(directory, family + "-inspection.sql"), query);
            if (family != DatabaseFamily.PostgreSql)
                foreach (var complete in new SqlNode[] { array.Node, length.Node, xml.Node })
                {
                    try { new TestWriter(profile).Render(complete); }
                    catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001") { continue; }
                    throw new Exception("Expected the enclosing array, JSONB or XML operation to reject " + family);
                }
        }
    }
}
