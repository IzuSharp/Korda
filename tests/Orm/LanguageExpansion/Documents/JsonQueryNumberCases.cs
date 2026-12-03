using Korda.Orm;

internal static class JsonQueryNumberCases
{
    internal static void Write(string directory, SqlProfile profile)
    {
        var parameter = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var document = Sql.Value(parameter);
        var path = Sql.Literal("$.n");
        Pair(SqlTypes.Int8, SqlTypes.NullableInt8, (sbyte)17, (sbyte)19);
        Pair(SqlTypes.UInt8, SqlTypes.NullableUInt8, (byte)17, (byte)19);
        Pair(SqlTypes.Int16, SqlTypes.NullableInt16, (short)17, (short)19);
        Pair(SqlTypes.UInt16, SqlTypes.NullableUInt16, (ushort)17, (ushort)19);
        Pair(SqlTypes.Int32, SqlTypes.NullableInt32, 17, 19);
        Pair(SqlTypes.UInt32, SqlTypes.NullableUInt32, 17u, 19u);
        Pair(SqlTypes.Int64, SqlTypes.NullableInt64, 17L, 19L);
        Pair(SqlTypes.UInt64, SqlTypes.NullableUInt64, 17UL, 19UL);
        Pair(SqlTypes.Float32, SqlTypes.NullableFloat32, 17f, 19f);
        Pair(SqlTypes.Float64, SqlTypes.NullableFloat64, 17d, 19d);
        Pair(SqlTypes.Decimal.Precision(7, 2), SqlTypes.NullableDecimal.Precision(7, 2), 17m, 19m);

        foreach (var (label, text) in new[] { ("root", "$"), ("first", "$[0]"), ("wild", "$[*]"),
            ("nested", "$.n[0].v"), ("strict", "strict $.n"), ("terminal-wild", "$.n[*]") })
        {
            string sql = Render(SqlTypes.NullableInt32, (int?)17, (int?)19, "without", Sql.Literal(text));
            File.WriteAllText(Path.Combine(directory, $"{profile.Family}-query-number-path-{label}.sql"), sql);
        }

        var number = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableFloat64);
        foreach (var (label, field) in new[] {
            ("errors", number.ErrorOnEmpty().ErrorOnError()),
            ("empty-array", number.WithJsonOnEmpty(JsonPathOutcome.EmptyArray).NullOnError()),
            ("error-object", number.NullOnEmpty().WithJsonOnError(JsonPathOutcome.EmptyObject)) })
        {
            var writer = new TestWriter(profile, _ => { });
            File.WriteAllText(Path.Combine(directory, $"{profile.Family}-query-number-outcome-{label}.sql"),
                "SELECT " + writer.Render(field.Node));
        }

        void Pair<T>(SqlType<T> required, SqlType<T?> optional, T empty, T error) where T : struct
        {
            foreach (string wrapper in new[] { "default", "without", "conditional", "unconditional" })
            {
                string req = Render(required, empty, error, wrapper);
                string opt = Render(optional, (T?)empty, (T?)error, wrapper);
                if (req != opt) throw new InvalidOperationException($"Numeric JSON_QUERY changed its wire form for {typeof(T)}.");
                File.WriteAllText(Path.Combine(directory, $"{profile.Family}-query-number-{required.Descriptor.Id.Value}-{wrapper}.sql"), req);
            }
        }

        string Render<T>(SqlType<T> type, T empty, T error, string wrapper, Field<string>? selectedPath = null)
        {
            var field = Sql.JsonQuery(document, selectedPath ?? path).Returning(type);
            field = wrapper switch
            {
                "without" => field.WithoutWrapper(),
                "conditional" => field.WithConditionalWrapper(),
                "unconditional" => field.WithUnconditionalWrapper(),
                _ => field
            };
            var value = field.DefaultOnEmpty(Sql.Literal(empty, type)).DefaultOnError(Sql.Literal(error, type));
            int calls = 0;
            var writer = new TestWriter(profile, slot =>
            {
                if (slot.Slot != parameter.Id) throw new InvalidOperationException("JSON_QUERY changed the document identity.");
                calls++;
            });
            string sql = writer.Render(value.Node);
            if (calls != 1) throw new InvalidOperationException("JSON_QUERY must evaluate its document exactly once.");
            return "SELECT " + sql;
        }
    }
}
