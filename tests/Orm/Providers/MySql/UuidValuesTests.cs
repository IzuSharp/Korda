using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class UuidValuesTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, MySqlServices services)
    {
        var type = SqlTypes.NullableUuid;
        var value = Guid.ParseExact("d7a25ab7-e2e5-4756-a461-fba1cde602b8", "D");
        var table = Sql.Values(
            Sql.Row(Sql.Literal(1), Sql.Value<Guid?>(null, type)),
            Sql.Row(Sql.Literal(2), Sql.Value<Guid?>(value, type)),
            Sql.Row(Sql.Literal(3), Sql.Literal<Guid?>(Guid.Empty, type)));
        var cte = Sql.Cte("ids", Sql.Select(table.Column("c1", SqlTypes.Int32).As("n"), table.Column("c2", type).As("id")).From(table));
        var source = cte.As("u");
        var query = Sql.Select(source.Column("id", type)).From(source).With(cte).OrderBy(source.Column("n", SqlTypes.Int32).Asc());
        if (!(await query.ToListAsync(session)).SequenceEqual(new Guid?[] { null, value, Guid.Empty }))
            throw new Exception("VALUES changed a canonical UUID or confused SQL NULL with the empty UUID.");

        var literals = Sql.Values(Sql.Row(Sql.Literal<Guid?>(null, type)), Sql.Row(Sql.Literal<Guid?>(value, type)));
        await using var command = connection.CreateCommand();
        command.CommandText = SqlRenderer.Render(Sql.Select(literals.Column("c1", type)).From(literals), services.Profile).Sql;
        await using var rows = await command.ExecuteReaderAsync();
        var column = (MySqlDbColumn)rows.GetColumnSchema()[0];
        if (!await rows.ReadAsync() || column.ProviderType is not (MySqlDbType.VarChar or MySqlDbType.VarString) || column.ColumnSize != 36)
            throw new Exception($"Unexpected UUID VALUES wire {column.ProviderType}/{column.ColumnSize}.");
        ScalarTests.Reject("KORM-MAP-002", () => services.BindRawReader<Guid?>(rows, 0, new(0, "id", typeof(Guid?), true)));
    }
}
