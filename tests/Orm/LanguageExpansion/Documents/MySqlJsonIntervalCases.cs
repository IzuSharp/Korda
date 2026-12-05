using Korda.Orm;

internal static class MySqlJsonIntervalCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        (string Name, string Json)[] cases = [
            ("fraction", "1.123456"), ("negative", "-12.500000"), ("clock", "\"-25:03:04.123456\""),
            ("mixed", "\"-1 day +02:03:04.555555\""), ("days", "\"1 day -00:00:00.500000\""),
            ("day-only", "\"-10000000 days\""), ("edge", "922337203685.477580"), ("above-clr", "922337203685.477581"),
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
                var choice = digits == 6 ? result.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error)) :
                    result.NullOnEmpty().NullOnError();
                var slots = new List<SlotId>();
                string sql = new TestWriter(profile, p => slots.Add(p.Slot)).Render(choice.Node);
                if (digits == 6 ? !slots.SequenceEqual([empty.Id, error.Id]) : slots.Count != 0)
                    throw new InvalidOperationException("Interval fallback parameter order changed.");
                File.WriteAllText(Path.Combine(directory, $"{family}-interval-{name}-{digits}-{mode}.sql"), "SELECT " + sql + " AS n");
            }
        }

        foreach (string json in new[] { "\"1 month\"", "\"-1 day 02:03:04\"", "\"-0 day 02:03:04\"" })
        {
            var result = Sql.JsonValue(Sql.Literal(Sql.Json(json)), Sql.Literal("$")).Returning(SqlTypes.NullableDayToSecond);
            try { new TestWriter(profile).Render(result.NullOnError().Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { continue; }
            throw new InvalidOperationException("An interval outside the proven wire or input domain was admitted.");
        }
    }
}
