using Korda.Orm;

internal static class SqliteJsonStoredFloatCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var table = Table.Define(Sql.Name("stored_float"));
        var document = table.Column("d", Sql.NullableJsonType);
        foreach (var (kind, path) in new[] { ("fixed", Sql.Literal("$.n")),
            ("bound", Sql.Value(Sql.Param("path", SqlTypes.Text))), ("row", table.Column("p", SqlTypes.Text)) })
        {
            Emit("single", SqlTypes.NullableFloat32);
            Emit("double", SqlTypes.NullableFloat64);

            void Emit<T>(string size, SqlType<T> type)
            {
                var field = Sql.JsonValue(document, path).Returning(type)
                    .DefaultOnEmpty(table.Column("e", type)).DefaultOnError(table.Column("r", type));
                var slots = new List<ParameterNode>();
                var sql = new TestWriter(profile, slots.Add).Render(field.Node);
                if (slots.Count != (kind == "bound" ? 1 : 0)) throw new InvalidOperationException("Wrong floating selector capture count.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-stored-float-{kind}-{size}.sql"), "SELECT " + sql + " AS n FROM stored_float");
                if (kind != "bound")
                {
                    var query = Sql.JsonQuery(document, path).Returning(type).DefaultOnEmpty(table.Column("e", type))
                        .DefaultOnError(table.Column("r", type));
                    string serialized = new TestWriter(profile).Render(query.Node);
                    string queryKind = kind == "fixed" ? "query" : "row-query";
                    File.WriteAllText(Path.Combine(directory, $"sqlite-stored-float-{queryKind}-{size}.sql"),
                        "SELECT " + serialized + " AS n FROM stored_float");
                }
            }
        }
    }
}
