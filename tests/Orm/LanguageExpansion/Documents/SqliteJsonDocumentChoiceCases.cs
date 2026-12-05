using Korda.Orm;

internal static class SqliteJsonDocumentChoiceCases
{
    internal static void Run(string directory)
    {
        SqliteJsonLiteralResultCases.Run(directory);
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var table = Table.Define(Sql.Name("choice_docs"));
        var left = Watch("choice_a", table.Column("a", Sql.NullableJsonType));
        var right = Watch("choice_b", table.Column("b", Sql.NullableJsonType));
        var flag = table.Column("pick", SqlTypes.Int32);
        var searched = Sql.Case().When(flag.Eq(Sql.Literal(1)), left).Else(right);
        var simple = Sql.Case(flag, Sql.NullableJsonType).When(Sql.Literal(1), left).Else(right);
        foreach (var (label, source) in new[] {
            ("coalesce", Sql.Coalesce(left, right)), ("searched", searched), ("simple", simple),
            ("nested", Sql.Coalesce(searched, right)) })
        {
            var query = Sql.JsonQuery(source, Sql.Literal("$.n"));
            Write(label + "-double", query.Returning(SqlTypes.NullableFloat64).NullOnError());
            Write(label + "-single", query.Returning(SqlTypes.NullableFloat32).NullOnError());
            var selected = Sql.JsonValue(source, Sql.Literal("$.n"));
            Write(label + "-stored-single", selected.Returning(SqlTypes.NullableFloat32).NullOnError());
            Write(label + "-stored-double", selected.Returning(SqlTypes.NullableFloat64).NullOnError());
            Write(label + "-integer-value", selected.Returning(SqlTypes.NullableDecimalInteger).NullOnError());
            Write(label + "-integer-query", query.Returning(SqlTypes.NullableDecimalInteger).NullOnError());
            foreach (var (kind, path) in new[] { ("filter", "$.n ? (@.type() == \"number\")"), ("absolute", "$.n.abs()") })
            {
                var value = Sql.JsonValue(source, Sql.Literal(path));
                Write(label + "-" + kind + "-single", value.Returning(SqlTypes.NullableFloat32)
                    .DefaultOnEmpty(Sql.Literal((float?)19, SqlTypes.NullableFloat32)).DefaultOnError(Sql.Literal((float?)-17, SqlTypes.NullableFloat32)));
                Write(label + "-" + kind + "-double", value.Returning(SqlTypes.NullableFloat64)
                    .DefaultOnEmpty(Sql.Literal((double?)19, SqlTypes.NullableFloat64)).DefaultOnError(Sql.Literal((double?)-17, SqlTypes.NullableFloat64)));
            }
        }

        var parameter = Sql.Value(Sql.Param("doc", Sql.NullableJsonType));
        var unstable = Sql.Coalesce(Watch("choice_a", parameter), parameter);
        var unfiltered = Sql.Literal("$.n");
        Reject(Sql.JsonQuery(unstable, unfiltered).Returning(SqlTypes.NullableFloat64), "evaluation");
        var reformatted = Sql.Coalesce(parameter, Sql.JsonArray(Sql.Literal(1.0000000000000002)).Nullable());
        Reject(Sql.JsonQuery(reformatted, unfiltered).Returning(SqlTypes.NullableFloat64), "floating-domain");
        // An uncorrelated volatile choice cannot run once per issuing row.
        // A type() step changes the selected item after a number filter.
        var choice = Sql.Coalesce(parameter, parameter);
        var custom = new Field<JsonText?>(Sql.NullableJsonType, ((ParameterNode)parameter.Node) with
            { ConversionId = "fixture.custom-json-storage" }, ParameterValues.Empty);
        Reject(Sql.JsonValue(Sql.Coalesce(parameter, custom), unfiltered).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Reject(Sql.JsonQuery(Sql.Coalesce(parameter, custom), unfiltered).Returning(SqlTypes.NullableDecimalInteger), "integer-domain");
        Reject(Sql.JsonValue(unstable, unfiltered).Returning(SqlTypes.NullableFloat64), "evaluation");
        Reject(Sql.JsonQuery(unstable, unfiltered).Returning(SqlTypes.NullableDecimalInteger), "evaluation");
        Reject(Sql.JsonValue(reformatted, unfiltered).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Reject(Sql.JsonValue(choice, Sql.Literal("$.n ? (@.type() == \"number\").type()"))
            .Returning(SqlTypes.NullableFloat32), "floating-domain");

        var a = Sql.Value(Sql.Param("a", SqlTypes.NullableInt64));
        var b = Sql.Value(Sql.Param("b", SqlTypes.NullableInt64));
        var pickRoutine = new SqlFunctionSignature<int>(Sql.Name("watch_pick"), SqlTypes.Int32, "fixture.tick",
            RoutineVolatility.Volatile, SqlTypes.Int32.Descriptor);
        Field<JsonText> Numbers(Field<int> pick) => Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"),
            Sql.JsonArray(Sql.Coalesce(Sql.Case().When(pick.Eq(Sql.One()), a).End(), b)).NullOnNull()));
        var numbers = Numbers(Sql.Function(pickRoutine, flag));
        var bound = Sql.Value(Sql.Param("lookup", SqlTypes.Text));
        var row = table.Column("path", SqlTypes.Text);
        var nested = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), Sql.JsonArray(Sql.Case(flag).When(Sql.One(), a).Else(b)).NullOnNull()),
            Sql.JsonEntry(Sql.Literal("other"), Sql.Literal("NaN")));
        foreach (var (label, source, pathValue) in new[] { ("literal", numbers, Sql.Literal("$.v[0]")),
            ("bound", numbers, bound), ("row", numbers, row), ("mixed", nested, Sql.Literal("$.v[0]")) })
        foreach (var (receiver, projection) in new[] { ("value", Sql.JsonValue(source, pathValue)), ("query", Sql.JsonQuery(source, pathValue)) })
        {
            void EmitNumber<T>(string width, Field<T> output)
            {
                var captures = new List<ParameterNode>();
                var sql = new TestWriter(profile, captures.Add).Render(output.Node);
                if (captures.Count != (label == "bound" ? 3 : 2) || captures[0] != a.Node || captures[1] != b.Node)
                    throw new InvalidOperationException("An integral floating document changed capture order.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-integral-float-{label}-{receiver}-{width}.sql"),
                    "SELECT " + sql + " FROM choice_docs ORDER BY id");
            }
            EmitNumber("single", projection.Returning(SqlTypes.NullableFloat32).DefaultOnEmpty(Sql.Literal((float?)19, SqlTypes.NullableFloat32))
                .DefaultOnError(Sql.Literal((float?)-17, SqlTypes.NullableFloat32)));
            EmitNumber("double", projection.Returning(SqlTypes.NullableFloat64).DefaultOnEmpty(Sql.Literal((double?)19, SqlTypes.NullableFloat64))
                .DefaultOnError(Sql.Literal((double?)-17, SqlTypes.NullableFloat64)));
        }
        var numericSequence = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.JsonArray(a, b).NullOnNull()));
        foreach (var (key, path) in new[] { ("wildcard", "$.n[*]"), ("range", "$.n[0 to 1]"), ("positive", "$.n[*] ? (@ > 0)"),
            ("numeric", "$.n[*] ? (@.type() == \"number\")"), ("strict", "strict $.missing[*]"), ("empty", "$.n[1 to 0]"),
            ("null", "$.n[*] ? (@ == null)") })
        foreach (var (receiver, field) in new[] { ("value", Sql.JsonValue(numericSequence, Sql.Literal(path))),
            ("query", Sql.JsonQuery(numericSequence, Sql.Literal(path))) })
        {
            void EmitSequence<T>(string name, Field<T> result)
            {
                var slots = new List<ParameterNode>();
                string text = new TestWriter(profile, slots.Add).Render(result.Node);
                if (slots.Count != 2 || slots[0] != a.Node || slots[1] != b.Node)
                    throw new InvalidOperationException("Changed floating sequence capture order.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-float-sequence-{key}-{receiver}-{name}.sql"), "SELECT " + text);
            }
            EmitSequence("single", field.Returning(SqlTypes.NullableFloat32).DefaultOnEmpty(Sql.Literal((float?)19, SqlTypes.NullableFloat32))
                .DefaultOnError(Sql.Literal((float?)-17, SqlTypes.NullableFloat32)));
            EmitSequence("double", field.Returning(SqlTypes.NullableFloat64).DefaultOnEmpty(Sql.Literal((double?)19, SqlTypes.NullableFloat64))
                .DefaultOnError(Sql.Literal((double?)-17, SqlTypes.NullableFloat64)));
        }

        Reject(Sql.JsonValue(nested, bound).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Reject(Sql.JsonQuery(Numbers(Sql.Function(pickRoutine, Sql.One())), bound).Returning(SqlTypes.NullableFloat32), "evaluation");
        Reject(Sql.JsonValue(numbers, Sql.Literal("$.v[0].string()")).Returning(SqlTypes.NullableFloat64), "floating-domain");
        Reject(Sql.JsonValue(Sql.JsonArray(Sql.Value(Sql.Param("binary64", SqlTypes.Float64))), bound).Returning(SqlTypes.NullableFloat64),
            "floating-domain");

        void Reject<T>(Field<T> field, string reason)
        {
            var rejecting = new TestWriter(profile, _ => throw new InvalidOperationException("Visited a rejected stored choice"));
            try { rejecting.Render(field.Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.sqlite.json-path." + reason) { return; }
            throw new InvalidOperationException("Expected a SQLite stored choice rejection: " + reason);
        }

        static Field<JsonText?> Watch(string name, Field<JsonText?> field) =>
            Sql.Function(new SqlFunctionSignature<JsonText?>(Sql.Name(name), Sql.NullableJsonType, "fixture.tick",
                RoutineVolatility.Volatile, Sql.NullableJsonType.Descriptor), field);

        void Write<T>(string label, Field<T> field)
        {
            var expression = new TestWriter(profile, _ => throw new InvalidOperationException("Unexpected choice parameter")).Render(field.Node);
            File.WriteAllText(Path.Combine(directory, "sqlite-choice-" + label + ".sql"),
                "SELECT " + expression + " FROM choice_docs ORDER BY id");
        }
    }
}
