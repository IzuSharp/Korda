using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class MariaFrozenRowDateTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, SqlProfile profile)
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

        command.CommandText = "DELETE FROM stored_date_paths";
        await command.ExecuteNonQueryAsync();
        command.CommandText = """
            INSERT INTO stored_date_paths VALUES (1,'$',NULL,'1991-01-01'),(2,'$[0]',NULL,'1991-01-02'),
                (3,'$.missing','1992-02-03',NULL),(4,'$[0,0]',NULL,'1991-01-04'),(5,'$.type()',NULL,'1991-01-05'),
                (6,NULL,NULL,'1991-01-06'),(7,'$[0][0]',NULL,'1991-01-07')
            """;
        await command.ExecuteNonQueryAsync();
        var rows = Table.Define(Sql.Name("stored_date_paths")).As("frozen_item");
        var selector = rows.Column("selector", SqlTypes.Text);
        var id = rows.Column("id", SqlTypes.Int32);
        var empty = rows.Column("empty_day", SqlTypes.NullableDate);
        var errorDefault = rows.Column("error_day", SqlTypes.NullableDate);
        var slot = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var queryDate = Sql.JsonQuery(Sql.Value(slot), selector).WithoutWrapper().Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(empty).DefaultOnError(errorDefault);
        var ordered = SqlRenderer.Render(Sql.Select(queryDate).From(rows).OrderBy(id.Asc()), profile);
        DateOnly?[] projected = [day, day, new(1992, 2, 3), new(1991, 1, 4), new(1991, 1, 5), new(1991, 1, 6), day];
        foreach (var frozen in new[] { """[[["2024-02-29"]]]""", "[[2024060e-3]]" })
        {
            var values = await ordered.Bind(ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse(frozen))).ToListAsync(session);
            if (!values.SequenceEqual(projected)) throw new InvalidDataException("A serialized singleton lost its row-selected date.");
        }
        DateOnly?[] serializedNull = [new(1991, 1, 1), new(1991, 1, 2), new(1992, 2, 3), new(1991, 1, 4),
            new(1991, 1, 5), new(1991, 1, 6), new(1991, 1, 7)];
        var nulls = await ordered.Bind(ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse("[null]"))).ToListAsync(session);
        if (!nulls.SequenceEqual(serializedNull) ||
            (await ordered.Bind(ParameterValues.Empty.With(slot, (JsonText?)null)).ToListAsync(session)).Any(value => value.HasValue))
            throw new InvalidDataException("A serialized JSON null used a SQL NULL outcome.");
        var relative = ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse("\"now\""));
        var valueDate = Sql.JsonValue(Sql.Value(slot), selector).Returning(SqlTypes.NullableDate);
        var querySource = Sql.Select(queryDate).From(rows);
        var valueSource = Sql.Select(valueDate).From(rows);
        foreach (var skipped in new[] { querySource.Where(Sql.False()), querySource.Limit(Sql.Literal(0)),
                                        valueSource.Where(Sql.False()), valueSource.Limit(Sql.Literal(0)) })
            if ((await SqlRenderer.Render(skipped, profile).Bind(relative).ToListAsync(session)).Count != 0)
                throw new InvalidDataException("A statically skipped row selector evaluated its frozen document.");
        var filtered = SqlRenderer.Render(querySource.Where(id.Lt(Sql.Literal(0))).OrderBy(id.Desc()), profile);
        if ((await filtered.Bind(ParameterValues.Empty.With(slot, (JsonText?)invalid)).ToListAsync(session)).Count != 0)
            throw new InvalidDataException("A filtered-out SQL/JSON row evaluated an invalid JSONB source.");
        try
        {
            ordered.Bind(ParameterValues.Empty.With(slot, (JsonText?)source));
            throw new InvalidDataException("An object with unknown selected date context passed the row selector proof.");
        }
        catch (KordaOrmException failure) when (failure.Code == "KORM-DIALECT-001" && failure.Operation == "document.mysql-family.json-path.temporal-domain") { }

        async Task<IReadOnlyList<DateOnly?>> Read(JsonText? document)
        {
            var rows = Table.Define(Sql.Name("stored_date_paths")).As("frozen_item");
            var date = Sql.JsonValue(Sql.Value(document), rows.Column("selector", SqlTypes.Text)).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(rows.Column("empty_day", SqlTypes.NullableDate)).DefaultOnError(rows.Column("error_day", SqlTypes.NullableDate));
            return await Sql.Select(date).From(rows).OrderBy(rows.Column("id", SqlTypes.Int32).Asc()).ToListAsync(session);
        }
    }
}
