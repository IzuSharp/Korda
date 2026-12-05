using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonFrozenTemporalTests
{
    private static void CheckStoredCalendarSource(OrmSession session, SqlProfile profile)
    {
        var table = Table.Define(Sql.Name("stored_calendar_source"));
        var document = table.Column("document", Sql.GetDataType<JsonText?>());
        var member = Sql.JsonValue(document, Sql.Literal("$.v")).Returning(SqlTypes.NullableDate);
        var fallback = table.Column("fallback", SqlTypes.NullableDate);
        var rowDefault = member.DefaultOnEmpty(fallback).DefaultOnError(fallback);
        var selection = Sql.Select(rowDefault).From(table);
        foreach (var query in new[] { Sql.Select(member.NullOnError()).From(table), selection,
            selection.Where(document.IsNotNull()), selection.Where(fallback.IsNull()) })
        {
            try
            {
                SqlRenderer.Render(query, profile);
                throw new InvalidDataException("The native DATE coercion admitted an unconstrained stored JSON scalar.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.mysql-family.json-path.temporal-domain") { }
        }
        void Execute(string sql) => SqlTemplates.DeclareMutation(sql, profile, []).Bind(ParameterValues.Empty).Execute(session);
        Execute("CREATE TEMPORARY TABLE stored_calendar_source (document JSON, fallback DATE)");
        Execute("""INSERT INTO stored_calendar_source VALUES ('{"v":"now"}','1990-01-01'),(NULL,'1991-01-01')""");
        var skipped = Sql.Select(rowDefault).From(table).Where(Sql.False());
        var onlyNull = Sql.Select(rowDefault).From(table).Where(document.IsNull());
        if (SqlRenderer.RenderAndBind(onlyNull, profile).Single(session) is not null)
            throw new InvalidDataException("A stored SQL NULL reached its date fallback.");
        if (SqlRenderer.RenderAndBind(skipped, profile).ToList(session).Count != 0)
            throw new InvalidDataException("The unvisited stored DATE projection evaluated a row.");
    }

    private static void CheckTableDate(OrmSession session, SqlProfile profile)
    {
        void Execute(string sql) => SqlTemplates.DeclareMutation(sql, profile, []).Bind(ParameterValues.Empty).Execute(session);
        Execute("CREATE TEMPORARY TABLE frozen_date_rows (empty_day DATE, error_day DATE)");
        var table = Table.Define(Sql.Name("frozen_date_rows")).As("j");
        var input = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var member = Sql.JsonQuery(Sql.Value(input), Sql.Literal("$.day")).WithoutWrapper()
            .Returning(SqlTypes.NullableDate).DefaultOnEmpty(table.Column("empty_day", SqlTypes.NullableDate))
            .DefaultOnError(table.Column("error_day", SqlTypes.NullableDate));
        var required = SqlRenderer.Render(Sql.Select(Sql.JsonQuery(Sql.Value(input), Sql.Literal("$.day")).WithoutWrapper()
            .Returning(SqlTypes.NullableDate).ErrorOnEmpty().ErrorOnError()).From(table), profile);
        var query = Sql.Select(member).From(table);
        var plan = SqlRenderer.Render(query, profile);
        ParameterValues Values(string? json) => ParameterValues.Empty.With(input, json is null ? (JsonText?)null : Sql.Json(json));
        var leap = Values("""{"day":"2024-02-29","unused":"now"}""");
        var relative = Values("""{"day":"now"}""");
        var invalid = Values("""{"day":"now","unused":1e131072}""");
        if (plan.Bind(leap).ToList(session).Count != 0 || plan.Bind(invalid).ToList(session).Count != 0)
            throw new InvalidDataException("An empty table evaluated the DATE projection.");
        if (required.Bind(Values("{}")).ToList(session).Count != 0)
            throw new InvalidDataException("An empty table invoked the unselected ERROR ON EMPTY branch.");
        try
        {
            plan.Bind(relative);
            throw new InvalidDataException("An unknown table cardinality admitted a relative date.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
            error.Operation == "document.mysql-family.json-path.temporal-domain") { }

        Execute("INSERT INTO frozen_date_rows VALUES ('1990-01-02','1992-01-02')");
        if (plan.Bind(leap).Single(session) != new DateOnly(2024, 2, 29))
            throw new InvalidDataException("The absolute JSON date changed.");
        Execute("INSERT INTO frozen_date_rows VALUES ('1991-03-04','1993-03-04')");
        foreach (var (json, expected) in new (string?, DateOnly?[])[]
        {
            ("""{"other":"now"}""", [new(1990, 1, 2), new(1991, 3, 4)]),
            ("""{"day":null}""", [new(1992, 1, 2), new(1993, 3, 4)]),
            ("""{"day":[["2024-02-29"]]}""", [new(2024, 2, 29), new(2024, 2, 29)]),
            (null, [null, null])
        })
        {
            if (!plan.Bind(Values(json)).ToList(session).Order().SequenceEqual(expected) ||
                !FrozenTableDateQuery.Read(session, json is null ? null : Sql.Json(json)).Order().SequenceEqual(expected))
                throw new InvalidDataException("The DATE result lost its row-specific fallback or SQL null.");
        }
        try
        {
            required.Bind(Values("{}")).ToList(session);
            throw new InvalidDataException("ERROR ON EMPTY did not run for a visited table row.");
        }
        catch (MySqlException error) when (profile.Family == DatabaseFamily.MySql
            ? error.Number == 3966 && error.SqlState == "22035" : error.Number == 1242 && error.SqlState == "21000") { }
        if (SqlRenderer.Render(query.Where(Sql.False()), profile).Bind(relative).ToList(session).Count != 0)
            throw new InvalidDataException("A skipped DATE projection evaluated its document.");
        try
        {
            plan.Bind(invalid).ToList(session);
            throw new InvalidDataException("The original JSON document contained an out-of-range number.");
        }
        catch (MySqlException error) when (error.SqlState == "22003") { }
    }

    private static void CheckStoredDatePath(OrmSession session, SqlProfile profile)
    {
        void Execute(string sql) => SqlTemplates.DeclareMutation(sql, profile, []).Bind(ParameterValues.Empty).Execute(session);
        Execute("CREATE TEMPORARY TABLE stored_date_paths (selector VARCHAR(255), empty_day DATE, error_day DATE)");
        var document = Sql.Json("""{"v":"now","v":"2024-02-29","arr":[2024060e-3,20240229.0],"n":null,"flag":true}""");
        var invalid = Sql.Json("""{"v":"2024-02-29","other":1e131072}""");
        if (StoredPathDateQuery.Read(session, invalid).Count != 0)
            throw new InvalidDataException("A DATE projection evaluated its document before visiting a row.");
        Execute("INSERT INTO stored_date_paths VALUES ('$.v',NULL,NULL),('$.arr[0]',NULL,NULL)," +
            "('$.arr[1]',NULL,'1991-01-01'),('$.missing','1992-02-02',NULL),('$.n',NULL,'1993-03-03')," +
            "('$.flag',NULL,'1994-04-04'),('$.arr[*]',NULL,'1995-05-05'),('$.arr.size()',NULL,'1996-06-06')," +
            "(NULL,NULL,'1997-07-07'),('$',NULL,'1998-08-08')");
        DateOnly?[] expected = [null, new(1991,1,1), new(1992,2,2), new(1994,4,4), new(1995,5,5),
            new(1996,6,6), new(1997,7,7), new(1998,8,8), new(2024,2,29), new(2024,2,29)];
        var rows = StoredPathDateQuery.Read(session, document).Order().ToArray();
        if (!rows.SequenceEqual(expected))
            throw new InvalidDataException("Stored DATE selectors changed a conversion, cardinality or row fallback: " + string.Join(", ", rows));
        if (StoredPathDateQuery.Read(session, null).Any(row => row.HasValue))
            throw new InvalidDataException("A SQL NULL document reached a row fallback.");
        try
        {
            StoredPathDateQuery.Read(session, invalid);
            throw new InvalidDataException("A visited DATE projection accepted an out-of-range JSON number.");
        }
        catch (MySqlException error) when (error.SqlState == "22003") { }
        var table = Table.Define(Sql.Name("stored_date_paths")).As("paths");
        var source = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var field = Sql.JsonValue(Sql.Value(source), table.Column("selector", SqlTypes.Text)).Returning(SqlTypes.NullableDate);
        var query = Sql.Select(field).From(table);
        var relative = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"now"}"""));
        if (SqlRenderer.Render(query.Where(Sql.False()), profile).Bind(relative).ToList(session).Count != 0 ||
            SqlRenderer.Render(query.Limit(Sql.Literal(0)), profile).Bind(relative).ToList(session).Count != 0)
            throw new InvalidDataException("A skipped stored path evaluated its input.");
        var dates = ParameterValues.Empty.With(source, (JsonText?)document);
        if (SqlRenderer.RenderAndBind(query.Limit(0), profile, dates).ToList(session).Count != 0)
            throw new InvalidDataException("The captured zero row limit returned a DATE.");
        var filtered = query.Where(table.Column("selector", SqlTypes.Text).Eq(Sql.Literal("$.not-in-table")))
            .OrderBy(table.Column("selector", SqlTypes.Text).Asc());
        if (SqlRenderer.Render(filtered, profile).Bind(ParameterValues.Empty.With(source, (JsonText?)invalid)).ToList(session).Count != 0)
            throw new InvalidDataException("An unvisited filtered row evaluated its frozen document.");
        foreach (string json in new[] { """{"v":"now"}""", """{"v":0.001}""", """{"v":"0999-12-31"}""" })
        {
            try
            {
                StoredPathDateQuery.Read(session, Sql.Json(json));
                throw new InvalidDataException("The row-selected DATE consumed an unproved document.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.mysql-family.json-path.temporal-domain") { }
        }
        Execute("DELETE FROM stored_date_paths");
        Execute("INSERT INTO stored_date_paths VALUES ('$',NULL,'1992-01-01'),('$[0]',NULL,'1993-01-01')," +
            "('$.missing','1994-01-01',NULL),('$.size()',NULL,'1995-01-01'),(NULL,NULL,'1996-01-01')");
        DateOnly? leap = new(2024, 2, 29);
        foreach (string json in new[] { "\"2024-02-29\"", """[[["2024-02-29"]]]""", "2024060e-3", "[[20240229]]" })
        {
            DateOnly?[] values = [new(1994, 1, 1), new(1995, 1, 1), new(1996, 1, 1), leap, leap];
            if (!StoredPathDateQuery.ReadQuery(session, Sql.Json(json)).Order().SequenceEqual(values))
                throw new InvalidDataException("JSON_QUERY changed a nested singleton date, row fallback or NULL path.");
        }
        foreach (string json in new[] { """{"v":"2024-02-29"}""", """["2024-02-29","2024-03-01"]""" })
        {
            try
            {
                StoredPathDateQuery.ReadQuery(session, Sql.Json(json));
                throw new InvalidDataException("A stored QUERY path admitted an unproved serialized object or array.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.mysql-family.json-path.temporal-domain") { }
        }
    }

    internal static void Run(OrmSession session, SqlProfile profile)
    {
        CheckStoredCalendarSource(session, profile);
        CheckTableDate(session, profile);
        if (profile.Family == DatabaseFamily.MySql) CheckStoredDatePath(session, profile);
        JsonFrozenUtcTests.Run(session, profile);
        var source = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var selector = Sql.Param("selector", SqlTypes.Text);
        var document = Sql.Value(source);
        DateOnly? empty = new(1991, 1, 1), error = new(1992, 1, 1), leap = new(2024, 2, 29);
        string padding = new('x', 70000);
        foreach (bool dynamicPath in new[] { false, true })
        {
            var path = dynamicPath ? Sql.Value(selector) : Sql.Literal("$.v");
            var field = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var template = SqlRenderer.Render(Sql.Select(field), profile);
            foreach (var (text, member, expected) in new (string?, string, DateOnly?)[]
            {
                ("{\"pad\":\"" + padding + "\",\"v\":\"2024-02-29\"}", "$.v", leap),
                (null, "$.v", null), ("{}", "$.v", empty), ("""{"v":null}""", "$.v", error),
                ("""{"v":"now","v":"2024-02-29"}""", "$.v", leap),
                ("""{"v":"2024-02-30"}""", "$.v", error), ("""{"v":"0999-12-31"}""", "$.v", error),
                ("""{"v":"2024-02-29","nested":[{"day":"2000-03-02"}]}""", "$.nested[0].day",
                    dynamicPath ? new DateOnly(2000, 3, 2) : leap)
            })
            {
                var values = ParameterValues.Empty.With(source, text is null ? (JsonText?)null : Sql.Json(text));
                if (dynamicPath) values = values.With(selector, member);
                if (template.Bind(values).Single(session) != expected)
                    throw new InvalidDataException($"The checked date at {member} changed its selected value or outcome.");
            }
            var relative = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"now"}"""));
            var bad = ParameterValues.Empty.With(source, (JsonText?)Sql.Json(
                "{\"v\":\"now\",\"pad\":\"" + padding + "\",\"bad\":1e131072}"));
            if (dynamicPath)
            {
                relative = relative.With(selector, "$.v");
                bad = bad.With(selector, "$.v");
            }
            var retained = SqlRenderer.Render(Sql.Select(field).LimitLiteral(2).Offset(Sql.Literal(0)), profile);
            var absolute = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"2024-02-29"}"""));
            if (dynamicPath) absolute = absolute.With(selector, "$.v");
            if (retained.Bind(absolute).Single(session) != leap)
                throw new InvalidDataException("A constant row window changed the selected absolute date.");
            try
            {
                retained.Bind(relative);
                throw new InvalidDataException("The retained projection lost its transaction clock check.");
            }
            catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                ex.Operation == "document.mysql-family.json-path.temporal-transaction-start") { }
            var selected = Sql.Select(field);
            var catalog = selected.From(Table.Define(Sql.Name("information_schema", "CHARACTER_SETS")));
            foreach (var skipped in new[] { selected.Where(Sql.False()), selected.LimitLiteral(0), catalog.Where(Sql.False()), catalog.LimitLiteral(0) })
            {
                var noRows = SqlRenderer.Render(skipped, profile);
                if (!noRows.Parameters.Any(parameter => parameter.Slot == source.Id) || noRows.Bind(relative).ToList(session).Count != 0 ||
                    noRows.Bind(bad).ToList(session).Count != 0)
                    throw new InvalidDataException("A skipped projection evaluated its frozen JSON input.");
            }
            try
            {
                template.Bind(relative);
                throw new InvalidDataException("Expected the missing transaction-start diagnostic before opening a command.");
            }
            catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                ex.Operation == "document.mysql-family.json-path.temporal-transaction-start") { }
            var invalidInput = template.Bind(bad);
            try
            {
                invalidInput.Single(session);
                throw new InvalidDataException("The unselected invalid number must fail before temporal conversion.");
            }
            catch (MySqlException ex) when (ex.SqlState == "22003") { }
        }
        foreach (bool captured in new[] { false, true })
        {
            var path = captured ? Sql.Value(selector) : Sql.Literal("$.values[*]");
            var query = Sql.JsonQuery(document, path);
            foreach (var expression in new[] { query, query.WithoutWrapper() })
            {
                var field = expression.Returning(SqlTypes.NullableDate)
                    .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
                var template = SqlRenderer.Render(Sql.Select(field), profile);
                ParameterValues Bind(string json)
                {
                    var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json(json));
                    return captured ? values.With(selector, "$.values[*]") : values;
                }
                foreach (var (json, expected) in new (string, DateOnly?)[]
                {
                    ("""{"values":[]}""", empty),
                    ("""{"values":["2024-02-29"],"other":"now"}""", leap),
                    ("""{"values":["now","2024-02-29"]}""", error),
                    ("""{"values":["2024-02-29","now"]}""", error)
                })
                    if (template.Bind(Bind(json)).Single(session) != expected)
                        throw new InvalidDataException("The unwrapped temporal wildcard changed its cardinality outcome.");
                try
                {
                    template.Bind(Bind("""{"values":["now"]}"""));
                    throw new InvalidDataException("A single relative date requires transaction-start context.");
                }
                catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                    ex.Operation == "document.mysql-family.json-path.temporal-transaction-start") { }
            }
        }
        foreach (var (text, path, expected) in new (string, string, DateOnly?)[]
        {
            ("""[{"v":"now"}]""", "strict $.v", error),
            ("""{}""", "strict $.v", error),
            ("""{"v":"2024-02-29"}""", "strict $.v", leap),
            ("""[{"v":"2024-02-29"}]""", "lax $.v", leap),
            ("""{"v":"now","levels":[{"v":"2024-02-29"}]}""", "$.levels[0].v", leap),
            ("""{"levels":[]}""", "strict $.levels[0].v", error),
            ("\"2024-02-29\"", "$[0]", leap),
            ("\"2024-02-29\"", "$", leap)
        })
        {
            var selected = Sql.JsonQuery(document, Sql.Literal(path)).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var plan = SqlRenderer.Render(Sql.Select(selected), profile);
            var parameters = ParameterValues.Empty.With(source, (JsonText?)Sql.Json(text));
            if (plan.Bind(parameters).Single(session) != expected)
                throw new InvalidDataException($"The fixed selector {path} changed its selected date or error branch.");
        }
        foreach (bool capturedPath in new[] { false, true })
        {
            var path = capturedPath ? Sql.Value(selector) : Sql.Literal("$.v");
            var time = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableTime);
            var timestamp = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableTimestamp.Precision(3));
            var timePlan = SqlRenderer.Render(Sql.Select(time), profile);
            var timestampPlan = SqlRenderer.Render(Sql.Select(timestamp), profile);
            var clock = new TimeOnly(12, 13, 14);
            foreach (var (text, micros) in new[] { ("12:13:14", 0), ("12:13:14.1", 100000),
                ("12:13:14.01", 10000), ("12:13:14.12345", 123450) })
            {
                if (timePlan.Bind(Parameters(text)).Single(session) != clock.Add(TimeSpan.FromMicroseconds(micros)))
                    throw new InvalidDataException($"The JSON clock {text} lost fractional precision.");
            }
            foreach (var (text, expected) in new (string, DateTime?)[]
            {
                ("2024-02-29", new(2024, 2, 29)), ("2023-02-29", null),
                ("1999-12-31T23:59:59.9995", new(1999, 12, 31, 23, 59, 59, 999)),
                ("2000-01-01 00:00:00.0005", new(2000, 1, 1, 0, 0, 0, 1))
            })
            {
                if (timestampPlan.Bind(Parameters(text)).Single(session) != expected)
                    throw new InvalidDataException($"The JSON timestamp {text} changed its calendar or PostgreSQL rounding.");
            }

            ParameterValues Parameters(string text)
            {
                var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("{\"v\":\"" + text + "\"}"));
                return capturedPath ? values.With(selector, "$.v") : values;
            }
        }
        foreach (bool captured in new[] { false, true })
        {
            var path = captured ? Sql.Value(selector) : Sql.Literal("$.v");
            var scalar = Sql.JsonValue(document, path).Returning(SqlTypes.NullableDate).NullOnError();
            var plan = SqlRenderer.Render(Sql.Select(scalar), profile);
            foreach (var (token, reason) in new[] { ("now", "transaction-start"), ("today", "transaction-start"),
                ("tomorrow", "transaction-start"), ("yesterday", "transaction-start"), ("01/02/03", "date-order") })
            {
                var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("{\"v\":\"" + token + "\"}"));
                if (captured) values = values.With(selector, "$.v");
                try
                {
                    plan.Bind(values);
                    throw new InvalidDataException($"The missing JSON_VALUE context for {token} went undetected.");
                }
                catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                    ex.Operation == "document.mysql-family.json-path.temporal-" + reason) { }
            }
            var ordinary = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"2024-02-29","unused":"now"}"""));
            if (captured) ordinary = ordinary.With(selector, "$.v");
            if (plan.Bind(ordinary).Single(session) != leap)
                throw new InvalidDataException("An unselected relative date changed the checked VALUE.");
        }
        foreach (bool captured in new[] { false, true })
        {
            var path = captured ? Sql.Value(selector) : Sql.Literal("$.v");
            foreach (bool queryReceiver in new[] { false, true })
            {
                var field = queryReceiver ? Sql.JsonQuery(document, path) : Sql.JsonValue(document, path);
                var calendar = field.Returning(SqlTypes.NullableDate).DefaultOnError(Sql.Literal(error));
                var plan = SqlRenderer.Render(Sql.Select(calendar), profile);
                foreach (var (raw, decoded, serialized) in new (string, DateOnly?, DateOnly?)[]
                {
                    ("""{"v":"\tepoch"}""", new(1970, 1, 1), error),
                    ("""{"v":"2024-02-29\n"}""", leap, error),
                    ("""{"v":"20240229\u000b "}""", leap, leap),
                    ("""{"v":"epoch\u000b"}""", new(1970, 1, 1), error)
                })
                {
                    var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json(raw));
                    if (captured) values = values.With(selector, "$.v");
                    if (plan.Bind(values).Single(session) != (queryReceiver ? serialized : decoded))
                        throw new InvalidDataException("The JSON date receiver changed the interpretation of escaped whitespace.");
                }
                foreach (var (json, reason, serializedNeedsContext) in new[]
                {
                    ("""{"v":"\fnow"}""", "temporal-transaction-start", false),
                    ("""{"v":"today\u000b"}""", "temporal-transaction-start", true),
                    ("""{"v":"now\u000b"}""", "temporal-transaction-start", false),
                    ("""{"v":"01/02/03\u000b"}""", "temporal-date-order", true),
                    ("""{"v":"01/02/03\t"}""", "temporal-date-order", false)
                })
                {
                    var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json(json));
                    if (captured) values = values.With(selector, "$.v");
                    if (queryReceiver && !serializedNeedsContext)
                    {
                        if (plan.Bind(values).Single(session) != error)
                            throw new InvalidDataException("The escaped JSON date must take ON ERROR.");
                        continue;
                    }
                    try
                    {
                        plan.Bind(values);
                        throw new InvalidDataException("PostgreSQL context was required for the selected calendar.");
                    }
                    catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                        ex.Operation == "document.mysql-family.json-path." + reason) { }
                }
                foreach (var (text, expected) in new (string, DateOnly?)[]
                {
                    ("Feb 29 2024", leap), ("29 FEBRUARY 2024", leap), ("3 mar 2000", new(2000, 3, 3)),
                    ("February 29 1900", error), ("Apr 31 2024", error), ("epoch", new(1970, 1, 1)),
                    ("20240229", leap), ("700101", new(1970, 1, 1)), ("~20240229", leap),
                    ("2024.060", leap), ("2023.366", new(2024, 1, 1)), ("2024.000", error),
                    ("2024/2/29", leap), ("2024.2.30", error), ("20240229.0", error)
                })
                {
                    var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("{\"v\":\"" + text + "\"}"));
                    if (captured) values = values.With(selector, "$.v");
                    if (plan.Bind(values).Single(session) != expected)
                        throw new InvalidDataException($"A checked calendar changed {text} for {(captured ? "captured" : "fixed")} selection.");
                }
                foreach (var (number, expected) in new (string, DateOnly?)[]
                {
                    ("20240229", leap), ("2.0240229e7", leap), ("0.20240229e8", leap),
                    ("1e131071", error), ("2147483648.001", error), ("42949692961301", error),
                    ("999.365", error), ("100.060", error), ("9991231", error),
                    ("999.366", new(1000, 1, 1)), ("2024060e-3", leap), ("2.024060e3", leap), ("2023.366", new(2024, 1, 1)),
                    ("2024.367", error), ("-240229", error), ("24022.9e1", leap), ("690101", new(2069, 1, 1)), ("20230229", error),
                    ("20240229.0", error), ("202402290e-1", error), ("2.02402290e7", error)
                })
                {
                    var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("{\"v\":" + number + "}"));
                    if (captured) values = values.With(selector, "$.v");
                    if (plan.Bind(values).Single(session) != expected)
                        throw new InvalidDataException($"The selected JSON number {number} lost its PostgreSQL display scale.");
                }
                var dependent = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":0.001}"""));
                if (captured) dependent = dependent.With(selector, "$.v");
                try
                {
                    plan.Bind(dependent);
                    throw new InvalidDataException("An ordinal date depending on PostgreSQL date order was accepted.");
                }
                catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                    ex.Operation == "document.mysql-family.json-path.temporal-date-order") { }
            }
        }
        foreach (bool captured in new[] { false, true })
        {
            var path = captured ? Sql.Value(selector) : Sql.Literal("$.v");
            var extraction = Sql.JsonQuery(document, path);
            foreach (var query in new[] { extraction, extraction.WithConditionalWrapper(), extraction.WithUnconditionalWrapper() })
            {
                var calendar = query.Returning(SqlTypes.NullableDate).DefaultOnError(Sql.Literal(error));
                var template = SqlRenderer.Render(Sql.Select(calendar), profile);
                foreach (var (text, expected) in new (string, DateOnly?)[]
                {
                    ("""{"v":[["Feb 29 2024"]]}""", leap), ("""{"v":[[[2.0240229e7]]]}""", leap),
                    ("""{"v":[null]}""", error), ("""{"v":[["2024-02-31"]]}""", error)
                })
                {
                    var values = ParameterValues.Empty.With(source, (JsonText?)Sql.Json(text));
                    if (captured) values = values.With(selector, "$.v");
                    if (template.Bind(values).Single(session) != expected)
                        throw new InvalidDataException("A nested singleton changed the selected date or its error outcome.");
                }
            }
        }
        var fractional = Sql.JsonQuery(document, Sql.Literal("$.v")).Returning(SqlTypes.NullableTimestamp.Precision(3));
        var rounded = SqlRenderer.Render(Sql.Select(fractional), profile);
        var midnight = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"2024-02-29 23:59:59.999500"}"""));
        if (rounded.Bind(midnight).Single(session) != new DateTime(2024, 3, 1))
            throw new InvalidDataException("Timestamp rounding lost the carry across a leap day.");
    }
}
