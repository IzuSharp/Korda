using Korda.Orm;

internal static class MySqlJsonBinaryCases
{
    internal static void Write(string directory, SqlProfile profile)
    {
        var doc = Sql.Param("doc", Sql.NullableJsonType);
        var selector = Sql.Param("selector", SqlTypes.Text);
        var empty = Sql.Param("missing", SqlTypes.NullableBinary);
        var error = Sql.Param("invalid", SqlTypes.NullableBinary);
        var table = Table.Define(Sql.Name("binary_rows")).As("byteedges");
        foreach (var source in new[] { "fixed", "bound", "stored" })
        {
            var input = source == "stored" ? table.Column("payload", Sql.NullableJsonType) : Sql.Value(doc);
            var path = source switch {
                "stored" => table.Column("selector", SqlTypes.Text), "bound" => Sql.Value(selector), _ => Sql.Literal("$.v")
            };
            var scalar = Sql.JsonValue(input, path).Returning(SqlTypes.NullableBinary);
            var sequence = Sql.JsonQuery(input, path).Returning(SqlTypes.NullableBinary);
            foreach (var (suffix, field) in new[] { ("", scalar), ("-query", sequence.WithoutWrapper()),
                ("-conditional", sequence.WithConditionalWrapper()), ("-wrapped", sequence.WithUnconditionalWrapper()) })
            {
                var value = field.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                var query = Sql.Select(value.As("bytes"));
                if (source == "stored") query = query.From(table);
                var rendered = SqlRenderer.Render(query, profile);
                var sql = rendered.Sql;
                foreach (var occurrence in rendered.Parameters.Reverse())
                    sql = sql.Replace("@" + occurrence.Name, "?", StringComparison.Ordinal);
                var arguments = rendered.Parameters.Select(p => p.Slot == doc.Id ? "@doc" :
                    p.Slot == selector.Id ? "@selector" : p.Slot == empty.Id ? "@missing" :
                    p.Slot == error.Id ? "@invalid" : throw new InvalidOperationException("Unexpected binary slot.")).ToArray();
                if (arguments.Count(x => x == "@doc") != (source == "stored" ? 0 : 1) ||
                    arguments.Count(x => x == "@selector") != (source == "bound" ? 1 : 0))
                    throw new Exception("Binary projection visited an input or path more than once.");
                var file = Path.Combine(directory, $"{profile.Family}-binary-{source}{suffix}");
                File.WriteAllText(file + ".sql", "SELECT LOWER(HEX(q.bytes)) FROM (" + sql + ") AS q");
                File.WriteAllText(file + ".arguments", string.Join(',', arguments));
            }
        }
    }
}
