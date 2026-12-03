using Korda.Orm;

internal static class JsonQueryNumberCases
{
    internal static void Write(string directory, SqlProfile profile)
    {
        var parameter = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var document = Sql.Value(parameter);
        var path = Sql.Literal("$.n");
        var selector = Sql.Param("selector", SqlTypes.Text);
        var capturedPath = Sql.Value(selector);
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
            string sql = Render(required, empty, error, "default", capturedPath, bound: true);
            string nullable = Render(optional, (T?)empty, (T?)error, "default", capturedPath, bound: true);
            if (sql != nullable) throw new InvalidOperationException("Changing numeric path changed its SQL for a nullable carrier.");
            File.WriteAllText(Path.Combine(directory, $"{profile.Family}-query-number-checked-path-{required.Descriptor.Id.Value}.sql"), sql);
            foreach (string wrapper in new[] { "default", "without", "conditional", "unconditional" })
            {
                string req = Render(required, empty, error, wrapper);
                string opt = Render(optional, (T?)empty, (T?)error, wrapper);
                if (req != opt) throw new InvalidOperationException($"Numeric JSON_QUERY changed its wire form for {typeof(T)}.");
                File.WriteAllText(Path.Combine(directory, $"{profile.Family}-query-number-{required.Descriptor.Id.Value}-{wrapper}.sql"), req);
            }
        }

        string Render<T>(SqlType<T> type, T empty, T error, string wrapper, Field<string>? selectedPath = null, bool bound = false)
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
            var captured = new List<ParameterNode>();
            var writer = new TestWriter(profile, captured.Add);
            string sql = writer.Render(value.Node);
            if (captured.Count != (bound ? 2 : 1) || captured[0].Slot != parameter.Id ||
                captured[0].Constraint != ParameterValueConstraint.None ||
                bound && (captured[1].Slot != selector.Id || captured[1].Constraint != ParameterValueConstraint.MySqlJsonMemberIndexPath))
                throw new InvalidOperationException("JSON_QUERY changed the order, identity or validation of its document and path.");
            return "SELECT " + sql;
        }
    }
}
