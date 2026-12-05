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
        var rootSize = Sql.Literal("strict $.size()");
        var size = Sql.JsonQuery(constructor, rootSize).WithUnconditionalWrapper()
            .Returning(duration).ErrorOnEmpty().ErrorOnError();
        var sizes = Sql.Select(size).From(table).ToList(session);
        if (sizes.Count != 3 || sizes.Any(value => value != TimeSpan.FromSeconds(1)))
            throw new InvalidDataException("A singleton integer array lost its size in elapsed seconds.");
        var captured = Sql.Param("elapsed_integer", SqlTypes.NullableInt64);
        var mixed = Sql.JsonArray(table.Column("n", SqlTypes.NullableInt64), Sql.Value(captured),
            Sql.Literal(ulong.MaxValue, SqlTypes.UInt64));
        var mixedSize = SqlRenderer.Render(Sql.Select(Sql.JsonValue(mixed, rootSize).Returning(duration)
            .ErrorOnEmpty().ErrorOnError()).From(table), profile);
        if (!mixedSize.Parameters.Select(p => p.Slot).SequenceEqual([captured.Id]))
            throw new InvalidDataException("The integer array lost its signed input slot.");
        foreach (long? value in new long?[] { null, long.MinValue, long.MaxValue })
            if (!mixedSize.Bind(ParameterValues.Empty.With(captured, value)).ToList(session)
                .SequenceEqual(Enumerable.Repeat<TimeSpan?>(TimeSpan.FromSeconds(3), 3)))
                throw new InvalidDataException("SQL NULL or rebinding changed a three-element integer constructor's size.");
        int maximum = profile.Family == DatabaseFamily.MySql ? 46 : 42;
        foreach (int length in new[] { 0, maximum, maximum + 1 })
        {
            var array = Sql.JsonArray(Enumerable.Repeat<IField>(Sql.Value(captured), length));
            var sized = Sql.Select(Sql.JsonQuery(array, rootSize).Returning(duration).NullOnError());
            if (length > maximum)
            {
                try { SqlRenderer.Render(sized, profile); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { continue; }
                throw new InvalidDataException("An unproved integer array packet size reached its interval projection.");
            }
            var plan = SqlRenderer.Render(sized, profile);
            var args = length == 0 ? ParameterValues.Empty : ParameterValues.Empty.With(captured, (long?)long.MinValue);
            if (plan.Bind(args).Single(session) != TimeSpan.FromSeconds(length))
                throw new InvalidDataException("The zero or maximum proven array did not preserve its size.");
        }
        var selected = Sql.Select(fromStore.ErrorOnEmpty().DefaultOnError(rowDefault)).From(table);
        if (profile.Family == DatabaseFamily.MySql)
        {
            var rawSize = Sql.Select(Sql.JsonQuery(stored, rootSize).Returning(duration).NullOnError()).From(table);
            foreach (var unbounded in new[] { selected, rawSize })
            {
                try { SqlRenderer.Render(unbounded, profile); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { continue; }
                throw new InvalidDataException("An unbounded physical MySQL JSON column reached the elapsed item path.");
            }
            return;
        }
        wanted[0] = null;
        if (!selected.OrderBy(index.Asc()).ToList(session).SequenceEqual(wanted))
            throw new InvalidDataException("The stored document lost SQL NULL or the row's signed elapsed fallback.");
        setup.CommandText = "INSERT INTO interval_items VALUES (6,NULL,'[]',11000000),(7,NULL,'[1e800,2,3]',12000000)";
        setup.ExecuteNonQuery();
        foreach (bool strictSize in new[] { false, true })
        {
            var path = Sql.Literal(strictSize ? "strict $.size()" : "$.size()");
            foreach (var receiver in new[] { Sql.JsonValue(stored, path), Sql.JsonQuery(stored, path),
                Sql.JsonQuery(stored, path).WithConditionalWrapper(), Sql.JsonQuery(stored, path).WithUnconditionalWrapper() })
            {
                var query = Sql.Select(receiver.Returning(duration).ErrorOnEmpty().DefaultOnError(rowDefault))
                    .From(table).OrderBy(index.Asc());
                TimeSpan?[] expected = [null, TimeSpan.FromSeconds(strictSize ? 0 : 1),
                    strictSize ? TimeSpan.FromTicks(10000010) : TimeSpan.FromSeconds(1), TimeSpan.Zero, TimeSpan.FromSeconds(3)];
                if (!query.ToList(session).SequenceEqual(expected))
                    throw new InvalidDataException("The stored JSON size, strict error or lax scalar wrapping changed its interval.");
            }
        }
        setup.CommandText = "INSERT INTO interval_items VALUES (4,NULL,'{\"unselected\":1e131072}',3000)";
        setup.ExecuteNonQuery();
        try { selected.Where(index.Eq(4)).Single(session); throw new InvalidDataException("The invalid stored sibling reached its interval fallback."); }
        catch (MySqlException error) when (error.SqlState == "22003") { }
        if (selected.Where(index.Eq(5)).ToList(session).Count != 0)
            throw new InvalidDataException("A filtered invalid document evaluated an elapsed fallback.");
    }
}
