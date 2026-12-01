using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonValuesTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, SqlProfile profile)
    {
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
}
