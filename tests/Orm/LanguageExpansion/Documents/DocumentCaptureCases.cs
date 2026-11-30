using Korda.Orm;

internal static class DocumentCaptureCases
{
    internal static void Run()
    {
        var text = Sql.Param("same_text", SqlTypes.Text);
        var before = Bound(text, "old");
        var after = Bound(text, "new");
        var one = Sql.Literal(1, SqlTypes.Int32);
        var document = Sql.JsonObject(one.As("x"));
        var member = Sql.JsonGetAttribute(document, before).WithJsonGetAttributeAttribute(after);
        Check(member.Captured.GetCaptured(text).Value == "new", "JSON operand rebinding");
        var shared = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("data", SqlTypes.Text), before));
        Conflict(() => Sql.JsonGetAttribute(shared, before).WithJsonGetAttributeAttribute(after));

        var key = Sql.Param("same_number", SqlTypes.Int32);
        var initial = Bound(key, 1);
        var next = Bound(key, 2);
        var path = Sql.JsonValue(document, Sql.Literal("$.missing", SqlTypes.Text)).Returning(SqlTypes.Int32);
        var fallback = path.DefaultOnEmpty(initial);
        Check(fallback.WithJsonOnEmptyDefault(next).Captured.GetCaptured(key).Value == 2 &&
            fallback.DefaultOnEmpty(next).Captured.GetCaptured(key).Value == 2, "JSON fallback rebinding");
        var both = fallback.DefaultOnError(initial);
        Conflict(() => both.DefaultOnEmpty(next));
        Conflict(() => both.WithJsonOnEmptyDefault(next));

        var array = Sql.ArrayType(SqlTypes.Int32);
        Check(Sql.ArrayAppend(array, Sql.Array(array, one), initial).WithArrayAppendAppend(next).Captured.GetCaptured(key).Value == 2,
            "SQL array item rebinding");
        Conflict(() => Sql.ArrayAppend(array, Sql.Array(array, initial), initial).WithArrayAppendAppend(next));
        Check(Sql.JsonArrayAgg(initial).WithJsonArrayAggField(next).Captured.GetCaptured(key).Value == 2, "JSON array aggregate rebinding");
        Conflict(() => Sql.JsonArrayAgg(initial).OrderBy(initial.Desc()).WithJsonArrayAggField(next));
        var entry = Sql.JsonEntry(Sql.Literal("k", SqlTypes.Text), next);
        Check(Sql.JsonObjectAgg(before, initial).WithJsonObjectAggEntry(entry).Captured.GetCaptured(key).Value == 2, "JSON object aggregate rebinding");
        var xml = Sql.Param("same_xml", SqlXml.Type);
        var xmlBefore = Bound(xml, SqlXml.ValueOf("<a/>"));
        var xmlAfter = Bound(xml, SqlXml.ValueOf("<b/>"));
        var aggregate = Sql.XmlAgg(xmlBefore, SqlTypes.NullableReference(SqlXml.Type));
        Check(aggregate.WithXmlAggField(xmlAfter).Captured.GetCaptured(xml).Value.Data == "<b/>", "XML aggregate rebinding");
        Conflict(() => aggregate.OrderBy(xmlBefore.Desc()).WithXmlAggField(xmlAfter));
    }

    private static Field<T> Bound<T>(Param<T> parameter, T value) =>
        new(parameter.Type, new ParameterNode(parameter.Id, parameter.Type.Descriptor), ParameterValues.Empty.With(parameter, value));

    private static void Conflict(Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-002") { return; }
        throw new InvalidOperationException("A retained operand should have rejected a contradictory token.");
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
