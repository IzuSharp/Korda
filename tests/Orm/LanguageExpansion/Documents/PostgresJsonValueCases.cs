using Korda.Orm;

internal static class PostgresJsonValueCases
{
    internal static void Run(string directory)
    {
        var writer = new TestWriter(ExpansionFixtureProfiles.For(DatabaseFamily.PostgreSql));
        var rows = Table.Define(Sql.Name("source_rows"));
        var empty = rows.Column("e", SqlTypes.NullableText);
        var error = rows.Column("r", SqlTypes.NullableText);
        var member = Sql.Literal("$.n");
        WriteDefaults("integer-range-int4range", AdvancedTypeCatalog.Int4Range.Type.AsNullable());
        WriteDefaults("integer-range-int8range", AdvancedTypeCatalog.Int8Range.Type.AsNullable());

        WriteArray("int4", SqlTypes.Int32);
        WriteArray("optional-int4", SqlTypes.NullableInt32);
        WriteArray("int8", SqlTypes.Int64);
        WriteArray("optional-int8", SqlTypes.NullableInt64);
        WriteArray("text", SqlTypes.NullableText);

        void WriteArray<T>(string name, SqlType<T> element) =>
            WriteDefaults("array-" + name, SqlTypes.Nullable(Sql.ArrayType(element).Type));

        void WriteDefaults<T>(string name, SqlType<T> type)
        {
            var source = rows.Column("d", Sql.NullableJsonType);
            var onEmpty = rows.Column("e", type);
            var onError = rows.Column("r", type);
            foreach (var (receiver, field) in new[] { ("value", Sql.JsonValue(source, member).Returning(type)),
                ("query", Sql.JsonQuery(source, member).Returning(type)) })
                File.WriteAllText(Path.Combine(directory, $"postgres-{name}-{receiver}.sql"),
                    writer.Render(field.DefaultOnEmpty(onEmpty).DefaultOnError(onError).Node));
        }

        var rowType = SqlTypes.NullableInt32;
        var errorEvent = Sql.Function(new SqlFunctionSignature<int?>(Sql.Name("pg_temp", "observed_default"), rowType,
            "fixture.tick", RoutineVolatility.Volatile, rowType.Descriptor), Sql.Literal((int?)-7, rowType));
        foreach (var (kind, field) in new[] {
            ("value", Sql.JsonValue(rows.Column("d", Sql.NullableJsonType), member)),
            ("query", Sql.JsonQuery(rows.Column("d", Sql.NullableJsonType), member)) })
        {
            Save("row-null-" + kind, field.Returning(rowType).DefaultOnEmpty(Sql.Literal((int?)3, rowType)).DefaultOnError(errorEvent));
            Save("row-null-column-" + kind, field.Returning(rowType).DefaultOnEmpty(rows.Column("e", rowType)).DefaultOnError(rows.Column("r", rowType)));
        }
        string[] paths = ["$.n", "strict $.n", "$.n[*]", "strict $.n[*]", "$[*].n", "$ ? (@.x == 1)", "$.*",
            "$.n.date()", "$.n.datetime()", "$.n.double()", "$.n.string()", "$.n.boolean()", "$.n.integer()", "$.n.timestamp_tz()", "$.n.type()"];
        for (int i = 0; i < paths.Length; i++)
        {
            var path = Sql.Literal(paths[i]);
            var text = Sql.JsonValue(rows.Column("d", Sql.NullableJsonType), path).Returning(SqlTypes.NullableText);
            var binary = Sql.JsonbValue(rows.Column("d", Sql.NullableJsonbType), path).Returning(SqlTypes.NullableText);
            Save("json-" + i, text.DefaultOnEmpty(empty).DefaultOnError(error));
            Save("jsonb-" + i, binary.DefaultOnEmpty(empty).DefaultOnError(error));
            var jsonQuery = Sql.JsonQuery(rows.Column("d", Sql.NullableJsonType), path);
            var jsonbQuery = Sql.JsonbQuery(rows.Column("d", Sql.NullableJsonbType), path);
            SaveQueries("json-json-" + i, jsonQuery.Returning(Sql.NullableJsonType), Sql.NullableJsonType);
            SaveQueries("json-jsonb-" + i, jsonQuery.Returning(Sql.NullableJsonbType), Sql.NullableJsonbType);
            SaveQueries("jsonb-json-" + i, jsonbQuery.Returning(Sql.NullableJsonType), Sql.NullableJsonType);
            SaveQueries("jsonb-jsonb-" + i, jsonbQuery.Returning(Sql.NullableJsonbType), Sql.NullableJsonbType);
            SaveTyped("text", SqlTypes.NullableText);
            SaveTyped("text2", SqlTypes.NullableText.Length(2));
            SaveTyped("bytea", SqlTypes.NullableBinary);
            SaveTyped("json", Sql.NullableJsonType);
            SaveTyped("jsonb", Sql.NullableJsonbType);
            SaveTyped("bool", SqlTypes.NullableBoolean);
            SaveTyped("i16", SqlTypes.NullableInt16);
            SaveTyped("i32", SqlTypes.NullableInt32);
            SaveTyped("i64", SqlTypes.NullableInt64);
            SaveTyped("decimal", SqlTypes.NullableDecimal);
            SaveTyped("decimal3", SqlTypes.NullableDecimal.Precision(3));
            SaveTyped("decimal6s2", SqlTypes.NullableDecimal.Precision(6, 2));
            SaveTyped("decimal38s23", SqlTypes.NullableDecimal.Precision(38, 23));
            SaveTyped("decimalint", SqlTypes.DecimalInteger);
            SaveTyped("f32", SqlTypes.NullableFloat32);
            SaveTyped("f64", SqlTypes.NullableFloat64);
            SaveTyped("uuid", SqlTypes.NullableUuid);
            SaveTyped("date", SqlTypes.NullableDate);
            for (int p = 0; p <= 6; p++)
            {
                SaveTyped("time" + p, SqlTypes.NullableTime.Precision(p));
                SaveTyped("timetz" + p, SqlTypes.NullableOffsetTime.Precision(p));
                SaveTyped("stamp" + p, SqlTypes.NullableTimestamp.Precision(p));
                SaveTyped("stamptz" + p, SqlTypes.NullableTimestampTz.Precision(p));
            }
            void SaveTyped<T>(string name, SqlType<T> type)
            {
                var e = rows.Column("e", type);
                var r = rows.Column("r", type);
                Save("typed-json-" + name + "-" + i, Sql.JsonValue(rows.Column("d", Sql.NullableJsonType), path)
                    .Returning(type).DefaultOnEmpty(e).DefaultOnError(r));
                Save("typed-jsonb-" + name + "-" + i, Sql.JsonbValue(rows.Column("d", Sql.NullableJsonbType), path)
                    .Returning(type).DefaultOnEmpty(e).DefaultOnError(r));
                SaveQueries("typed-query-json-" + name + "-" + i, jsonQuery.Returning(type), type);
                SaveQueries("typed-query-jsonb-" + name + "-" + i, jsonbQuery.Returning(type), type);
                if (i == 0 && name == "i32")
                {
                    Save("int-query-empty-array", jsonQuery.Returning(type).WithJsonOnEmpty(JsonPathOutcome.EmptyArray).DefaultOnError(r));
                    Save("int-query-error-object", jsonQuery.Returning(type).DefaultOnEmpty(e).WithJsonOnError(JsonPathOutcome.EmptyObject));
                }
            }
            if (i == 0)
            {
                Save("calls", text.DefaultOnEmpty(Observe("empty_tick", empty)).DefaultOnError(Observe("error_tick", error)));
                Save("value-empty-error", text.ErrorOnEmpty().DefaultOnError(error));
                Save("value-error-error", text.DefaultOnEmpty(empty).ErrorOnError());
                var json = jsonQuery.Returning(Sql.NullableJsonType).WithoutWrapper();
                var outerEmpty = rows.Column("e", Sql.NullableJsonType);
                var outerError = rows.Column("r", Sql.NullableJsonType);
                Save("query-empty-error", json.ErrorOnEmpty().DefaultOnError(outerError));
                Save("query-error-error", json.DefaultOnEmpty(outerEmpty).ErrorOnError());
                Save("query-empty-array", json.WithJsonOnEmpty(JsonPathOutcome.EmptyArray).DefaultOnError(outerError));
                Save("query-error-object", json.DefaultOnEmpty(outerEmpty).WithJsonOnError(JsonPathOutcome.EmptyObject));
            }
        }

        void SaveQueries<T>(string name, Field<T> query, SqlType<T> type)
        {
            var selected = query.DefaultOnEmpty(rows.Column("e", type)).DefaultOnError(rows.Column("r", type));
            Save(name + "-without", selected.WithoutWrapper());
            Save(name + "-conditional", selected.WithConditionalWrapper());
            Save(name + "-unconditional", selected.WithUnconditionalWrapper());
        }

        Field<string?> Observe(string name, Field<string?> value) =>
            Sql.Function(new SqlFunctionSignature<string?>(Sql.Name("pg_temp", name), SqlTypes.NullableText,
                "fixture.tick", RoutineVolatility.Volatile, SqlTypes.NullableText.Descriptor), value);
        void Save<T>(string name, Field<T> field) =>
            File.WriteAllText(Path.Combine(directory, "postgres-correlated-" + name + ".sql"), writer.Render(field.Node));
    }
}
