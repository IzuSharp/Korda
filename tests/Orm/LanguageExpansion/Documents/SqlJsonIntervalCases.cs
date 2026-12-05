using Korda.Orm;

internal static class SqlJsonIntervalCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        (string Name, string Json)[] cases = [
            ("fraction", "1.123456"), ("negative", "-12.500000"), ("clock", "\"-25:03:04.123456\""),
            ("mixed", "\"-1 day +02:03:04.555555\""), ("days", "\"1 day -00:00:00.500000\""),
            ("day-only", "\"-10000000 days\""), ("edge", "922337203685.477580"), ("above-clr", "922337203685.477581"),
            ("iso-plus", "\"PT+1S\""),
            ("iso-day", "\"P1DT2H3M4.123456S\""), ("iso-signed", "\"P-1DT2H-3M-4.555555S\""),
            ("iso-week", "\"P2W\""), ("iso-frac", "\"PT-0.500001S\""),
            ("single", "[[12]]"), ("null", "null"), ("boolean", "true"), ("missing", ""), ("strict-missing", "")
        ];
        foreach (var (name, json) in cases)
        foreach (int digits in Enumerable.Range(0, 7))
        {
            var doc = Sql.Literal(Sql.Json(json.Length == 0 ? "{}" : "{\"v\":" + json + "}"));
            var path = Sql.Literal(name == "strict-missing" ? "strict $.v" : "$.v");
            var type = SqlTypes.NullableDayToSecond;
            var target = SqlTypes.Define(type.Descriptor with { Facets = type.Descriptor.Facets with { Precision = digits } }, type);
            var empty = Sql.Param("empty", target);
            var error = Sql.Param("error", target);
            foreach (var (mode, field) in new[] {
                ("value", Sql.JsonValue(doc, path)), ("query", Sql.JsonQuery(doc, path)),
                ("conditional", Sql.JsonQuery(doc, path).WithConditionalWrapper()),
                ("wrapped", Sql.JsonQuery(doc, path).WithUnconditionalWrapper())
            })
            {
                var result = field.Returning(target);
                var choice = result.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                var slots = new List<SlotId>();
                string sql = new TestWriter(profile, p => slots.Add(p.Slot)).Render(choice.Node);
                if (!slots.SequenceEqual([empty.Id, error.Id]))
                    throw new InvalidOperationException("Interval fallback parameter order changed.");
                File.WriteAllText(Path.Combine(directory, $"{family}-interval-{name}-{digits}-{mode}.sql"), "SELECT " + sql + " AS n");
            }
        }

        if (family == DatabaseFamily.Sqlite)
            WriteBound(directory, profile with { Rules = new MySqlDocumentPathCases.ColumnRules() });

        foreach (string json in new[] { "\"1 month\"", "\"-1 day 02:03:04\"", "\"-0 day 02:03:04\"" })
        {
            var result = Sql.JsonValue(Sql.Literal(Sql.Json(json)), Sql.Literal("$")).Returning(SqlTypes.NullableDayToSecond);
            try { new TestWriter(profile).Render(result.NullOnError().Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { continue; }
            throw new InvalidOperationException("An interval outside the proven wire or input domain was admitted.");
        }
    }

    private static void WriteBound(string directory, SqlProfile profile)
    {
        var document = Sql.Param("elapsed_document", Sql.NullableJsonType);
        var selector = Sql.Param("elapsed_path", SqlTypes.Text);
        foreach (int digits in Enumerable.Range(0, 7))
        {
            var target = SqlTypes.Define(SqlTypes.NullableDayToSecond.Descriptor with { Facets = new(Precision: digits) },
                SqlTypes.NullableDayToSecond);
            var empty = Sql.Param("empty", target);
            var error = Sql.Param("error", target);
            foreach (var (kind, path) in new[] { ("fixed", Sql.Literal("$.v")), ("strict", Sql.Literal("strict $.v")),
                ("bound", Sql.Value(selector)) })
            {
                var doc = Sql.Value(document);
                foreach (var (mode, receiver) in new[] {
                    ("value", Sql.JsonValue(doc, path)), ("query", Sql.JsonQuery(doc, path)),
                    ("conditional", Sql.JsonQuery(doc, path).WithConditionalWrapper()),
                    ("wrapped", Sql.JsonQuery(doc, path).WithUnconditionalWrapper())
                })
                {
                    var field = receiver.Returning(target).DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                    var template = SqlRenderer.Render(Sql.Select(field.As("n")), profile);
                    var slots = template.Parameters.Select(parameter => parameter.Slot).ToArray();
                    SlotId[] expected = kind == "bound" ? [document.Id, selector.Id, empty.Id, error.Id] : [document.Id, empty.Id, error.Id];
                    if (!slots.SequenceEqual(expected) || template.Parameters[0].Constraint != ParameterValueConstraint.SqliteJsonTemporalMember)
                        throw new InvalidOperationException("The frozen document or selector lost its interval bind constraint.");
                    File.WriteAllText(Path.Combine(directory, $"Sqlite-bound-interval-{kind}-{digits}-{mode}.sql"), template.Sql);
                }
            }
        }
    }
}
