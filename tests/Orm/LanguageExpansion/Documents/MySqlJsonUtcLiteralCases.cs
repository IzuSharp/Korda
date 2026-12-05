using Korda.Orm;

internal static class MySqlJsonUtcLiteralCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        string[] labels = ["offset", "old-tie", "new-tie", "array", "json-null", "missing", "strict", "minimum", "maximum"];
        string[] inputs = ["""{"v":"2000-01-01T00:00:00.123456+05:45"}""",
            """{"v":"1999-12-31T23:59:59.999500Z"}""", """{"v":"2000-01-01T00:00:00.000500Z"}""",
            """{"v":[["2000-01-01T00:00:00.123456+05:45"]]}""", """{"v":null}""", "{}", "{}",
            """{"v":"1970-01-01T05:45:01+05:45"}""", """{"v":"2038-01-18T22:14:07.499999-05"}"""];
        for (int i = 0; i < labels.Length; i++)
        {
            var doc = Sql.Literal(Sql.Json(inputs[i]));
            var path = Sql.Literal(labels[i] == "strict" ? "strict $.v" : "$.v");
            var target = SqlTypes.NullableTimestampTz.Precision(labels[i] is "old-tie" or "new-tie" ? 3 : 6);
            var empty = Sql.Param("absent", target);
            var error = Sql.Param("invalid", target);
            foreach (var (label, field) in new[] { ("value", Sql.JsonValue(doc, path)), ("query", Sql.JsonQuery(doc, path)),
                         ("conditional", Sql.JsonQuery(doc, path).WithConditionalWrapper()),
                         ("array", Sql.JsonQuery(doc, path).WithUnconditionalWrapper()) })
            {
                var result = field.Returning(target).DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                var bindings = new List<SlotId>();
                string sql = new TestWriter(profile, p => bindings.Add(p.Slot)).Render(result.Node);
                if (!bindings.SequenceEqual([empty.Id, error.Id])) throw new InvalidOperationException("UTC fallback slots changed order.");
                File.WriteAllText(Path.Combine(directory, $"{family}-utc-literal-{labels[i]}-{label}.sql"), "SELECT " + sql + " AS n");
            }
        }

        foreach (var token in new[] { "now", "2000-01-01T00:00:00", "04/05/2001 06:07:08+00", "epoch", "infinity",
                     "1970-01-01T00:00:00.999999Z", "2038-01-19T03:14:07.500000Z" })
        {
            var document = Sql.Literal(Sql.Json("\"" + token + "\""));
            foreach (var field in new[] { Sql.JsonValue(document, Sql.Literal("$")), Sql.JsonQuery(document, Sql.Literal("$")) })
            {
                try { new TestWriter(profile).Render(field.Returning(SqlTypes.NullableTimestampTz).Node); }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001") { continue; }
                throw new InvalidOperationException("Admitted unproved UTC input " + token);
            }
        }
    }
}
