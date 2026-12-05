using Korda.Orm;

internal static class MySqlJsonUuidCases
{
    internal static void Write(string directory, DatabaseFamily family, SqlProfile profile)
    {
        var doc = Sql.Param("doc", Sql.NullableJsonType);
        var selector = Sql.Param("selector", SqlTypes.Text);
        var empty = Sql.Param("missing", SqlTypes.NullableUuid);
        var error = Sql.Param("invalid", SqlTypes.NullableUuid);
        var table = Table.Define(Sql.Name("uuid_rows")).As("r");
        foreach (var source in new[] { "fixed", "bound", "stored" })
        {
            var input = source == "stored" ? table.Column("payload", Sql.NullableJsonType) : Sql.Value(doc);
            var path = source switch {
                "stored" => table.Column("selector", SqlTypes.Text), "bound" => Sql.Value(selector), _ => Sql.Literal("$.v")
            };
            var value = Sql.JsonValue(input, path).Returning(SqlTypes.NullableUuid);
            var query = Sql.JsonQuery(input, path).Returning(SqlTypes.NullableUuid);
            foreach (var (shape, field) in new[] {
                ("value", value), ("query", query.WithoutWrapper()),
                ("conditional", query.WithConditionalWrapper()), ("wrapped", query.WithUnconditionalWrapper()) })
            {
                var expression = field.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                var selected = Sql.Select(expression);
                if (source == "stored") selected = selected.From(table);
                var rendered = SqlRenderer.Render(selected, profile);
                if (rendered.Result.Columns.Single().ConversionId != "values.uuid.canonical")
                    throw new InvalidOperationException("UUID projection did not select the canonical 36-character result reader.");
                string sql = rendered.Sql;
                foreach (var occurrence in rendered.Parameters.Reverse())
                    sql = sql.Replace("@" + occurrence.Name, "?", StringComparison.Ordinal);
                var arguments = rendered.Parameters.Select(p => p.Slot == doc.Id ? "@doc" :
                    p.Slot == selector.Id ? "@selector" : p.Slot == empty.Id ? "@missing" :
                    p.Slot == error.Id ? "@invalid" : throw new InvalidOperationException("Unexpected UUID slot.")).ToArray();
                if (arguments.Count(x => x == "@doc") != (source == "stored" ? 0 : 1) ||
                    arguments.Count(x => x == "@selector") != (source == "bound" ? 1 : 0))
                    throw new Exception("Unexpected captured document or path occurrences in UUID SQL.");
                string file = Path.Combine(directory, $"{family}-uuid-{source}-{shape}");
                File.WriteAllText(file + ".sql", sql);
                File.WriteAllText(file + ".arguments", string.Join(',', arguments));
            }
        }
    }
}
