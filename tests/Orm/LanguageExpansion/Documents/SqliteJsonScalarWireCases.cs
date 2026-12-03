using Korda.Orm;

internal static class SqliteJsonScalarWireCases
{
    internal static void Run(string directory)
    {
        var writer = new TestWriter(ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite));
        var rows = Table.Define(Sql.Name("wire_inputs"));
        var input = rows.Column("d", Sql.NullableJsonType);
        string[] paths = ["$", "$.v", "strict $.v", "$.v[*]", "strict $.v[*]", "$[*].v", "$.*"];
        for (int i = 0; i < paths.Length; i++)
        {
            var path = Sql.Literal(paths[i]);
            var value = Sql.JsonValue(input, path);
            Save("bytes", SqlTypes.NullableBinary);
            foreach (int length in new[] { 1, 2, 7, 96 }) Save("chars" + length, SqlTypes.NullableText.Length(length));
            void Save<T>(string target, SqlType<T> type)
            {
                var selected = value.Returning(type);
                var root = Path.Combine(directory, "sqlite-wire-" + target + "-" + i);
                File.WriteAllText(root + ".sql", writer.Render(selected.DefaultOnEmpty(rows.Column("e", type))
                    .DefaultOnError(rows.Column("r", type)).Node));
                File.WriteAllText(root + ".path", paths[i]);
                if (i == 1)
                    File.WriteAllText(root + ".error", writer.Render(selected.ErrorOnError().ErrorOnEmpty().Node));
                if (i > 3) return;
                var query = Sql.JsonQuery(input, path).Returning(type);
                foreach (var (label, wrapped) in new[] { ("plain", query), ("conditional", query.WithConditionalWrapper()),
                    ("array", query.WithUnconditionalWrapper()) })
                {
                    var file = Path.Combine(directory, $"sqlite-querywire-{target}-{i}-{label}");
                    File.WriteAllText(file + ".sql", writer.Render(wrapped.DefaultOnEmpty(rows.Column("e", type))
                        .DefaultOnError(rows.Column("r", type)).Node));
                    File.WriteAllText(file + ".path", paths[i]);
                }
                if (i == 1)
                {
                    var emptyContainers = query.WithJsonOnEmpty(JsonPathOutcome.EmptyArray).WithJsonOnError(JsonPathOutcome.EmptyObject);
                    File.WriteAllText(Path.Combine(directory, "sqlite-querywire-" + target + ".outcome"),
                        writer.Render(emptyContainers.Node));
                }
            }
        }
    }
}
