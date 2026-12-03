using Korda.Orm;

internal static class MySqlJsonQueryCharacterCases
{
    internal static void Write(string directory, DatabaseFamily family, SqlProfile profile)
    {
        var document = Sql.Param("document", Sql.NullableJsonType);
        var path = Sql.Param("path", SqlTypes.Text);
        foreach (var width in new[] { 0, 1, 2, 4, 12, 80, 2048 })
        foreach (var wrapper in new[] { "without", "conditional", "unconditional" })
        foreach (var selector in new[] { "fixed", "array", "bound" })
        {
            var type = width == 0 ? SqlTypes.NullableText : SqlTypes.NullableText.Length(width);
            var missing = Sql.Param("empty", type);
            var invalid = Sql.Param("error", type);
            var selected = selector == "bound" ? Sql.Value(path) : Sql.Literal(selector == "array" ? "$.s[*]" : "$.s");
            var query = Sql.JsonQuery(Sql.Value(document), selected).Returning(type);
            var wrapped = wrapper switch
            {
                "without" => query.WithoutWrapper(),
                "conditional" => query.WithConditionalWrapper(),
                _ => query.WithUnconditionalWrapper()
            };
            var cases = new (string Name, Field<string?> Value)[]
            {
                ("null", wrapped.NullOnEmpty().NullOnError()),
                ("value", wrapped.DefaultOnEmpty(Sql.Value(missing)).DefaultOnError(Sql.Value(invalid))),
                ("raise", wrapped.ErrorOnEmpty().ErrorOnError()),
                ("containers", wrapped.WithJsonOnEmpty(JsonPathOutcome.EmptyArray).WithJsonOnError(JsonPathOutcome.EmptyObject))
            };
            foreach (var (policy, field) in cases)
            {
                var arguments = new List<string>();
                var writer = new TestWriter(profile, value => arguments.Add(value.Slot == document.Id ? "@doc" :
                    value.Slot == path.Id ? "@path" : value.Slot == missing.Id ? "@empty" :
                    value.Slot == invalid.Id ? "@invalid" : throw new InvalidOperationException("Unknown JSON_QUERY parameter.")));
                var sql = writer.Render(field.Node);
                if (arguments.Count(arg => arg == "@doc") != 1 || arguments.Count(arg => arg == "@path") != (selector == "bound" ? 1 : 0))
                    throw new InvalidOperationException("JSON_QUERY must read each supplied document and path once.");
                var file = Path.Combine(directory, $"{family}-varchar-query-{width}-{wrapper}-{selector}-{policy}");
                File.WriteAllText(file + ".sql", "SELECT HEX(" + sql + ")");
                File.WriteAllText(file + ".arguments", string.Join(',', arguments));
            }
        }
    }
}
