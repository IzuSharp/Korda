using Korda.Orm;

internal static class OrderedJsonArrayCases
{
    internal static void Run(string directory, SqlProfile profile)
    {
        var w = new TestWriter(profile);
        var table = Table.Define(Sql.Name("matrix_ordered"));
        var number = table.Column("v",SqlTypes.NullableInt64);
        var key = table.Column("k",SqlTypes.NullableInt32);
        var text = table.Column("t",SqlTypes.NullableText);
        var doc = table.Column("j",Sql.JsonType);
        var flag = table.Column("b",SqlTypes.NullableBoolean);
        void Save(string name, IField field)
        {
            var expression = QueryProjection.Payload(field).Node;
            File.WriteAllText(Path.Combine(directory,profile.Family+"-ordered-json-"+name+".sql"),w.Render(expression));
        }
        void Reject(Action run,string reason)
        {
            try { run(); }
            catch (KordaOrmException e) when (e.Code=="KORM-DIALECT-001" && e.Operation==reason) { return; }
            throw new Exception("Expected " + reason);
        }

        StoredAggregateInputs.Validate(Sql.Select(Sql.JsonArrayAggDistinct(number)).From(table).Node,profile);
        Save("unique",Sql.JsonArrayAggDistinct(number).OrderBy(number.Desc(NullOrder.First)));
        if (profile.Family==DatabaseFamily.MySql)
        {
            var aggregate=Sql.JsonArrayAggDistinct(number).OrderBy(number.Desc(NullOrder.First));
            Save("wrapper",Sql.JsonArray(aggregate));
            Save("doublewrapper",Sql.JsonArray(Sql.JsonArray(aggregate)));
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(Sql.JsonQuery(aggregate,Sql.Literal("$")).WithUnconditionalWrapper()).From(table).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
            var strings=Sql.JsonArrayAgg(text).OrderBy(key.Asc());
            var extracted=Sql.JsonGetElementAsText(strings,Sql.Literal(0));
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(extracted).From(table).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
            var extractedProjection=Sql.Select(extracted.As("payload")).From(table);
            var projectedText=extractedProjection.AsTable("texts");
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(projectedText.Column("payload",SqlTypes.NullableText)).From(projectedText).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
            var textCte=Sql.Cte("texts",extractedProjection);
            var textReference=textCte.As("txt");
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(textReference.Column("payload",SqlTypes.NullableText)).From(textReference).With(textCte).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
            var boxed=Sql.JsonObject(Sql.JsonEntry(Sql.Literal("payload"),extracted));
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(boxed).From(table).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
            StoredAggregateInputs.Validate(Sql.Select(Sql.JsonArray(Sql.JsonArrayLength(strings))).From(table).Node,profile);
            var groups=Sql.Select(aggregate.As("j")).From(table);
            var derived=groups.AsTable("arrays");
            var reference=derived.Column("j",Sql.NullableJsonType);
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(Sql.JsonArray(reference)).From(derived).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
            var definition=Sql.Cte("arrays",groups);
            var cte=definition.As("d");
            Reject(() => StoredAggregateInputs.Validate(Sql.Select(Sql.JsonArray(cte.Column("j",Sql.NullableJsonType))).From(cte).With(definition).Node,profile),
                "document.aggregate.mysql-enclosing-packet");
        }
        Save("unordered",Sql.JsonArrayAggDistinct(number));
        var small = table.Column("v",SqlTypes.NullableInt16);
        var standard = table.Column("v",SqlTypes.NullableInt32);
        Save("small",Sql.JsonArrayAggDistinct(small).OrderBy(small.Desc(NullOrder.First)));
        Save("standard",Sql.JsonArrayAggDistinct(standard).OrderBy(standard.Desc(NullOrder.First)));
        Save("nullable",Sql.JsonArrayAggDistinct(number).NullOnNull().OrderBy(number.Asc(NullOrder.Last)));
        Save("text",Sql.JsonArrayAgg(text).OrderBy(key.Asc(NullOrder.Last),number.Desc()));
        Save("nested",Sql.JsonArrayAgg(doc).OrderBy(key.Asc()));
        Save("boolean",Sql.JsonArrayAgg(flag).OrderBy(key.Asc()));
        Reject(() => w.Render(Sql.JsonArrayAggDistinct(text).Node),"document.aggregate.distinct-input");
        Reject(() => w.Render(Sql.JsonArrayAggDistinct(number).OrderBy(key.Desc()).Node),"document.aggregate.distinct-order");
        Reject(() => w.Render(Sql.JsonArrayAggDistinct(number).AbsentOnNull().Node),"document.aggregate.omitted-null-array");
        Reject(() => StoredAggregateInputs.Validate(Sql.Select(Sql.JsonArrayAggDistinct(text)).From(table).Node,profile),
            "document.aggregate.distinct-input");
        var baseCall=(AggregateCallNode)Sql.JsonArrayAggDistinct(number).Node;
        var original=(ColumnNode)number.Node;
        Reject(() => MariaJsonAggregateWriter.Validate(baseCall with { Arguments=[original with { ConversionId="fixture.unknown" }] },profile),
            "document.aggregate.distinct-input");
        Reject(() => MariaJsonAggregateWriter.Validate(baseCall with { Arguments=[original with
            { Type=original.Type with { Facets=original.Type.Facets with { Domain="fixture.domain" } } }] },profile),
            "document.aggregate.distinct-input");
        var captured=Sql.Value((long?)12,SqlTypes.NullableInt64);
        var bindings=new List<SlotId>();
        var prepared=new TestWriter(profile,parameter => bindings.Add(parameter.Slot));
        string sql=prepared.Render(Sql.JsonArrayAggDistinct(captured).OrderBy(captured.Asc()).Node);
        if (bindings.Count!=sql.Count(c => c=='?') || bindings.Count<2 || bindings.Distinct().Count()!=1)
            throw new Exception("Expected one logical integer capture to supply every emitted occurrence.");
        File.WriteAllText(Path.Combine(directory,profile.Family+"-ordered-json-bound.sql"),sql);
        var name = new SqlFunctionSignature<long?>(Sql.Name("tick"),SqlTypes.NullableInt64,"fixture.tick",
            RoutineVolatility.Volatile,SqlTypes.NullableInt64.Descriptor);
        var tick = Sql.Function(name,number);
        Reject(() => w.Render(Sql.JsonArrayAggDistinct(tick).Node),"document.aggregate.repeated-input");
        var projected = Sql.Select(tick.As("v")).From(table).AsTable("unfrozen");
        var outer = Sql.Select(Sql.JsonArrayAggDistinct(projected.Column("v",SqlTypes.NullableInt64))).From(projected);
        Reject(() => StoredAggregateInputs.Validate(outer.Node,profile),"document.aggregate.unmaterialized-input");
        var framed = Sql.Select(Sql.JsonArrayAggDistinct(number).Over(Sql.Window())).From(table);
        Reject(() => StoredAggregateInputs.Validate(framed.Node,profile),"document.aggregate.window");
    }
}
