using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class BooleanValuesTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, SqlProfile profile)
    {
        var type = SqlTypes.NullableBoolean;
        var source = Sql.Values(Sql.Row(Sql.Value<bool?>(null, type)), Sql.Row(Sql.Value<bool?>(false, type)),
            Sql.Row(Sql.Literal<bool?>(true, type)));
        var col = source.Column("c1", type);
        var results = await Sql.Select(col).From(source).OrderBy(col.Asc()).ToListAsync(session);
        if (!results.SequenceEqual(new bool?[] { null, false, true }))
            throw new Exception("Boolean VALUES changed a captured false, a literal true or a SQL NULL.");

        var literals = Sql.Values(Sql.Row(Sql.Literal<bool?>(null, type)), Sql.Row(Sql.Literal<bool?>(true, type)));
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = SqlRenderer.Render(Sql.Select(literals.Column("c1", type)).From(literals), profile).Sql;
        await using var rows = await cmd.ExecuteReaderAsync();
        if (rows.GetColumnSchema()[0] is not MySqlDbColumn { ProviderType: MySqlDbType.Int64 })
            throw new Exception("Boolean VALUES requires the declared signed integer result metadata.");
    }
}
