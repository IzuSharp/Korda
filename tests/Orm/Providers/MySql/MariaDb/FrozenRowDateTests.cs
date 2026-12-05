using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class MariaFrozenRowDateTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TEMPORARY TABLE stored_date_paths(id INT PRIMARY KEY, selector TEXT, empty_day DATE, error_day DATE)
            """;
        await command.ExecuteNonQueryAsync();
        var source = JsonText.Parse("""{"v":"now","v":"2024-02-29","arr":[2024060e-3,20240229.0],"flag":true,"n":null}""");
        var invalid = JsonText.Parse("""{"v":"2024-02-29","unselected":1e131072}""");
        if ((await Read(invalid)).Count != 0) throw new InvalidDataException("An empty table evaluated a frozen JSON date.");
        command.CommandText = """
            INSERT INTO stored_date_paths VALUES (1,'$.v',NULL,NULL),(2,'$.arr[0]',NULL,NULL),
                (3,'$.arr[1]',NULL,'1991-01-03'),(4,'$.missing','1992-02-04',NULL),
                (5,'$.n',NULL,'1991-01-05'),(6,'$.flag',NULL,'1991-01-06'),
                (7,'$.arr[*]',NULL,'1991-01-07'),(8,'$.arr.size()',NULL,'1991-01-08'),
                (9,NULL,NULL,'1991-01-09'),(10,'$',NULL,'1991-01-10'),
                (11,'strict $.missing',NULL,'1991-01-11'),(12,'$.arr[last-1]',NULL,NULL)
            """;
        await command.ExecuteNonQueryAsync();
        var day = new DateOnly(2024, 2, 29);
        DateOnly?[] expected = [day, day, new(1991,1,3), new(1992,2,4), null, new(1991,1,6),
            new(1991,1,7), new(1991,1,8), new(1991,1,9), new(1991,1,10), new(1991,1,11), day];
        var actual = await Read(source);
        if (!actual.SequenceEqual(expected) || (await Read(null)).Any(value => value.HasValue))
            throw new InvalidDataException("The row-selected JSON_VALUE date or its row default changed: " + string.Join(",", actual));
        try { await Read(invalid); throw new InvalidDataException("A frozen invalid sibling reached the result."); }
        catch (MySqlException error) when (error.Number == 1690 && error.SqlState == "22003") { }
        try { await Read(JsonText.Parse("""{"v":"now"}""")); throw new InvalidDataException("An unproved date document reached the server."); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "document.mysql-family.json-path.temporal-domain") { }

        async Task<IReadOnlyList<DateOnly?>> Read(JsonText? document)
        {
            var rows = Table.Define(Sql.Name("stored_date_paths")).As("frozen_item");
            var date = Sql.JsonValue(Sql.Value(document), rows.Column("selector", SqlTypes.Text)).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(rows.Column("empty_day", SqlTypes.NullableDate)).DefaultOnError(rows.Column("error_day", SqlTypes.NullableDate));
            return await Sql.Select(date).From(rows).OrderBy(rows.Column("id", SqlTypes.Int32).Asc()).ToListAsync(session);
        }
    }
}
