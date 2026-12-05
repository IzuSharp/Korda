using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonFrozenUtcTests
{
    internal static void Run(OrmSession session, SqlProfile profile)
    {
        var source = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var selector = Sql.Param("selector", SqlTypes.Text);
        var empty = new DateTimeOffset(2006, 2, 3, 0, 0, 0, TimeSpan.Zero);
        var error = empty.AddDays(1);
        var midnight = new DateTimeOffset(2000, 2, 29, 0, 0, 0, TimeSpan.Zero);
        foreach (bool captured in new[] { false, true })
        foreach (bool query in new[] { false, true })
        {
            var path = captured ? Sql.Value(selector) : Sql.Literal("$.v");
            var field = query ? Sql.JsonQuery(Sql.Value(source), path).WithUnconditionalWrapper() : Sql.JsonValue(Sql.Value(source), path);
            var target = SqlTypes.NullableTimestampTz.Precision(3);
            var instant = field.Returning(target)
                .DefaultOnEmpty(Sql.Literal((DateTimeOffset?)empty, target)).DefaultOnError(Sql.Literal((DateTimeOffset?)error, target));
            var plan = SqlRenderer.Render(Sql.Select(instant), profile);
            var required = SqlRenderer.Render(Sql.Select(field.Returning(SqlTypes.TimestampTz)), profile);
            foreach (var (text, key, expected) in new (string?, string, DateTimeOffset?)[]
            {
                (null, "$.v", null), ("{}", "$.v", empty), ("""{"v":null}""", "$.v", query ? error : null),
                ("""{"v":false}""", "$.v", error),
                ("""{"v":"2000-02-29T05:45:00.123500+05:45"}""", "$.v", midnight.AddMilliseconds(124)),
                ("""{"v":"2000-02-28 19:30:00.123499-0430"}""", "$.v", midnight.AddMilliseconds(123)),
                ("""{"v":"2000-02-29T05:45:30.123500+05:45:30"}""", "$.v", midnight.AddMilliseconds(124)),
                ("""{"v":"2000-02-28T19:29:45-04:30:15"}""", "$.v", midnight),
                ("""{"v":"2000-02-29T15:59:59+15:59:59"}""", "$.v", midnight),
                ("""{"v":"2000-02-29T00:42:00+000042"}""", "$.v", midnight),
                ("""{"v":"1970-01-01T00:00:00-00:00:01"}""", "$.v", DateTimeOffset.UnixEpoch.AddSeconds(1)),
                ("""{"v":"2000-02-29T00:00:00+054530"}""", "$.v", error),
                ("""{"v":"2000-02-29T00:00:00-00:00:60"}""", "$.v", error),
                ("""{"v":"1999-01-01T00:00:00.123500Z"}""", "$.v", new DateTimeOffset(1999,1,1,0,0,0,TimeSpan.Zero).AddMilliseconds(123)),
                ("""{"v":"2020-02-30 12:13:14.123456+00"}""", "$.v", error),
                ("""{"v":"now","v":"2000-02-29 00:00:00.000000+00"}""", "$.v", midnight),
                ("""{"v":"2000-02-29 00:00:00.000000+00","next":[{"t":"2000-03-01 00:00:00Z"}]}""",
                    "$.next[0].t", captured ? midnight.AddDays(1) : midnight)
            })
                if (plan.Bind(Values(text, key)).Single(session) != expected)
                    throw new InvalidDataException("The selected UTC value, rounded clock or SQL/JSON outcome changed.");
            var projection = required.Bind(Values("""{"v":"2000-02-29 00:00:00.000000+00"}""", "$.v")).Single(session);
            if (projection != midnight) throw new InvalidDataException("The required UTC receiver lost its checked value.");
            var nullResult = required.Bind(Values(null, "$.v"));
            try { nullResult.Single(session); throw new InvalidDataException("A required UTC projection returned SQL NULL."); }
            catch (KordaOrmException ex) when (ex.Code == "KORM-MAP-003" && ex.Operation == "Read") { }

            foreach (var (token, reason) in new[] { ("now", "transaction-start"), ("2000-01-01", "session-zone"),
                ("04/05/2001 06:07:08+00", "date-order"), ("2000-07-01 00:00:00 America/New_York", "zone-rules") })
            {
                try { plan.Bind(Values("{\"v\":\"" + token + "\"}", "$.v")); throw new InvalidDataException("The missing UTC context was ignored."); }
                catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" &&
                    ex.Operation == "document.mysql-family.json-path.temporal-" + reason) { }
            }
            foreach (var token in new[] { "epoch", "2038-01-19T03:14:07.499999Z", "2038-01-19T03:14:08.499999+00:00:01" })
            {
                var command = plan.Bind(Values("{\"v\":\"" + token + "\"}", "$.v"));
                try { command.Single(session); throw new InvalidDataException("A UTC result outside the wire was read."); }
                catch (KordaOrmException ex) when (ex.Code == "KORM-TYPE-005" && ex.Operation == "Read" && ex.ColumnOrdinal == 0) { }
            }
            var invalidInput = plan.Bind(Values("""{"v":"now","sibling":1e131072}""", "$.v"));
            try { invalidInput.Single(session); throw new InvalidDataException("An invalid JSONB sibling was ignored."); }
            catch (MySqlException ex) when (ex.SqlState == "22003") { }

            ParameterValues Values(string? text, string key)
            {
                var result = ParameterValues.Empty.With(source, text is null ? (JsonText?)null : Sql.Json(text));
                return captured ? result.With(selector, key) : result;
            }
        }
    }

    internal static void StoredTypeNames(MySqlConnection connection, OrmSession session, SqlProfile profile)
    {
        var table = Table.Define(Sql.Name("stored_utc_types")).As("status");
        var id = table.Column("id", SqlTypes.Int32);
        var doc = table.Column("payload", Sql.GetDataType<JsonText?>());
        var target = SqlTypes.NullableTimestampTz.Precision(3);
        var fallback = table.Column("fallback", target);
        var path = Sql.Literal("$.type()");
        var fields = new[] { Sql.JsonValue(doc, path), Sql.JsonQuery(doc, path),
            Sql.JsonQuery(doc, path).WithConditionalWrapper(), Sql.JsonQuery(doc, path).WithUnconditionalWrapper() };
        // The integer array is constructed from a typed database column, including SQL NULL.
        // Its one element always fits the physical packet and the JSONB numeric domain.
        using (var create = connection.CreateCommand())
        {
            create.CommandText = "CREATE TEMPORARY TABLE typed_utc_items(id INT PRIMARY KEY,item BIGINT NULL); " +
                "INSERT INTO typed_utc_items VALUES (1,NULL),(2,-9223372036854775808),(3,9223372036854775807)";
            create.ExecuteNonQuery();
        }
        var items = Table.Define(Sql.Name("typed_utc_items")).As("t");
        var numbers = Sql.JsonArray(items.Column("item", SqlTypes.NullableInt64));
        var utc = new DateTimeOffset(2004, 5, 6, 0, 0, 0, TimeSpan.Zero);
        foreach (var receiver in new[] { Sql.JsonValue(numbers, path), Sql.JsonQuery(numbers, path).WithUnconditionalWrapper() })
        {
            var result = receiver.Returning(target).ErrorOnEmpty().DefaultOnError(Sql.Literal((DateTimeOffset?)utc, target));
            var values = Sql.Select(result).From(items).ToList(session);
            if (!values.SequenceEqual(new DateTimeOffset?[] { utc, utc, utc }))
                throw new InvalidDataException("The type of a row's integer array did not select the UTC conversion fallback.");
        }
        var captured = Sql.Param("root_integer", SqlTypes.NullableInt64);
        var pair = Sql.JsonArray(items.Column("item", SqlTypes.NullableInt64), Sql.Value(captured));
        var typedPair = Sql.JsonValue(pair, path).Returning(target)
            .ErrorOnEmpty().DefaultOnError(Sql.Literal((DateTimeOffset?)utc, target));
        var pairPlan = SqlRenderer.Render(Sql.Select(typedPair).From(items), profile);
        if (!pairPlan.Parameters.Select(p => p.Slot).SequenceEqual([captured.Id]) ||
            !pairPlan.Bind(ParameterValues.Empty.With(captured, (long?)null)).ToList(session)
                .SequenceEqual(Enumerable.Repeat<DateTimeOffset?>(utc, 3)))
            throw new InvalidDataException("A mixed captured/column array changed its SQL/JSON type or lost the capture.");
        if (profile.Family == DatabaseFamily.MySql)
        {
            foreach (var (i, field) in fields.Index())
            {
                string operation = i == 0 ? "document.mysql.json-value.temporal-domain" : "document.json-table-path.returning";
                var query = Sql.Select(field.Returning(target).NullOnError()).From(table);
                try { SqlRenderer.Render(query, profile); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == operation) { continue; }
                throw new InvalidDataException("An unchecked MySQL binary JSON column produced a UTC plan.");
            }
            return;
        }

        using var setup = connection.CreateCommand();
        setup.CommandText = "CREATE TEMPORARY TABLE stored_utc_types(id INT PRIMARY KEY, payload JSON, fallback DATETIME(6))";
        setup.ExecuteNonQuery();
        setup.CommandText = "INSERT INTO stored_utc_types VALUES (@id,@doc,DATE_ADD('2005-03-01',INTERVAL @id DAY))";
        var index = setup.Parameters.Add("@id", MySqlDbType.Int32);
        var value = setup.Parameters.Add("@doc", MySqlDbType.LongText);
        var documents = new List<(string? Text, bool InvalidInput)>
        {
            (null, false), ("null", false), ("false", false), ("{}", false), ("\"2000-02-29T05:45:30Z\"", false),
            ("""{"n":"1e999999"}""", false), ("""{"n":"\u0000"}""", true), ("""{"n":"\\u0000"}""", false),
            ("{\"padding\":\"" + new string('x', 70_000) + "\",\"n\":\"\\u0000\"}", true)
        };
        documents.Add(("""{"n":1e131072,"n":1}""", true));
        string tokens = string.Join(',', Enumerable.Repeat("1", 1200));
        documents.Add(("[" + tokens + ",0e-16383]", false));
        documents.Add(("[" + tokens + ",[0e-16384]]", true));
        for (int i = 0; i < documents.Count; i++)
        {
            index.Value = i;
            value.Value = (object?)documents[i].Text ?? DBNull.Value;
            setup.ExecuteNonQuery();
        }

        foreach (var field in fields)
        {
            var converted = field.Returning(target).ErrorOnEmpty().DefaultOnError(fallback);
            var query = Sql.Select(converted).From(table);
            for (int i = 0; i < documents.Count; i++)
            {
                var selected = query.Where(id.Eq(Sql.Literal(i)));
                if (documents[i].InvalidInput)
                {
                    try { selected.Single(session); throw new InvalidDataException("Invalid stored JSONB input reached the UTC fallback."); }
                    catch (MySqlException error) when (error.SqlState == "22003") { }
                }
                else
                {
                    DateTimeOffset? expected = i == 0 ? null : new DateTimeOffset(2005, 3, 1, 0, 0, 0, TimeSpan.Zero).AddDays(i);
                    if (selected.Single(session) != expected)
                        throw new InvalidDataException($"Incorrect stored type-name UTC fallback on row {i}.");
                }
            }
            var fail = Sql.Select(field.Returning(target).NullOnEmpty().ErrorOnError()).From(table);
            if (fail.Where(id.Eq(0)).Single(session) is not null) throw new InvalidDataException("SQL NULL evaluated the conversion error.");
            try { fail.Where(id.Eq(1)).Single(session); throw new InvalidDataException("ERROR ON ERROR accepted JSON null's type name."); }
            catch (MySqlException ex) when (ex.SqlState is "22003" or "21000") { }
        }
    }
}
