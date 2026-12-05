using Korda.Orm;

internal static class SqliteJsonConstructedIntervalCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var table = Table.Define(Sql.Name("interval_source"));
        var flag = table.Column("pick", SqlTypes.Int32);
        var row = table.Column("path", SqlTypes.Text);
        var left = Sql.Param("left", SqlTypes.NullableInt64);
        var right = Sql.Param("right", SqlTypes.NullableInt64);
        var selector = Sql.Param("selector", SqlTypes.Text);
        var a = Sql.Value(left);
        var b = Sql.Value(right);
        var target = SqlTypes.NullableDayToSecond;
        var empty = Watch("interval_empty", table.Column("e", target));
        var error = Watch("interval_error", table.Column("r", target));
        var scalar = Sql.Coalesce(Sql.Case().When(Watch("interval_pick", flag).Eq(Sql.One()), a).End(), b);
        var fixedObject = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), scalar),
            Sql.JsonEntry(Sql.Literal("other"), Sql.Literal("12 days"))).NullOnNull();
        var integers = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), scalar),
            Sql.JsonEntry(Sql.Literal("array"), Sql.JsonArray(a, b).NullOnNull())).NullOnNull();
        var fixedArray = Sql.JsonArray(scalar, Sql.Literal("2 days")).NullOnNull();
        var cases = new[] { ("object", fixedObject, Sql.Literal("$.v"), false),
            ("array", fixedArray, Sql.Literal("$[0]"), false), ("bound", integers, Sql.Value(selector), true),
            ("column", integers, row, true) };
        foreach (var (kind, doc, path, dynamicPath) in cases)
        {
            var query = Sql.JsonQuery(doc, path).Returning(target);
            foreach (var (mode, field) in new[] { ("value", Sql.JsonValue(doc, path).Returning(target)),
                ("query", query), ("wrapped", query.WithUnconditionalWrapper()), ("conditional", query.WithConditionalWrapper()) })
            {
                // A selectable whole object need not be a single integer interval.
                if (dynamicPath && mode != "value") Reject(field);
                else Write($"sqlite-constructed-interval-{kind}-{mode}", field);
            }
        }
        var optionalLeft = Sql.Case().When(a.IsNull(), Sql.JsonArray()).Else(Sql.JsonArray(a).NullOnNull());
        var selectedArray = Sql.Case(Watch("interval_pick", flag)).When(Sql.One(), optionalLeft).Else(Sql.JsonArray());
        var nestedArrays = Sql.JsonArray(selectedArray, Sql.JsonArray(), Sql.JsonArray(b).NullOnNull());
        foreach (var (kind, path) in new[] { ("root", Sql.Literal("$")), ("all", Sql.Literal("$[*]")),
            ("range", Sql.Literal("$[0 to 2]")), ("strict", Sql.Literal("strict $[3]")),
            ("bound", Sql.Value(selector)), ("column", row) })
        {
            var query = Sql.JsonQuery(nestedArrays, path).Returning(target);
            foreach (var (mode, field) in new[] { ("query", query), ("wrapped", query.WithUnconditionalWrapper()),
                ("conditional", query.WithConditionalWrapper()) })
                Write($"sqlite-interval-array-{kind}-{mode}", field);
        }

        var converted = new Field<long?>(SqlTypes.NullableInt64, ((ParameterNode)a.Node) with
            { ConversionId = "fixture.custom-wire" }, ParameterValues.Empty);
        foreach (var unsafeField in new[] {
            Sql.JsonValue(Sql.JsonArray(converted), Sql.Literal("$[0]")),
            Sql.JsonValue(Sql.JsonArray(table.Column("untrusted", SqlTypes.NullableInt64)), Sql.Literal("$[0]")),
            Sql.JsonValue(fixedObject, Sql.Value(selector)), Sql.JsonQuery(fixedObject, Sql.Literal("$"))
        })
            Reject(unsafeField.Returning(target));

        void Reject(Field<TimeSpan?> field)
        {
            try { new TestWriter(profile).Render(field.DefaultOnEmpty(empty).DefaultOnError(error).Node); }
            catch (KordaOrmException ex) when (ex.Operation == "document.sqlite.json-path.returning") { return; }
            throw new InvalidOperationException("The selected SQL value did not prove an elapsed conversion.");
        }

        void Write(string name, Field<TimeSpan?> field)
        {
            var slots = new List<string>();
            var writer = new TestWriter(profile, p => slots.Add(p.Slot == left.Id ? "a" :
                p.Slot == right.Id ? "b" : p.Slot == selector.Id ? "path" : throw new InvalidOperationException("Unexpected interval slot.")));
            var result = field.DefaultOnEmpty(empty).DefaultOnError(error);
            var prefix = Path.Combine(directory, name);
            File.WriteAllText(prefix + ".sql", "SELECT " + writer.Render(result.Node) + " AS n FROM interval_source");
            File.WriteAllText(prefix + ".slots", string.Join(",", slots));
        }

        Field<T> Watch<T>(string name, Field<T> value) => Sql.Function(new SqlFunctionSignature<T>(
            Sql.Name(name), value.Type, "fixture.tick", RoutineVolatility.Volatile, value.TypeDescriptor), value);
    }
}
