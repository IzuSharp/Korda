using Korda.Orm;

internal static class MySqlJsonCharacterCases
{
    internal static void Write(string directory, DatabaseFamily family, SqlProfile profile)
    {
        var document = Sql.Param("document", Sql.NullableJsonType);
        var path = Sql.Param("path", SqlTypes.Text);
        foreach (int width in new[] { 1, 2, 3, 8 })
        foreach (bool bound in new[] { false, true })
        {
            var empty = Sql.Param("empty", SqlTypes.NullableText.Length(width));
            var invalid = Sql.Param("invalid", SqlTypes.NullableText.Length(width));
            var selector = bound ? Sql.Value(path) : Sql.Literal("$.s");
            var value = Sql.JsonValue(Sql.Value(document), selector).Returning(SqlTypes.NullableText.Length(width));
            var cases = new (string Name, Field<string?> Value)[] {
                ("null", value.NullOnEmpty().NullOnError()),
                ("value", value.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(invalid))),
                ("raise", value.ErrorOnEmpty().ErrorOnError())
            };
            foreach (var (policy, expression) in cases)
            {
                var arguments = new List<string>();
                var writer = new TestWriter(profile, parameter => arguments.Add(parameter.Slot == document.Id ? "doc" :
                    parameter.Slot == path.Id ? "path" : parameter.Slot == empty.Id ? "missing" :
                    parameter.Slot == invalid.Id ? "invalid" : throw new InvalidOperationException("Unexpected character input.")));
                string sql = writer.Render(expression.Node);
                if (arguments.Count(a => a == "doc") != 1 || arguments.Count(a => a == "path") != (bound ? 1 : 0))
                    throw new InvalidOperationException("A JSON document or path was evaluated more than once.");
                string file = Path.Combine(directory, $"{family}-varchar-{width}-{(bound ? "bound" : "fixed")}-{policy}");
                File.WriteAllText(file + ".sql", "SELECT HEX(" + sql + ")");
                File.WriteAllText(file + ".arguments", string.Join(',', arguments.Select(name => "@" + name)));
            }
        }
    }
}
