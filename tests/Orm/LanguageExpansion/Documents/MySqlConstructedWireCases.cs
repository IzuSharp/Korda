using Korda.Orm;

internal static class MySqlConstructedWireCases
{
    internal static void Write(string directory, DatabaseFamily family, SqlProfile profile)
    {
        string[] texts = ["", "é", "Ａ", "🙂", "a ", "  ", "ab  ", "ab c", "x/y", "q\"e", "a\tb", "a\\b"];
        for (int i = 0; i < texts.Length; i++)
        {
            var text = Sql.Literal(texts[i], SqlTypes.NullableText);
            Emit("text" + i, text, SqlTypes.NullableText.Length(2));
            Emit("long" + i, text, SqlTypes.NullableText.Length(16));
            if (i < 9) Emit("text-bytes" + i, text, SqlTypes.NullableBinary);
        }
        Emit("integer", Sql.Literal((int?)-12), SqlTypes.NullableText.Length(2));
        Emit("integer-bytes", Sql.Literal((long?)long.MinValue), SqlTypes.NullableBinary);
        Emit("true", Sql.Literal((bool?)true), SqlTypes.NullableText.Length(4));
        Emit("false", Sql.Literal((bool?)false), SqlTypes.NullableText.Length(4));
        Emit("boolean-bytes", Sql.Literal((bool?)false), SqlTypes.NullableBinary);
        Emit("null", Sql.Literal((string?)null, SqlTypes.NullableText), SqlTypes.NullableText.Length(3));

        void Emit<TSource, TResult>(string label, Field<TSource> source, SqlType<TResult> target)
        {
            var path = Sql.Literal("$.v[0]");
            var doc = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), Sql.JsonArray(source)));
            var raw = Sql.JsonValue(doc, path).Returning(target);
            var query = Sql.JsonQuery(doc, path).Returning(target);
            foreach (var (operation, expression) in new[] { ("value", raw), ("query", query.WithoutWrapper()),
                ("conditional", query.WithConditionalWrapper()), ("wrapped", query.WithUnconditionalWrapper()) })
            {
                var field = expression.NullOnEmpty().NullOnError();
                var writer = new TestWriter(profile, _ => throw new Exception("Literal wire fixture introduced a parameter."));
                string sql = writer.Render(field.Node);
                File.WriteAllText(Path.Combine(directory, family + "-wire-" + label + "-" + operation + ".sql"), "SELECT HEX(" + sql + ")");
            }
        }
    }
}
