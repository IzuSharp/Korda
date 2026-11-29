using Korda.Orm;

internal static class JsonModelCases
{
    internal static void Run(string directory, SqlProfile pg, SqlProfile sqlite)
    {
        static Field<string> Text(string value) => Sql.Literal(value, SqlTypes.Text);
        var one = Sql.Literal(1, SqlTypes.Int32);
        var two = Sql.Literal(2, SqlTypes.Int32);
        var document = Sql.JsonObject(one.As("x"), two.As("y"));
        var entries = document.GetJsonObjectEntries();
        Check(entries.Length == 2 && entries[0].GetJsonEntryKey().AsField(SqlTypes.Text).Node == Text("x").Node &&
            entries[1].GetJsonEntryValue().AsField(SqlTypes.Int32).Node == two.Node, "named constructor entries");
        var omitted = Sql.JsonObject(Sql.NoJsonEntry(SqlTypes.Text), Sql.NoJsonEntry(Sql.XmlComment("old", SqlXml.Type)));
        Check(omitted.GetJsonObjectEntries().IsEmpty && ReferenceEquals(omitted.Captured, ParameterValues.Empty), "omitted entry does not capture");
        var updated = document.WithJsonObjectEntries([entries[1]]).WithJsonNullOption(JsonNullOption.Absent);
        Check(updated.GetJsonNullOption() == JsonNullOption.Absent &&
            updated.WithJsonNullOption(JsonNullOption.Default).GetJsonNullOption() == JsonNullOption.Default, "reset null policy");
        var docType = document.Type;
        var returning = updated.Returning(SqlTypes.Text);
        Check(returning.GetJsonBaseType() == docType.Descriptor && returning.GetJsonReturning() == SqlTypes.Text.Descriptor &&
            returning.Type == SqlTypes.Text && returning.WithJsonBaseType(docType).WithoutJsonReturning(docType).Type == docType &&
            returning.WithoutJsonReturning(docType).GetJsonReturning() == null, "clear explicit RETURNING");
        var array = Sql.JsonArray(one, two).WithJsonArrayFields([two]);
        Check(array.GetJsonArrayFields().Single().AsField(SqlTypes.Int32).Node == two.Node, "replace array elements");
        var old = Sql.JsonGetAttributeAsText(document, "old");
        var changed = old.WithJsonGetAttributeAsTextAttribute(Text("y"));
        Check(ReferenceEquals(changed.Captured, ParameterValues.Empty) &&
            changed.GetJsonGetAttributeAsTextField().AsField(docType).Node == document.Node, "replace scalar operand");
        Reject(() => old.WithJsonGetAttributeAsTextAttribute(two));
        var path = Sql.JsonValue(document, Text("$.missing")).Returning(SqlTypes.Int32);
        var stored = path.WithJsonOnEmptyDefault(two);
        Check(stored.GetJsonOnEmpty() == JsonPathOutcome.Default && stored.GetJsonOnEmptyDefault()!.AsField(SqlTypes.Int32).Node == two.Node,
            "store fallback independently");
        var active = stored.WithJsonOnEmpty(JsonPathOutcome.Value);
        var inactive = active.WithJsonOnEmpty(JsonPathOutcome.Null).WithJsonOnEmptyDefault(null);
        Check(inactive.GetJsonOnEmptyDefault() == null && path.Default(two).OnError().GetJsonOnError() == JsonPathOutcome.Value,
            "default roles independent");
        Reject(() => active.WithJsonOnEmptyDefault(null));
        Reject(() => active.Returning(SqlTypes.Text));
        Reject(() => active.WithoutJsonReturning(Sql.NullableJsonType));
        Reject(() => stored.Returning(SqlTypes.Text).WithJsonOnEmpty(JsonPathOutcome.Value));
        Reject(() => path.WithJsonOnEmpty(JsonPathOutcome.EmptyObject));
        var emptyObject = Sql.JsonQuery(document, Text("$.missing")).WithJsonOnEmpty(JsonPathOutcome.EmptyObject);
        var objectAgg = Sql.JsonObjectAgg(Text("x"), one).WithJsonObjectAggEntry(entries[1]);
        Check(objectAgg.GetJsonObjectAggEntry().GetJsonEntryValue().Type == two.TypeDescriptor &&
            Sql.JsonArrayAggDistinct(one).WithJsonArrayAggField(two).GetJsonArrayAggDistinct(), "aggregate operands");
        var table = Table.Define(Sql.Name("json_rows"));
        var n = table.Column("n", SqlTypes.NullableInt32);
        var data = Sql.Select(n.As("ordered")).From(table).OrderBy(n.Desc());
        var values = Sql.JsonArray(data).NullOnNull();
        var none = values.WithJsonArraySelect(data.Where(Sql.False()));
        var jsonb = Sql.JsonbArray(data);
        var binaryMember = Sql.JsonbObject(Text("single"), data.Limit(1), SqlTypes.NullableInt32);
        Check(values.GetJsonArraySelect(SqlTypes.NullableInt32).Node == data.Node &&
            binaryMember.GetJsonObjectEntries().Length == 1, "scalar versus array subqueries");
        QueryValidator.Validate(Sql.Select(values).Node);
        Check(Sql.Json(null).JsonData() == "null" && Sql.JsonOrNull(null) == null &&
            Sql.JsonbOrNull("null")!.Value.JsonData() == "null" && Sql.Jsonb(" { \"k\" : 1 } ").JsonData() == " { \"k\" : 1 } ", "strict lexical carrier policies");
        Reject(() => Sql.Json("{ invalid"));
        Reject(() => Sql.Jsonb("1 2"));
        var setups = new[] { (pg, "postgres"), (sqlite, "sqlite"), (pg with { Family = DatabaseFamily.MySql }, "mysql") };
        foreach (var (profile, name) in setups)
        {
            var writer = new TestWriter(profile);
            var sql = new List<string> { writer.Render(values.Node), writer.Render(values.AbsentOnNull().Node), writer.Render(none.Node) };
            if (profile.Family == DatabaseFamily.PostgreSql)
                sql.AddRange([writer.Render(jsonb.Node), writer.Render(active.Node), writer.Render(emptyObject.Node), writer.Render(Sql.JsonArray(data.Where(Sql.False())).Node)]);
            File.WriteAllText(Path.Combine(directory, name + "-json-model.sql"), "SELECT " + string.Join(", ", sql) + ";");
        }
        Reject(() => new TestWriter(pg with { Family = DatabaseFamily.MariaDb }).Render(values.Node));
        Reject(() => new TestWriter(sqlite).Render(jsonb.Node));
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (KordaOrmException) { return; }
        throw new InvalidOperationException("Expected a typed JSON model rejection.");
    }
}
