using Korda.Orm;

internal static class PostgresJsonValueCases
{
    internal static void Run(string directory)
    {
        var writer = new TestWriter(ExpansionFixtureProfiles.For(DatabaseFamily.PostgreSql));
        var rows = Table.Define(Sql.Name("source_rows"));
        var empty = rows.Column("e", SqlTypes.NullableText);
        var error = rows.Column("r", SqlTypes.NullableText);
        string[] paths = ["$.n", "strict $.n", "$.n[*]", "strict $.n[*]", "$[*].n", "$ ? (@.x == 1)", "$.*",
            "$.n.date()", "$.n.datetime()", "$.n.double()", "$.n.string()", "$.n.boolean()", "$.n.integer()", "$.n.timestamp_tz()", "$.n.type()"];
        for (int i = 0; i < paths.Length; i++)
        {
            var path = Sql.Literal(paths[i]);
            var text = Sql.JsonValue(rows.Column("d", Sql.NullableJsonType), path).Returning(SqlTypes.NullableText);
            var binary = Sql.JsonbValue(rows.Column("d", Sql.NullableJsonbType), path).Returning(SqlTypes.NullableText);
            Save("json-" + i, text.DefaultOnEmpty(empty).DefaultOnError(error));
            Save("jsonb-" + i, binary.DefaultOnEmpty(empty).DefaultOnError(error));
            if (i == 0) Save("calls", text.DefaultOnEmpty(Observe("empty_tick", empty)).DefaultOnError(Observe("error_tick", error)));
        }

        Field<string?> Observe(string name, Field<string?> value) =>
            Sql.Function(new SqlFunctionSignature<string?>(Sql.Name("pg_temp", name), SqlTypes.NullableText,
                "fixture.tick", RoutineVolatility.Volatile, SqlTypes.NullableText.Descriptor), value);
        void Save(string name, Field<string?> field) =>
            File.WriteAllText(Path.Combine(directory, "postgres-correlated-" + name + ".sql"), writer.Render(field.Node));
    }
}
