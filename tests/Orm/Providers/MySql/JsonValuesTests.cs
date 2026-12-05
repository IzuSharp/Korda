using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonValuesTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, SqlProfile profile)
    {
        await RequiredWidth(session);
        var type = Sql.GetDataType<JsonText?>();
        var large = new string('λ', 40_000);
        var source = Sql.Values(
            Sql.Row(Sql.Literal(1), Sql.Value<JsonText?>(null, type)),
            Sql.Row(Sql.Literal(2), Sql.Literal<JsonText?>(JsonText.Parse("null"), type)),
            Sql.Row(Sql.Literal(3), Sql.Value<JsonText?>(JsonText.Parse("""{"note":"café","rows":[1,null]}"""), type)),
            Sql.Row(Sql.Literal(4), Sql.Literal<JsonText?>(JsonText.Parse("\"false\""), type)),
            Sql.Row(Sql.Literal(5), Sql.Value<JsonText?>(JsonText.Parse("\"" + large + "\""), type)));
        var number = source.Column("c1", SqlTypes.Int32);
        var value = source.Column("c2", type);
        var result = await Sql.Select(value).From(source).OrderBy(number.Asc()).ToListAsync(session);
        if (result.Count != 5 || result[0].HasValue || result[1]?.ToString() != "null" ||
            result[2] is not { } obj || result[3] is not { } str || result[4] is not { } big)
            throw new Exception("VALUES failed to preserve SQL NULL, JSON null, object or string.");
        using var parsed = JsonDocument.Parse(obj.ToString());
        using var text = JsonDocument.Parse(str.ToString());
        using var bigText = JsonDocument.Parse(big.ToString());
        if (parsed.RootElement.GetProperty("note").GetString() != "café" ||
            parsed.RootElement.GetProperty("rows")[1].ValueKind != JsonValueKind.Null ||
            text.RootElement.GetString() != "false" || bigText.RootElement.GetString() != large)
            throw new Exception("VALUES changed a complete JSON document or unquoted its string.");

        var literals = Sql.Values(Sql.Row(Sql.Literal<JsonText?>(null, type)), Sql.Row(Sql.Literal<JsonText?>(JsonText.Parse("[1]"), type)));
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = SqlRenderer.Render(Sql.Select(literals.Column("c1", type)).From(literals), profile).Sql;
        await using var rows = await cmd.ExecuteReaderAsync();
        var column = (MySqlDbColumn)rows.GetColumnSchema()[0];
        var expected = profile.Family == DatabaseFamily.MySql ? MySqlDbType.JSON : MySqlDbType.VarChar;
        if (column.ProviderType != expected)
            throw new Exception($"Expected JSON VALUES wire {expected}, got {column.ProviderType} with size {column.ColumnSize}.");
    }
    private static async Task RequiredWidth(OrmSession session)
    {
        var width = SqlTypes.Text.Length(2);
        var document = Sql.Value(JsonText.Parse("""{"v":"😀a ","n":17,"long":"abc"}"""));
        foreach (var path in new[] { Sql.Literal("$.v"), Sql.Value("$.v", SqlTypes.Text) })
        {
            var scalar = Sql.JsonValue(document, path).Returning(width);
            if (await Sql.Select(scalar).SingleAsync(session) != "😀a")
                throw new Exception("A required VARCHAR result lost a Unicode character or retained excess spaces.");
            var serialized = Sql.JsonQuery(document, path).Returning(width).DefaultOnError(Sql.Value("e", width));
            if (await Sql.Select(serialized).SingleAsync(session) != "e")
                throw new Exception("JSON_QUERY did not count the serialized string delimiters against its width.");
        }
        var number = Sql.JsonQuery(document, Sql.Literal("$.n")).Returning(width);
        var missing = Sql.JsonValue(document, Sql.Value("$.missing", SqlTypes.Text)).Returning(width).DefaultOnEmpty(Sql.Value("ok", width));
        if (await Sql.Select(number).SingleAsync(session) != "17" || await Sql.Select(missing).SingleAsync(session) != "ok")
            throw new Exception("A required VARCHAR result changed its numeric token or empty fallback.");
        try
        {
            _ = await Sql.Select(Sql.JsonValue(document, Sql.Literal("$.long")).Returning(width).NullOnError()).SingleAsync(session);
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-003" && error.Operation == "Read") { return; }
        throw new Exception("A required VARCHAR result accepted SQL NULL after a width error.");
    }

}
