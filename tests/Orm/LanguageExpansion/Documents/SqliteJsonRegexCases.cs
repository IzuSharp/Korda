using Korda.Orm;

internal static class SqliteJsonRegexCases
{
    internal static void Run(string directory)
    {
        var writer = new TestWriter(ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite));
        var doc = Table.Define(Sql.Name("input_docs")).Column("d", Sql.NullableJsonType);
        int index = 0;
        foreach (var source in new[] { "$[*]", "strict $[*]", "$.items[*]", "strict $.items[*]" })
        foreach (var field in new[] { "@", "@.n" })
        foreach (var pattern in new[] { "\"^a\"", "\"a$\"", "\"^a$\"", "\"\"", "\"^$\"", "\"ø😀\"",
            "\"^.$\" flag \"q\"", "\"a%_*\" flag \"q\"" })
        foreach (var predicate in new[] { "{0}", "!({0})", "({0}) is unknown", "!(({0}) is unknown)" })
        {
            string path = source + " ? (" + predicate.Replace("{0}", field + " like_regex " + pattern) + ")";
            var fieldResult = Sql.JsonQuery(doc, Sql.Literal(path)).Returning(Sql.NullableJsonType).WithUnconditionalWrapper()
                .WithJsonOnEmpty(JsonPathOutcome.EmptyArray).WithJsonOnError(JsonPathOutcome.EmptyObject);
            var name = Path.Combine(directory, "sqlite-regex-" + index++);
            File.WriteAllText(name + ".path", path);
            File.WriteAllText(name + ".sql", writer.Render(fieldResult.Node));
        }
        foreach (var pattern in new[] { "\"a.*b\"", "\"foo|bar\"", "\"x\" flag \"i\"", "\"[[:alpha:]]\"" })
        {
            var result = Sql.JsonValue(doc, Sql.Literal("$ ? (@ like_regex " + pattern + ")")).NullOnEmpty();
            try { writer.Render(result.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.sqlite.json-path.path") { continue; }
            throw new InvalidOperationException("Unproved SQL/JSON regex: " + pattern);
        }
    }
}
