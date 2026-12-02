using Korda.Orm;

internal static class SqliteJsonColumnPathCases
{
    internal static void Run(string directory)
    {
        var writer = new TestWriter(ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite));
        var table = Table.Define(Sql.Name("path_rows"));
        var document = table.Column("doc", Sql.NullableJsonType);
        var path = table.Column("p", SqlTypes.Text);
        var value = Sql.JsonValue(document, path);
        File.WriteAllText(Path.Combine(directory, "sqlite-path-column-width.sql"),
            writer.Render(value.Returning(SqlTypes.NullableText.Length(2)).DefaultOnError(Sql.Literal("no", SqlTypes.NullableText.Length(2))).Node));
        File.WriteAllText(Path.Combine(directory, "sqlite-path-column-binary.sql"),
            writer.Render(value.Returning(SqlTypes.NullableBinary).Node));
        foreach (bool query in new[] { false, true })
        {
            var receiver = query ? Sql.JsonQuery(document, path) : Sql.JsonValue(document, path);
            var empty = table.Column("empty_value", Sql.NullableJsonType);
            var error = table.Column("error_value", Sql.NullableJsonType);
            var name = Path.Combine(directory, query ? "sqlite-column-query" : "sqlite-column-value");
            foreach (var (suffix, result) in new[] {
                ("null-empty", receiver.NullOnEmpty()), ("error-empty", receiver.ErrorOnEmpty()),
                ("default-empty", query ? receiver.DefaultOnEmpty(empty) : receiver.Default(empty).OnEmpty()),
                ("null-error", receiver.NullOnError()), ("error-error", receiver.ErrorOnError()),
                ("default-error", query ? receiver.DefaultOnError(error) : receiver.Default(error).OnError()),
                ("returning", receiver.Returning(Sql.NullableJsonType)),
                ("paired", receiver.DefaultOnEmpty(empty).DefaultOnError(error)) })
                File.WriteAllText(name + "-" + suffix + ".sql", writer.Render(result.Node));
            if (query)
                File.WriteAllText(name + "-wrapper.sql", writer.Render(receiver.WithUnconditionalWrapper()
                    .DefaultOnEmpty(empty).DefaultOnError(error).Node));
        }
    }
}
