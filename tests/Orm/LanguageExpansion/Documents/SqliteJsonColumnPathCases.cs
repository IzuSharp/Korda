using Korda.Orm;

internal static class SqliteJsonColumnPathCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var writer = new TestWriter(profile);
        var capabilities = ExpansionCatalog.Describe(profile);
        var table = Table.Define(Sql.Name("path_rows"));
        var document = table.Column("doc", Sql.NullableJsonType);
        var path = table.Column("p", SqlTypes.Text);
        var value = Sql.JsonValue(document, path);
        File.WriteAllText(Path.Combine(directory, "sqlite-path-column-width.sql"),
            writer.Render(value.Returning(SqlTypes.NullableText.Length(2)).DefaultOnError(Sql.Literal("no", SqlTypes.NullableText.Length(2))).Node));
        File.WriteAllText(Path.Combine(directory, "sqlite-path-column-binary.sql"),
            writer.Render(value.Returning(SqlTypes.NullableBinary).Node));
        WriteInputType("smallint", SqlTypes.NullableInt16);
        WriteInputType("integer", SqlTypes.NullableInt32);
        WriteInputType("bigint", SqlTypes.NullableInt64);
        WriteInputType("int8", SqlTypes.NullableInt8);
        WriteInputType("uint8", SqlTypes.NullableUInt8);
        WriteInputType("uint16", SqlTypes.NullableUInt16);
        WriteInputType("uint32", SqlTypes.NullableUInt32);
        WriteInputType("boolean", SqlTypes.NullableBoolean);
        WriteInputType("uuid", SqlTypes.NullableUuid);
        WriteInputType("text", SqlTypes.NullableText);
        WriteInputType("varchar", SqlTypes.NullableText.Length(2));
        WriteInputType("binary", SqlTypes.NullableBinary);
        WriteInputType("json", Sql.NullableJsonType);

        void WriteInputType<T>(string kind, SqlType<T> type)
        {
            foreach (var (receiver, field) in new[] { ("value", value.Returning(type)),
                ("query", Sql.JsonQuery(document, path).Returning(type)) })
                File.WriteAllText(Path.Combine(directory, $"sqlite-path-input-{receiver}-{kind}.sql"),
                    "SELECT " + writer.Render(field.NullOnEmpty().NullOnError().Node) + " AS v FROM path_rows");
        }
        foreach (bool query in new[] { false, true })
        {
            string receiverId = query ? "json-query" : "json-value";
            foreach (var operation in new[] { receiverId, "null-on-empty", "error-on-empty", "default-on-empty",
                "null-on-error", "error-on-error", "default-on-error", "returning" })
            {
                var id = "document." + operation;
                if (capabilities.Require(id, $"sqlite.{receiverId}.column-member-index.nullable-json").State != SqlCapabilityState.Emulated)
                    throw new InvalidOperationException("Missing SQLite column path capability for " + id);
                if (!query)
                    foreach (string target in new[] { "nullable-bounded-text", "nullable-binary" })
                        if (capabilities.Require(id, "sqlite.json-value.single-target." + target).State != SqlCapabilityState.Emulated)
                            throw new InvalidOperationException($"Missing SQLite {target} capability for {id}");
            }
            var tick = Sql.Function(new SqlFunctionSignature<string>(Sql.Name("tick_path"), SqlTypes.Text, "fixture.tick",
                RoutineVolatility.Volatile, SqlTypes.Text.Descriptor), path);
            foreach (var (pathKind, expression) in new[] {
                ("concat", Sql.Concat(path, Sql.Literal("", SqlTypes.Text))),
                ("coalesce", Sql.Coalesce(path, Sql.Literal("$", SqlTypes.Text))),
                ("tick", Sql.Concat(tick, Sql.Literal("", SqlTypes.Text))) })
            {
                var computed = query ? Sql.JsonQuery(document, expression) : Sql.JsonValue(document, expression);
                var result = computed.DefaultOnEmpty(table.Column("empty_value", Sql.NullableJsonType))
                    .DefaultOnError(table.Column("error_value", Sql.NullableJsonType));
                File.WriteAllText(Path.Combine(directory, $"sqlite-computed-{receiverId}-{pathKind}.sql"), writer.Render(result.Node));
            }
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
