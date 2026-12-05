using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonTemporalPrecisionTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, SqlProfile profile)
    {
        await ConstructedTemporalQuery(session);
        var path = Sql.Literal("$.n", SqlTypes.Text);
        await CapturedSelector(session);
        await ConstructedDateWithCapturedSelector(session);
        CheckTemporalParameters(session, profile);
        await StoredTemporalColumns(session, connection);
        await StoredTimestampResults(session, connection);
        long quantum = TimeSpan.TicksPerSecond;
        for (int precision = 0; precision < 6; precision++, quantum /= 10)
        {
            var type = SqlTypes.Define<TimeOnly?>(SqlTypes.NullableTime.Descriptor with { Facets = new(Precision: precision) });
            var stamp = SqlTypes.Define<DateTime?>(SqlTypes.NullableTimestamp.Descriptor with { Facets = new(Precision: precision) });
            var original = new TimeOnly(12, 34, 56, 123, 456);
            var truncated = new TimeOnly(original.Ticks - original.Ticks % quantum);
            var early = new TimeOnly(1, 2, 3);
            var missing = Sql.JsonValue(Sql.Value(JsonText.Parse("{}")), path).Returning(type);
            if (await Sql.Select(missing.DefaultOnEmpty(Sql.Value<TimeOnly?>(early, type))).SingleAsync(session) != early)
                throw new Exception("An early-morning parameter was converted to midnight.");
            var timeQuery = Sql.JsonQuery(Sql.JsonArray(Sql.Value<TimeOnly?>(truncated, type)), Sql.Literal("$[0]")).Returning(type);
            var instant = new DateOnly(1999, 12, 31).ToDateTime(truncated);
            var stampQuery = Sql.JsonQuery(Sql.JsonArray(Sql.Value<DateTime?>(instant, stamp)), Sql.Literal("$[0]"))
                .WithConditionalWrapper().Returning(SqlTypes.Timestamp);
            if (await Sql.Select(timeQuery).SingleAsync(session) != truncated ||
                await Sql.Select(stampQuery).SingleAsync(session) != instant)
                throw new Exception("A temporal JSON_QUERY changed an exactly representable fraction at precision " + precision);
            await Check(type, truncated, "12:34:56.123456", "-00:00:00.000001");
            await Check(stamp, new DateOnly(2024, 2, 29).ToDateTime(truncated), "2024-02-29 12:34:56.123456", "9999-12-31 23:59:59.500000");
        }

        async Task Check<T>(SqlType<T?> type, T expected, string valid, string outside) where T : struct
        {
            Field<T?> Extract(string document) => Sql.JsonValue(Sql.Value(JsonText.Parse(document)), path).Returning(type);
            var selected = Extract("{\"n\":\"" + valid + "\"}");
            var reject = Extract("{\"n\":\"" + outside + "\"}");
            var values = Sql.Cte("temporal_values", Sql.Select(selected.As("v")));
            var outer = values.As("j");
            var forwarded = await Sql.Select(Extract("{}").DefaultOnEmpty(outer.Column("v", type))).From(outer).With(values).SingleAsync(session);
            var fallback = await Sql.Select(reject.DefaultOnError(Sql.Value<T?>(expected, type))).SingleAsync(session);
            if (!EqualityComparer<T?>.Default.Equals(forwarded, expected) || !EqualityComparer<T?>.Default.Equals(fallback, expected) ||
                forwarded is DateTime { Kind: not DateTimeKind.Unspecified } || await Sql.Select(reject).SingleAsync(session) is not null ||
                await Sql.Select(Extract("{\"n\":null}").ErrorOnError()).SingleAsync(session) is not null)
                throw new Exception("JSON extraction changed the physical value or fallback at " + type.Descriptor);
        }
    }

    private static async Task CapturedSelector(OrmSession session)
    {
        var leap = new DateOnly(2024, 2, 29);
        var missing = new DateOnly(1980, 1, 1);
        var invalid = new DateOnly(1990, 1, 1);
        var document = Sql.Value(JsonText.Parse("""{"a.b":["2024-02-29",null],"bad":"no-date","two":[1,2]}"""));
        foreach (var (path, expected) in new (string, DateOnly?)[] {
            ("$.\"a.b\"[0]", leap), ("$.missing", missing), ("$.bad", invalid),
            ("$.two[*]", invalid), ("$.\"a.b\"[last]", null) })
        {
            var field = Sql.JsonValue(document, Sql.Value(path, SqlTypes.Text)).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Value((DateOnly?)missing)).DefaultOnError(Sql.Value((DateOnly?)invalid));
            if (await Sql.Select(field).SingleAsync(session) != expected)
                throw new Exception("Incorrect temporal outcome for captured JSON selector " + path);
        }
    }

    private static async Task ConstructedDateWithCapturedSelector(OrmSession session)
    {
        var date = SqlTypes.NullableDate;
        DateOnly? first = new DateOnly(2000, 1, 1), second = new DateOnly(2024, 2, 29);
        DateOnly? empty = new DateOnly(1980, 1, 1), error = new DateOnly(1990, 1, 1);
        var input = Sql.Select(Sql.Value(first, date).As("day"))
            .UnionAll(Sql.Select(Sql.Value(second, date))).UnionAll(Sql.Select(Sql.Value((DateOnly?)null, date)))
            .AsTable("j");
        var day = input.Column("day", date);
        var array = Sql.JsonArray(day);
        var obj = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("a.b"), day));
        var punctuation = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("!:"), day));
        foreach (var (operation, expected) in new[]
        {
            (Sql.JsonValue(obj.NullOnNull(), Sql.Value("$[0].\"a.b\"")), new[] { null, first, second }),
            (Sql.JsonValue(obj.AbsentOnNull(), Sql.Value("$.\"a.b\"")), new[] { empty, first, second }),
            (Sql.JsonQuery(punctuation.NullOnNull(), Sql.Value("$")).WithoutWrapper(), new[] { error, first, second }),
            (Sql.JsonQuery(punctuation.NullOnNull(), Sql.Value("$")).WithConditionalWrapper(), new[] { error, first, second }),
            (Sql.JsonQuery(array.NullOnNull(), Sql.Value("$[0,0]")).WithUnconditionalWrapper(), new[] { error, error, error }),
            (Sql.JsonQuery(array.NullOnNull(), Sql.Value("$[0,0,0].size()")).WithConditionalWrapper(),
                Enumerable.Repeat<DateOnly?>(new DateOnly(2001, 1, 1), 3).ToArray()),
            (Sql.JsonQuery(array.AbsentOnNull(), Sql.Value("$[0,0,0].size()")).WithUnconditionalWrapper(),
                new DateOnly?[] { empty, new(2001, 1, 1), new(2001, 1, 1) }),
            (Sql.JsonQuery(punctuation.AbsentOnNull(), Sql.Value("$[0]")), new[] { error, first, second }),
            (Sql.JsonQuery(punctuation.AbsentOnNull(), Sql.Value("$.\"!:\"")), new[] { empty, first, second }),
            (Sql.JsonQuery(punctuation.NullOnNull(), Sql.Value("$.type()")), new[] { error, error, error }),
            (Sql.JsonQuery(array.NullOnNull(), Sql.Value("$")), new[] { error, first, second }),
            (Sql.JsonQuery(array.AbsentOnNull(), Sql.Value("$[*]")), new[] { empty, first, second }),
            (Sql.JsonValue(array.NullOnNull(), Sql.Value("$[0,0]")), new[] { error, error, error }),
            (Sql.JsonQuery(array.AbsentOnNull(), Sql.Value("strict $[2]")), new[] { error, error, error })
        })
        {
            var result = operation.Returning(date).DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var rows = await Sql.Select(result).From(input).OrderBy(day.Asc().NullsFirst()).ToListAsync(session);
            if (!rows.SequenceEqual(expected))
                throw new InvalidDataException("A captured selector lost the row's DATE, JSON null, or strict path outcome.");
        }
    }

    private static void CheckTemporalParameters(OrmSession session, SqlProfile profile)
    {
        var selector = Sql.Param("selector", SqlTypes.Text);
        var source = Sql.Param("source", SqlTypes.NullableTimestamp);
        var path = Sql.Value(selector);
        var array = Sql.JsonArray(Sql.Value(source)).AbsentOnNull();
        var precision = SqlTypes.NullableTimestamp.Precision(3);
        var empty = new DateTime(1980, 1, 1);
        var error = new DateTime(1990, 1, 1);
        var field = Sql.JsonQuery(array, path).WithConditionalWrapper().Returning(precision)
            .DefaultOnEmpty(Sql.Literal((DateTime?)empty, precision)).DefaultOnError(Sql.Literal((DateTime?)error, precision));
        var template = SqlRenderer.Render(Sql.Select(field), profile);
        if (template.Parameters.IsEmpty || template.Parameters[0].Slot != source.Id ||
            template.Parameters.Count(parameter => parameter.Slot == source.Id) != 1)
            throw new InvalidDataException("The temporal source must occupy one placeholder before the selector.");
        var beforeEpoch = new DateTime(1999, 12, 31, 23, 59, 59, 999, 500);
        var leapDay = new DateTime(2024, 2, 29, 12, 34, 56, 123, 500);
        foreach (var (value, selection, expected) in new (DateTime?, string, DateTime?)[]
        {
            (beforeEpoch, "$[*]", beforeEpoch.AddTicks(-5000)), (leapDay, "$[*]", leapDay.AddTicks(5000)),
            (null, "$[*]", empty), (leapDay, "strict $[2]", error),
            (leapDay, "$[0,0,0].size()", new DateTime(2001, 1, 1))
        })
        {
            var actual = template.Bind(ParameterValues.Empty.With(source, value).With(selector, selection)).Single(session);
            if (actual != expected || actual is { Kind: not DateTimeKind.Unspecified })
                throw new InvalidDataException("A rebound temporal input lost its precision, kind or selected outcome.");
        }

        // The generated binding must leave an outer fallback column's qualifier visible.
        var date = Sql.Param("date", SqlTypes.NullableDate);
        var fallback = Sql.Select(Sql.Literal((DateOnly?)new DateOnly(1980, 1, 1)).As("v")).AsTable("f");
        var member = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("date"), Sql.Value(date))).NullOnNull();
        var day = Sql.JsonValue(member, path).Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(fallback.Column("v", SqlTypes.NullableDate)).ErrorOnError();
        var dateTemplate = SqlRenderer.Render(Sql.Select(day).From(fallback), profile);
        var observed = new DateOnly(2024, 2, 29);
        foreach (var (value, selection, expected) in new (DateOnly?, string, DateOnly?)[]
        {
            (observed, "$.date", observed), (null, "$.date", null), (observed, "$.absent", new DateOnly(1980, 1, 1))
        })
        {
            if (dateTemplate.Bind(ParameterValues.Empty.With(date, value).With(selector, selection)).Single(session) != expected)
                throw new InvalidDataException("A bound date changed JSON null, a selected member or the outer fallback.");
        }
    }

    private static async Task StoredTemporalColumns(OrmSession session, MySqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE json_calendar_times(id INT PRIMARY KEY, stamp DATETIME(6), clock TIME(6)); " +
            "INSERT INTO json_calendar_times VALUES(1,'2024-02-29 23:59:59.999999','12:34:56.123500')," +
            "(2,'9999-12-31 23:59:59.999999','23:59:59.999999'),(3,NULL,NULL)";
        await command.ExecuteNonQueryAsync();
        try
        {
            var table = Table.Define(Sql.Name("json_calendar_times"));
            var stamp = table.Column("stamp", SqlTypes.NullableTimestamp);
            DateOnly? missing = new DateOnly(1990, 1, 1);
            foreach (var operation in new[]
            {
                Sql.JsonValue(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("stamp"), stamp)).AbsentOnNull(), Sql.Value("$.stamp")),
                Sql.JsonQuery(Sql.JsonArray(stamp).AbsentOnNull(), Sql.Value("$[*]"))
            })
            {
                var field = operation.Returning(SqlTypes.NullableDate).DefaultOnEmpty(Sql.Literal(missing)).ErrorOnError();
                var rows = await Sql.Select(field).From(table).OrderBy(table.Column("id", SqlTypes.Int32).Asc()).ToListAsync(session);
                if (!rows.SequenceEqual(new DateOnly?[] { new(2024, 2, 29), new(9999, 12, 31), missing }))
                    throw new InvalidDataException("A constructed timestamp rounded across midnight or lost the empty outcome.");
            }
            var clock = table.Column("clock", SqlTypes.NullableTime);
            var milliseconds = SqlTypes.Define<TimeOnly?>(SqlTypes.NullableTime.Descriptor with { Facets = new(Precision: 3) });
            TimeOnly? errorTime = new TimeOnly(2, 2, 2), emptyTime = new TimeOnly(1, 1, 1);
            var rounded = new TimeOnly(12, 34, 56, 124);
            var selector = Sql.Value("$[0]");
            var order = table.Column("id", SqlTypes.Int32).Asc();
            foreach (var (operation, expected) in new[]
            {
                (Sql.JsonQuery(Sql.JsonArray(clock).AbsentOnNull(), selector), new TimeOnly?[] { rounded, errorTime, emptyTime }),
                (Sql.JsonValue(Sql.JsonArray(clock).NullOnNull(), selector), new TimeOnly?[] { rounded, errorTime, null }),
                (Sql.JsonValue(Sql.JsonArray(stamp).AbsentOnNull(), selector), new[] { errorTime, errorTime, emptyTime }),
                (Sql.JsonQuery(Sql.JsonArray(stamp).NullOnNull(), selector), new[] { errorTime, errorTime, errorTime })
            })
            {
                var field = operation.Returning(milliseconds).DefaultOnEmpty(Sql.Literal(emptyTime, milliseconds))
                    .DefaultOnError(Sql.Literal(errorTime, milliseconds));
                var rows = await Sql.Select(field).From(table).OrderBy(order).ToListAsync(session);
                if (!rows.SequenceEqual(expected))
                    throw new InvalidDataException("The stored local clock changed rounding, timestamp syntax, or the selected fallback.");
            }
            command.CommandText = "UPDATE json_calendar_times SET clock=CASE id WHEN 1 THEN '-00:00:01' WHEN 2 THEN '25:00:00' END";
            await command.ExecuteNonQueryAsync();
            var bounded = Sql.JsonValue(Sql.JsonArray(clock).NullOnNull(), selector).Returning(SqlTypes.NullableTime)
                .DefaultOnError(Sql.Literal(errorTime));
            var boundedRows = await Sql.Select(bounded).From(table).OrderBy(order).ToListAsync(session);
            if (!boundedRows.SequenceEqual(new[] { errorTime, errorTime, null }))
                throw new InvalidDataException("A stored duration outside the clock domain reached the time reader.");
        }
        finally
        {
            command.CommandText = "DROP TEMPORARY TABLE json_calendar_times";
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task StoredTimestampResults(OrmSession session, MySqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE json_timestamp_results(id INT PRIMARY KEY, stamp DATETIME(6), day DATE, clock TIME); " +
            "INSERT INTO json_timestamp_results VALUES(1,'1999-12-31 23:59:59.500000','1999-12-31','23:59:59')," +
            "(2,'2000-01-01 00:00:00.500000','2000-01-01','00:00:00')," +
            "(3,'9999-12-31 23:59:59.999999','9999-12-31','23:59:59'),(4,NULL,NULL,NULL)";
        await command.ExecuteNonQueryAsync();
        try
        {
            var table = Table.Define(Sql.Name("json_timestamp_results"));
            var stamp = table.Column("stamp", SqlTypes.NullableTimestamp);
            var clock = table.Column("clock", SqlTypes.NullableTime);
            var day = table.Column("day", SqlTypes.NullableDate);
            var seconds = SqlTypes.Define<DateTime?>(SqlTypes.NullableTimestamp.Descriptor with { Facets = new(Precision: 0) });
            DateTime? missing = new DateTime(1980, 1, 1), error = new DateTime(1990, 1, 1);
            var selector = Sql.Value("$[0]");
            var order = table.Column("id", SqlTypes.Int32).Asc();
            DateOnly? errorDay = new DateOnly(1990, 1, 1), emptyDay = new DateOnly(1980, 1, 1);
            var missingDay = Sql.JsonValue(Sql.JsonArray(clock).NullOnNull(), selector).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(emptyDay)).DefaultOnError(Sql.Literal(errorDay));
            var days = await Sql.Select(missingDay).From(table).OrderBy(order).ToListAsync(session);
            if (!days.SequenceEqual(new[] { errorDay, errorDay, errorDay, null }))
                throw new InvalidDataException("A clock-only JSON value supplied a calendar day or lost SQL NULL.");
            TimeOnly? errorClock = new TimeOnly(2, 2, 2), emptyClock = new TimeOnly(1, 1, 1);
            var missingClock = Sql.JsonQuery(Sql.JsonArray(day).AbsentOnNull(), selector).Returning(SqlTypes.NullableTime)
                .DefaultOnEmpty(Sql.Literal(emptyClock)).DefaultOnError(Sql.Literal(errorClock));
            var clocks = await Sql.Select(missingClock).From(table).OrderBy(order).ToListAsync(session);
            if (!clocks.SequenceEqual(new[] { errorClock, errorClock, errorClock, emptyClock }))
                throw new InvalidDataException("A date-only JSON query supplied a clock or lost its empty outcome.");
            foreach (var (operation, expected) in new[]
            {
                (Sql.JsonValue(Sql.JsonArray(stamp).AbsentOnNull(), selector),
                    new DateTime?[] { new(1999, 12, 31, 23, 59, 59), new(2000, 1, 1, 0, 0, 1), error, missing }),
                (Sql.JsonQuery(Sql.JsonArray(day).AbsentOnNull(), Sql.Value("$[*]")),
                    new DateTime?[] { new(1999, 12, 31), new(2000, 1, 1), new(9999, 12, 31), missing }),
                (Sql.JsonValue(Sql.JsonArray(clock).NullOnNull(), selector), new[] { error, error, error, null })
            })
            {
                var field = operation.Returning(seconds).DefaultOnEmpty(Sql.Literal(missing, seconds)).DefaultOnError(Sql.Literal(error, seconds));
                var rows = await Sql.Select(field).From(table).OrderBy(table.Column("id", SqlTypes.Int32).Asc()).ToListAsync(session);
                if (!rows.SequenceEqual(expected) || rows.Any(value => value is { Kind: not DateTimeKind.Unspecified }))
                    throw new InvalidDataException("A constructed local timestamp changed its precision, kind, or conversion outcome.");
            }
        }
        finally
        {
            command.CommandText = "DROP TEMPORARY TABLE json_timestamp_results";
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task ConstructedTemporalQuery(OrmSession session)
    {
        var path = Sql.Literal("$[0]");
        var leap = new DateOnly(2024, 2, 29);
        var midnight = new TimeOnly(0, 0, 0, 0, 1);
        var local = leap.ToDateTime(new TimeOnly(23, 59, 59, 999, 999));
        var date = Sql.JsonQuery(Sql.JsonArray(Sql.Value<DateOnly?>(leap)), path).Returning(SqlTypes.Date);
        var clock = Sql.JsonQuery(Sql.JsonArray(Sql.Value<TimeOnly?>(midnight)), path).WithUnconditionalWrapper()
            .Returning(SqlTypes.NullableTime);
        var stamp = Sql.JsonQuery(Sql.JsonArray(Sql.Value(local)), path).Returning(SqlTypes.Timestamp);
        var jsonNull = Sql.JsonArray(Sql.Value((DateOnly?)null)).NullOnNull();
        var empty = Sql.JsonArray(Sql.Value((DateOnly?)null)).AbsentOnNull();
        var fallback = Sql.Value<DateOnly?>(leap);
        if (await Sql.Select(date).SingleAsync(session) != leap ||
            await Sql.Select(clock).SingleAsync(session) != midnight ||
            await Sql.Select(stamp).SingleAsync(session) != local ||
            await Sql.Select(Sql.JsonQuery(jsonNull, path).Returning(SqlTypes.NullableDate)
                .DefaultOnError(fallback).ErrorOnEmpty()).SingleAsync(session) != leap ||
            await Sql.Select(Sql.JsonQuery(empty, path).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(fallback).ErrorOnError()).SingleAsync(session) != leap)
            throw new Exception("Constructed temporal JSON_QUERY changed the calendar, microseconds or selected outcome.");
        try
        {
            _ = await Sql.Select(Sql.JsonQuery(jsonNull, path).Returning(SqlTypes.Date).NullOnError()).SingleAsync(session);
            throw new Exception("A required date accepted a SQL NULL projection.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-003" && error.Operation == "Read") { }

        try
        {
            _ = await Sql.Select(Sql.JsonQuery(jsonNull, path).Returning(SqlTypes.NullableDate).ErrorOnError()).SingleAsync(session);
            throw new Exception("Temporal JSON_QUERY ignored ERROR ON ERROR for JSON null.");
        }
        catch (MySqlConnector.MySqlException error) when (error.Number == 1242 && error.SqlState == "21000") { }
    }
}
