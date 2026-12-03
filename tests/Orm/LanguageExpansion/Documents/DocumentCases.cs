using Korda.Orm;

internal static class DocumentCases
{
    internal static void Run(string directory, SqlProfile pg, SqlProfile sqlite)
    {
        Directory.CreateDirectory(directory);
        static Field<string> Str(string value) => Sql.Literal(value, SqlTypes.Text);
        var nil = Sql.Literal<string?>(null, SqlTypes.NullableText);
        var one = Sql.Literal(1, SqlTypes.Int32);
        var two = Sql.Literal(2, SqlTypes.Int32);
        var document = Sql.JsonObject(Sql.JsonEntry(Str("id"), one), Sql.JsonEntry(Str("n"), nil),
            Sql.JsonEntry(Str("a.b"), Str("A")), Sql.JsonEntry(Str("a\"b"), Str("B")), Sql.NoJsonEntry());
        var entries = new[] { Sql.JsonEntry(Str("keep"), one) };
        var frozen = Sql.JsonObject(entries);
        entries[0] = Sql.JsonEntry(Str("changed"), two);
        Check(((JsonConstructionNode)frozen.Node).Members[0].Key is LiteralNode { Value: TypedLiteral.TextValue { Value: "keep" } }, "frozen object members");
        foreach (var field in new[] { Sql.JsonArray(one).Returning(SqlTypes.Int32),
            Sql.JsonArray(Sql.Select(one)).Returning(SqlTypes.Int32), document.Returning(SqlTypes.Int32),
            Sql.JsonArrayAgg(one).Returning(SqlTypes.Int32), Sql.JsonObjectAgg(Str("k"), one).Returning(SqlTypes.Int32) })
        {
            try { new TestWriter(pg).Render(field.Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "json.constructor.returning-type" && error.Profile == pg) { continue; }
            throw new InvalidOperationException("An SQL/JSON constructor accepted an integer RETURNING target.");
        }
        var path = Sql.JsonQuery(document, Str("$.unknown")).ErrorOnEmpty().NullOnError().WithConditionalWrapper();
        Check(path.Node is JsonConstructionNode { OnEmpty.Policy: DocumentOnOutcome.Error, OnError.Policy: DocumentOnOutcome.Null, Wrapper: JsonWrapper.Conditional },
            "independent path policy and wrapper state");
        var fallback = Sql.JsonGetAttribute(document, "fallback");
        var defaulted = Sql.JsonQuery(document, Str("$.absent")).DefaultOnEmpty(fallback);
        Check(defaulted.Node is JsonConstructionNode { OnEmpty.DefaultValue: JsonConstructionNode }, "default value retains the actual expression");
        var missingItems = Sql.JsonQuery(document, Str("$.unknown[*]")).ErrorOnEmpty();
        File.WriteAllText(Path.Combine(directory, "sqlite-constructor-on-empty.sql"),
            "SELECT " + new TestWriter(ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite)).Render(missingItems.Node));
        Reject(() => new TestWriter(sqlite).Render(Sql.JsonbArray(one).Node));
        Reject(() => new TestWriter(sqlite).Render(Sql.JsonArray(one).AbsentOnNull().Node));
        Check(new TestWriter(pg).Render(path.Node).Contains("WITH CONDITIONAL WRAPPER ERROR ON EMPTY NULL ON ERROR", StringComparison.Ordinal),
            "composed path options reach SQL in grammar order");

        var integerArray = Sql.ArrayType(SqlTypes.Int32);
        var input = Sql.Array(integerArray, one, one, two);
        int callbackCount = 0;
        var capturedMap = Sql.ArrayMap(integerArray, SqlArray<int>.Create(SqlTypes.Int32, [1, 2]), integerArray, item =>
        {
            callbackCount++;
            return item;
        });
        Check(callbackCount == 1 && capturedMap.Node is FunctionNode { Arguments: [ParameterNode, SQLLambdaNode] }, "captured array and one-shot SQL callback");
        var capturedDocument = Sql.JsonGetAttribute(JsonText.Parse("{\"k\":1}"), "k");
        Check(capturedDocument.Node is JsonConstructionNode { Arguments: [ParameterNode first, ParameterNode second] } &&
            first.Slot != second.Slot, "document and key retain separate capture slots");
        var memberEntry = Sql.JsonEntry("amount", 31, SqlTypes.Int32);
        Check(memberEntry.Value.Node is ParameterNode && memberEntry.Key.Node is ParameterNode &&
            Sql.JsonObjectAgg(memberEntry).Node is AggregateCallNode { Arguments: [ParameterNode, ParameterNode] }, "typed JSON member accessors");
        var staged = Sql.Key("amount");
        var stagedEntry = staged.Value(Sql.Select(one), SqlTypes.NullableInt32);
        Check(stagedEntry.Key.Node is ParameterNode && stagedEntry.Value.Node is ScalarSubqueryNode &&
            staged.Value(two).Key.Node == stagedEntry.Key.Node, "staged key snapshot reused by typed field and scalar-query paths");
        var xml = SqlTypes.Define<string>(new(new("xml"), typeof(string), SqlNullability.NonNull, new()), static v => v);
        var doc = Sql.XmlElement(new(["r"]), Sql.XmlAttributes(one.As("id")), xml, Str("<&"));
        var query = Sql.XmlQuery(Str("/r/text()"), doc, SqlTypes.NullableReference(xml));
        var exists = Sql.XmlExists(Str("/r[@id='1']"), doc, XmlPassingMode.ByReference);
        Reject(() => new TestWriter(sqlite).Render(doc.Node));
        Reject(() => new TestWriter(pg).Render(Sql.XmlQuery(Str("/r"), doc, SqlTypes.NullableReference(xml), XmlPassingMode.ByValue).Node));
        var s = new TestWriter(sqlite);
        var common = new SqlNode[] {
            Sql.JsonGetAttribute(document, Str("n")).Node,
            Sql.JsonGetAttribute(document, Str("absent")).Node,
            Sql.JsonGetAttributeAsText(document, Str("n")).Node,
            Sql.JsonGetAttributeAsText(document, Str("a.b")).Node,
            Sql.JsonGetAttributeAsText(document, Str("a\"b")).Node,
            Sql.JsonKeyExists(document, Str("n")).Node,
            Sql.JsonArrayLength(Sql.JsonArray(one, nil, two)).Node,
            Sql.JsonGetElement(Sql.JsonArray(one, nil, two), one).Node,
            Str("invalid").IsJson().Node, nil.IsNotJson().Node
        };
        File.WriteAllText(Path.Combine(directory, "sqlite.sql"), "SELECT " + string.Join(", ", common.Select(s.Render)) + ", " +
            s.Render(Sql.JsonSet(document, Str("$.id"), two).Node) + ", " +
            s.Render(Sql.JsonGetAttribute(Sql.JsonObject(Sql.JsonEntry(Str("nested"), Sql.JsonArray(one, nil))), Str("nested")).Node));
        File.WriteAllText(Path.Combine(directory, "sqlite-aggregate.sql"), "SELECT " + s.Render(Sql.JsonArrayAgg(one).Node) +
            ", " + s.Render(Sql.JsonObjectAgg(Str("k"), one).Node) + " FROM (SELECT 1 WHERE FALSE)");
        var stored = Table.Define(new(["json_source"])).Column("doc", Sql.JsonType);
        File.WriteAllText(Path.Combine(directory, "sqlite-exact.sql"), "SELECT " +
            s.Render(Sql.JsonGetAttribute(stored, Str("a.\"b")).Node) + ", " +
            s.Render(Sql.JsonGetAttributeAsText(stored, Str("a.\"b")).Node) + ", " +
            s.Render(Sql.JsonGetElementAsText(Sql.JsonArray(one, two), Sql.Literal(-1, SqlTypes.Int32)).Node) + " FROM json_source");
        foreach (var (family, name) in new[] { (DatabaseFamily.MySql, "mysql"), (DatabaseFamily.MariaDb, "mariadb") })
        {
            var w = new TestWriter(pg with { Family = family });
            File.WriteAllText(Path.Combine(directory, name + ".sql"), "SELECT " + string.Join(", ", common.Select(w.Render)) + ", " +
                w.Render(Sql.JsonSet(document, Str("$.id"), two).Node) + ", " +
                w.Render(Sql.JsonGetAttribute(Sql.JsonObject(Sql.JsonEntry(Str("nested"), Sql.JsonArray(one, nil))), Str("nested")).Node));
        }
        var p = new TestWriter(pg);
        File.WriteAllText(Path.Combine(directory, "postgres.sql"), "SELECT json_build_array(" +
            string.Join(", ", common.Concat(new SqlNode[] {
                Sql.JsonArray(nil, one).AbsentOnNull().Node,
                Sql.JsonArray(nil, one).Returning(SqlTypes.Text).Node,
                Sql.JsonQuery(document, Str("$.id")).WithUnconditionalWrapper().Node,
                Sql.XmlSerializeDocument(doc, SqlTypes.Text).Node, exists.Node, query.Node,
                doc.IsDocument().Node, Sql.XmlComment(Str("safe"), xml).Node,
                Sql.ArrayReverse(integerArray, input).Node, Sql.Cardinality(integerArray, input).Node,
                Sql.ArrayRemove(integerArray, input, one).Node,
                Sql.ArrayLength(integerArray, Sql.Array(integerArray)).Node, Sql.Cardinality(integerArray, Sql.Array(integerArray)).Node,
                Sql.ArrayGet(integerArray, Sql.ArrayFill(integerArray, two, two, Sql.Literal(-1, SqlTypes.Int32)), Sql.Literal(-1, SqlTypes.Int32), SqlTypes.NullableInt32).Node,
            }).Select(p.Render)) + ");");
        var distinct = Sql.JsonArrayAggDistinct(one);
        var aggregate = (AggregateCallNode)distinct.Node;
        var sorted = aggregate with { WithinGroup = [new(one.Node, SortDirection.Descending, NullOrder.First)], Filter = Sql.True().Node };
        File.WriteAllText(Path.Combine(directory, "postgres-aggregate.sql"), "SELECT json_build_array(" +
            p.Render(sorted) + ", " + p.Render(Sql.JsonArrayAgg(nil).AbsentOnNull().Node) + ", " +
            p.Render(Sql.XmlAgg(doc, SqlTypes.NullableReference(xml)).Node) + ") FROM (VALUES (1), (2)) AS rows(n);");
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
    private static void Reject(Action operation)
    {
        try { operation(); }
        catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001") { return; }
        throw new InvalidOperationException("Expected an unsupported profile diagnostic.");
    }
}
