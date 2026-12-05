using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonIntervalItemTests
{
    internal static void Run(MySqlConnection db, OrmSession session, SqlProfile profile)
    {
        var duration = SqlTypes.NullableDayToSecond;
        var input = Sql.Param("elapsed_json", Sql.GetDataType<JsonText?>());
        var fallback = Sql.Literal((TimeSpan?)TimeSpan.FromSeconds(43), duration);
        foreach (string text in new[] { "$.type()", "strict $.v.type()", "strict $.v[0].boolean()" })
        {
            var path = Sql.Literal(text);
            var doc = Sql.Value(input);
            foreach (var field in new[] { Sql.JsonValue(doc, path), Sql.JsonQuery(doc, path),
                Sql.JsonQuery(doc, path).WithConditionalWrapper(), Sql.JsonQuery(doc, path).WithUnconditionalWrapper() })
            {
                var plan = SqlRenderer.Render(Sql.Select(field.Returning(duration).ErrorOnEmpty().DefaultOnError(fallback)), profile);
                foreach (string? raw in new[] { null, "null", "[]", "{}", """{"v":[true]}""", """{"v":{"ignored":1}}""" })
                {
                    TimeSpan? expected = raw is null ? null : TimeSpan.FromSeconds(43);
                    var values = ParameterValues.Empty.With(input, raw is null ? (JsonText?)null : Sql.Json(raw));
                    if (plan.Bind(values).Single(session) != expected)
                        throw new InvalidDataException("The interval item selected the wrong SQL/JSON outcome.");
                }
                var invalid = ParameterValues.Empty.With(input, Sql.Json("""{"v":true,"unselected":1e131072}"""));
                try { plan.Bind(invalid).Single(session); throw new InvalidDataException("The invalid JSONB input reached its interval fallback."); }
                catch (MySqlException error) when (error.SqlState == "22003") { }
            }
        }
        var throws = SqlRenderer.Render(Sql.Select(Sql.JsonValue(Sql.Value(input), Sql.Literal("$.type()"))
            .Returning(duration).NullOnEmpty().ErrorOnError()), profile);
        if (throws.Bind(ParameterValues.Empty.With(input, (JsonText?)null)).Single(session) is not null)
            throw new InvalidDataException("SQL NULL evaluated the elapsed conversion error.");
        try { throws.Bind(ParameterValues.Empty.With(input, (JsonText?)Sql.Json("null"))).Single(session); throw new InvalidDataException("JSON null's type name bypassed ERROR ON ERROR."); }
        catch (MySqlException error) when (error.SqlState is "22003" or "21000") { }
        foreach (string text in new[] { "$.boolean()", "$.v.type()", "strict $.v[*].type()" })
        {
            var result = Sql.JsonValue(Sql.Value(input), Sql.Literal(text)).Returning(duration).ErrorOnEmpty().DefaultOnError(fallback);
            try { SqlRenderer.Render(Sql.Select(result), profile); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { continue; }
            throw new InvalidDataException("An interval item path with an unproved empty outcome was admitted.");
        }

        using var setup = db.CreateCommand();
        setup.CommandText = "CREATE TEMPORARY TABLE interval_items(id INT PRIMARY KEY,n BIGINT NULL,payload JSON,err BIGINT)";
        setup.ExecuteNonQuery();
        var table = Table.Define(Sql.Name("interval_items")).As("status");
        var index = table.Column("id", SqlTypes.Int32);
        var rowDefault = table.Column("err", duration);
        var constructor = Sql.JsonArray(table.Column("n", SqlTypes.NullableInt64));
        var stored = table.Column("payload", Sql.GetDataType<JsonText?>());
        var strict = Sql.Literal("strict $.v[0].boolean()");
        var fromInteger = Sql.JsonQuery(constructor, strict).WithUnconditionalWrapper().Returning(duration);
        var fromStore = Sql.JsonValue(stored, strict).Returning(duration);
        var typed = Sql.Select(fromInteger.ErrorOnEmpty().DefaultOnError(rowDefault)).From(table).OrderBy(index.Asc());
        if (typed.ToList(session).Count != 0)
            throw new InvalidDataException("An interval fallback produced a row for an empty table.");
        setup.CommandText = "INSERT INTO interval_items VALUES (1,NULL,NULL,-1),(2,9223372036854775807,'null',0)," +
            "(3,-9223372036854775808,'{\"v\":[true]}',1000001)";
        setup.ExecuteNonQuery();
        TimeSpan?[] wanted = [TimeSpan.FromTicks(-10), TimeSpan.Zero, TimeSpan.FromTicks(10000010)];
        if (!typed.ToList(session).SequenceEqual(wanted))
            throw new InvalidDataException("The integer constructor did not preserve each outer row's signed elapsed fallback.");
        var selected = Sql.Select(fromStore.ErrorOnEmpty().DefaultOnError(rowDefault)).From(table);
        if (profile.Family == DatabaseFamily.MySql)
        {
            try { SqlRenderer.Render(selected, profile); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { return; }
            throw new InvalidDataException("An unbounded physical MySQL JSON column reached the elapsed item path.");
        }
        wanted[0] = null;
        if (!selected.OrderBy(index.Asc()).ToList(session).SequenceEqual(wanted))
            throw new InvalidDataException("The stored document lost SQL NULL or the row's signed elapsed fallback.");
        setup.CommandText = "INSERT INTO interval_items VALUES (4,NULL,'{\"unselected\":1e131072}',3000)";
        setup.ExecuteNonQuery();
        try { selected.Where(index.Eq(4)).Single(session); throw new InvalidDataException("The invalid stored sibling reached its interval fallback."); }
        catch (MySqlException error) when (error.SqlState == "22003") { }
        if (selected.Where(index.Eq(5)).ToList(session).Count != 0)
            throw new InvalidDataException("A filtered invalid document evaluated an elapsed fallback.");
    }
}
