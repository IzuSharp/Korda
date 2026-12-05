using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static void JsonDateMembers(OrmSession session, SqlProfile profile)
    {
        var input = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var document = Sql.Value(input);
        var path = Sql.Literal("$.\"calendar.day\"");
        DateOnly? empty = new(1991, 1, 1), error = new(1992, 1, 1), leap = new(2024, 2, 29);
        SqlTemplates.DeclareMutation("CREATE TEMP TABLE temporal_value_items (id INTEGER, doc TEXT)", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        SqlTemplates.DeclareMutation("""
            INSERT INTO temporal_value_items VALUES
            (1,NULL), (2,'{}'), (3,'{"v":[true]}'), (4,'{"v":[null]}'),
            (5,'{"v":["now"]}'), (6,'{"v":[null,null]}')
            """, profile, []).Bind(ParameterValues.Empty).Execute(session);
        var items = Table.Define(Sql.Name("temporal_value_items"));
        CheckConstructedCalendars(session, items);
        CheckStoredDateColumns(session, profile);
        CheckFrozenDateRowPaths(session, profile);
        SqlTemplates.DeclareMutation("CREATE TEMP TABLE integer_dates (id INTEGER,doc TEXT)", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        SqlTemplates.DeclareMutation("""INSERT INTO integer_dates VALUES (1,'{"v":"240229"}'),(2,'{"v":691231}'),(3,'{"v":100000101}')""", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        var numbers = Table.Define(Sql.Name("integer_dates"));
        var number = numbers.Column("doc", Sql.GetDataType<JsonText?>());
        var numberId = numbers.Column("id", SqlTypes.Int32);
        var integerPath = Sql.Literal("$.v.integer()");
        foreach (var interval in new[] { Sql.JsonValue(number, integerPath).Returning(SqlTypes.NullableDayToSecond),
            Sql.JsonQuery(number, integerPath).Returning(SqlTypes.NullableDayToSecond).WithoutWrapper() })
        {
            var durations = Sql.Select(interval.NullOnError()).From(numbers).OrderBy(numberId.Asc()).ToList(session);
            Check(durations.SequenceEqual(new TimeSpan?[] { TimeSpan.FromSeconds(240229), TimeSpan.FromSeconds(691231),
                TimeSpan.FromSeconds(100000101) }));
        }
        foreach (var integerResult in new[] { Sql.JsonValue(number, integerPath).Returning(SqlTypes.NullableDate),
            Sql.JsonQuery(number, integerPath).Returning(SqlTypes.NullableDate).WithoutWrapper() })
        {
            var integerDates = Sql.Select(integerResult.NullOnError()).From(numbers);
            Check(integerDates.Where(numberId.Lt(Sql.Literal(3))).OrderBy(numberId.Asc()).ToList(session)
                .SequenceEqual(new DateOnly?[] { new(2024, 2, 29), new(2069, 12, 31) }));
            try
            {
                _ = integerDates.Where(numberId.Eq(Sql.Literal(3))).Single(session);
                throw new InvalidOperationException("A PostgreSQL date beyond DateOnly was hidden by NULL ON ERROR.");
            }
            catch (SqliteException ex) when (ex.Message.Contains("integer overflow", StringComparison.OrdinalIgnoreCase)) { }
        }

        SqlTemplates.DeclareMutation("""INSERT INTO integer_dates VALUES (4,'{"v":105960}'),(5,'{"v":235960}'),(6,'{"v":[240229]}')""", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        SqlTemplates.DeclareMutation("""
            INSERT INTO integer_dates VALUES (7,'{"v":922337203685}'), (8,'{"v":922337203686}'), (9,'{"v":9223372036855}')
            """, profile, []).Bind(ParameterValues.Empty).Execute(session);
        var widePath = Sql.Literal("$.v.bigint()");
        foreach (var interval in new[] { Sql.JsonValue(number, widePath).Returning(SqlTypes.NullableDayToSecond),
            Sql.JsonQuery(number, widePath).Returning(SqlTypes.NullableDayToSecond).WithUnconditionalWrapper() })
        {
            var durations = Sql.Select(interval.DefaultOnError(Sql.Literal((TimeSpan?)TimeSpan.FromSeconds(7), SqlTypes.NullableDayToSecond))).From(numbers);
            Check(durations.Where(numberId.Eq(Sql.Literal(7))).Single(session) == TimeSpan.FromTicks(9223372036850000000));
            Check(durations.Where(numberId.Eq(Sql.Literal(9))).Single(session) == TimeSpan.FromSeconds(7));
            try
            {
                _ = durations.Where(numberId.Eq(Sql.Literal(8))).Single(session);
                throw new InvalidOperationException("A valid SQL interval exceeded the CLR result range without a mapping error.");
            }
            catch (KordaOrmException ex) when (ex.Code == "KORM-MAP-002" && ex.ColumnOrdinal == 0) { }
        }
        var clock = Sql.JsonValue(number, integerPath).Returning(SqlTypes.NullableTime.Precision(3)).NullOnError();
        Check(Sql.Select(clock).From(numbers).Where(numberId.Eq(Sql.Literal(4))).Single(session) == new TimeOnly(11, 0));
        try
        {
            _ = Sql.Select(clock).From(numbers).Where(numberId.Eq(Sql.Literal(5))).Single(session);
            throw new InvalidOperationException("The TimeOnly reader accepted PostgreSQL's 24:00 endpoint.");
        }
        catch (KordaOrmException ex) when (ex.Code == "KORM-TYPE-005") { }
        var indexed = Sql.JsonQuery(number, Sql.Literal("strict $.v[0].integer()")).WithUnconditionalWrapper()
            .Returning(SqlTypes.NullableTimestamp.Precision(3)).NullOnError();
        Check(Sql.Select(indexed).From(numbers).Where(numberId.Eq(Sql.Literal(6))).Single(session) ==
            new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified));

        var timestampType = SqlTypes.NullableTimestamp.Precision(3);
        DateTime? timestampError = new DateTime(1980, 1, 1);
        foreach (var op in new[] { Sql.JsonValue(document, path), Sql.JsonQuery(document, path),
            Sql.JsonQuery(document, path).WithUnconditionalWrapper() })
        {
            var boundClock = SqlRenderer.Render(Sql.Select(op.Returning(timestampType)
                .DefaultOnError(Sql.Literal(timestampError, timestampType))), profile);
            DateTime? FromNumber(string token) => boundClock.Bind(ParameterValues.Empty.With(input,
                (JsonText?)Sql.Json("{\"calendar.day\":" + token + "}"))).Single(session);
            Check(FromNumber("2.0240229e7") == new DateTime(2024, 2, 29));
            Check(FromNumber("300.366") == new DateTime(301, 1, 1));
            Check(FromNumber("20240229.0") == timestampError);
            Check(FromNumber("2942770101") == timestampError);
            // SQLite prohibits parameters in view definitions. Install the public SQL with
            // the same document literal to exercise the minimum engine's parser depth.
            var definition = boundClock.Sql.Replace("@p0", """'{"calendar.day":20240229}'""", StringComparison.Ordinal);
            SqlTemplates.DeclareMutation("CREATE TEMP VIEW frozen_numeric_stamp(stamp) AS " + definition, profile, [])
                .Bind(ParameterValues.Empty).Execute(session);
            var view = Table.Define(Sql.Name("frozen_numeric_stamp"));
            Check(Sql.Select(view.Column("stamp", SqlTypes.NullableTimestamp.Precision(3))).From(view).Single(session) ==
                new DateTime(2024, 2, 29));
            SqlTemplates.DeclareMutation("DROP VIEW frozen_numeric_stamp", profile, []).Bind(ParameterValues.Empty).Execute(session);
            try
            {
                _ = FromNumber("294276.366");
                throw new InvalidOperationException("A valid PostgreSQL timestamp outside the CLR calendar selected ON ERROR.");
            }
            catch (SqliteException ex) when (ex.Message.Contains("integer overflow", StringComparison.OrdinalIgnoreCase)) { }
        }

        var stored = items.Column("doc", Sql.GetDataType<JsonText?>());
        foreach (var (selectorText, expected) in new (string, DateOnly?[])[]
        {
            ("$.v[*].type()", [null, empty, error, error, error, error]),
            ("$.v[*]?(@.type() == \"null\")", [null, empty, empty, null, empty, error])
        })
        {
            var result = Sql.JsonValue(stored, Sql.Literal(selectorText)).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var rows = Sql.Select(result).From(items).OrderBy(items.Column("id", SqlTypes.Int32).Asc()).ToList(session);
            Check(rows.SequenceEqual(expected));
        }
        var scalar = Sql.JsonValue(document, path).Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
        var serialized = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
        foreach (var (field, query) in new[] { (scalar, false), (serialized, true) })
        {
            var template = SqlRenderer.Render(Sql.Select(field), profile);
            Check(template.Parameters.Length == 1 && template.Parameters[0].Slot == input.Id);
            foreach (var (text, result) in new (string?, DateOnly?)[]
            {
                (null, null), ("{}", empty), ("""{"calendar.day":null}""", query ? error : null),
                ("""{"calendar.day":"2024-02-29","unused":"now"}""", leap),
                ("""{"calendar.day":"now","calendar.day":"2024-02-29"}""", leap),
                ("""{"calendar.day":[[["2024-02-29"]]]}""", query ? leap : error),
                ("""{"calendar.day":[700101]}""", query ? new DateOnly(1970, 1, 1) : error),
                ("""{"calendar.day":[null]}""", error),
                ("""{"calendar.day":20240229.0}""", error), ("""{"calendar.day":2024.002}""", new DateOnly(2024, 1, 2)),
                ("""{"calendar.day":1e131071}""", error), ("""{"calendar.day":2147483648.001}""", error),
                ("""{"calendar.day":42949692961301}""", error),
                ("""{"calendar.day":300.060}""", new DateOnly(300, 3, 1)),
                ("""{"calendar.day":300.366}""", new DateOnly(301, 1, 1)), ("""{"calendar.day":5874897.366}""", error),
                ("""{"calendar.day":20240229}""", leap), ("""{"calendar.day":2.0240229e7}""", leap),
                ("""{"calendar.day":"Feb 29 2024"}""", leap), ("""{"calendar.day":"29 February 0300"}""", error),
                ("""{"calendar.day":"epoch"}""", new DateOnly(1970, 1, 1)), ("""{"calendar.day":"00000101"}""", error),
                ("""{"calendar.day":690101}""", new DateOnly(2069, 1, 1)),
                ("""{"calendar.day":"700101"}""", new DateOnly(1970, 1, 1)),
                ("""{"calendar.day":"0300-02-29"}""", error),
                ("""{"calendar.day":"0400-02-29"}""", new DateOnly(400, 2, 29)),
                ("""{"calendar.day":"2023-02-29"}""", error), ("""{"calendar.day":false}""", error)
            })
            {
                JsonText? value = text is null ? null : JsonText.Parse(text);
                Check(template.Bind(ParameterValues.Empty.With(input, value)).Single(session) == result);
            }
            foreach (var raw in new[] { "700101.001", "1.20240229e8", "9999.366" })
            {
                var outside = (JsonText?)JsonText.Parse("{\"calendar.day\":" + raw + "}");
                try
                {
                    template.Bind(ParameterValues.Empty.With(input, outside)).Single(session);
                    throw new InvalidOperationException("A valid PostgreSQL date outside the SQLite carrier took ON ERROR.");
                }
                catch (SqliteException exception) when (exception.Message.Contains("integer overflow", StringComparison.OrdinalIgnoreCase)) { }
            }
            foreach (var (raw, reason) in new[] { ("0.001", "temporal-date-order"), ("42949692960101", "temporal-domain") })
            {
                var otherForm = (JsonText?)JsonText.Parse("{\"calendar.day\":" + raw + "}");
                try
                {
                    template.Bind(ParameterValues.Empty.With(input, otherForm));
                    throw new InvalidOperationException("A numeric date with an unknown profile result passed the input proof.");
                }
                catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path." + reason) { }
            }
            var paddedNow = JsonText.Parse("""{"calendar.day":"\tNOW\n"}""");
            if (query)
                Check(template.Bind(ParameterValues.Empty.With(input, (JsonText?)paddedNow)).Single(session) == error);
            else
            {
                try
                {
                    template.Bind(ParameterValues.Empty.With(input, (JsonText?)paddedNow));
                    throw new InvalidOperationException("A decoded relative DATE escaped the transaction clock restriction.");
                }
                catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path.temporal-transaction-start") { }
            }
            var invalidDocument = JsonText.Parse("""{"calendar.day":"now","other":1e131072}""");
            var bound = template.Bind(ParameterValues.Empty.With(input, (JsonText?)invalidDocument));
            try
            {
                _ = bound.Single(session);
                throw new InvalidOperationException("Expected the document input overflow before selecting its relative date.");
            }
            catch (SqliteException exception) when (exception.Message.Contains("integer overflow", StringComparison.OrdinalIgnoreCase)) { }
            foreach (var (text, reason) in new[]
            {
                ("now", "temporal-transaction-start"), ("01/02/03", "temporal-date-order"),
                ("Nonesuch", "temporal-domain")
            })
            {
                var value = JsonText.Parse("{\"calendar.day\":\"" + text + "\"}");
                try { template.Bind(ParameterValues.Empty.With(input, (JsonText?)value)); }
                catch (KordaOrmException exception) when (exception.Code == "KORM-DIALECT-001" &&
                    exception.Operation == "document.sqlite.json-path." + reason) { continue; }
                throw new InvalidOperationException("Expected SQLite temporal admission at Bind: " + reason);
            }
        }
        foreach (var (pathText, text, expected) in new (string, string, DateOnly?)[]
        {
            ("$.\"a.b\"", """[{},{"a.b":"2024-02-29"}]""", leap),
            ("strict $.\"a.b\"", """[{"a.b":"now"}]""", error),
            ("$.\"a.b\"[1].v", """{"a.b":[{"v":"now"},{"v":"2024-02-29"}]}""", leap),
            ("$.v[*]", """{"v":["2024-02-29"]}""", leap),
            ("$.v[*]", """{"v":"2024-02-29"}""", leap),
            ("$.v[*]", """{"v":["now","2024-02-29"]}""", error),
            ("$.v[*]", """{"v":[]}""", empty),
            ("$.v[*].a", """{"v":[{},{"a":"2024-02-29"}]}""", leap),
            ("strict $.v[*].a", """{"v":[{},{"a":"now"}]}""", error),
            ("strict $.absent", """{"x":"now"}""", error),
            ("$", "\"2024-02-29\"", leap)
        })
        {
            var fixedPath = Sql.Literal(pathText);
            var value = Sql.JsonValue(document, fixedPath).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var query = Sql.JsonQuery(document, fixedPath).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var fixedInputs = ParameterValues.Empty.With(input, (JsonText?)JsonText.Parse(text));
            foreach (var result in new[] { value, query })
                Check(SqlRenderer.Render(Sql.Select(result), profile).Bind(fixedInputs).Single(session) == expected);
        }
        var selector = Sql.Param("path", SqlTypes.Text);
        var selectedDate = Sql.JsonValue(document, Sql.Value(selector)).Returning(SqlTypes.NullableDate)
            .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
        var reusable = SqlRenderer.Render(Sql.Select(selectedDate), profile);
        var dates = Sql.Json("""{"x":"now","a.b":[{"v":"2031-01-02"},{"v":"2024-02-29"}]}""");
        var inputs = ParameterValues.Empty.With(input, (JsonText?)dates);
        foreach (var (pathText, expected) in new (string, DateOnly?)[]
        {
            ("$.\"a.b\"[1].v", leap), ("$.\"a.b\"[0].v", new DateOnly(2031,1,2)),
            ("$.\"a.b\".v", error), ("$.\"a.b\"[ * ].v", error), ("$.absent", empty), ("strict $.absent", error)
        })
            Check(reusable.Bind(inputs.With(selector, pathText)).Single(session) == expected);
        var wildcardDoc = ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"v":[{},{"a":"2024-02-29"}]}"""));
        Check(reusable.Bind(wildcardDoc.With(selector, "$.v[*].a")).Single(session) == leap);
        var strictDoc = ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"v":[{},{"a":"now"}]}"""));
        Check(reusable.Bind(strictDoc.With(selector, "strict $.v[*].a")).Single(session) == error);
        try
        {
            reusable.Bind(inputs.With(selector, "$.x"));
            throw new InvalidOperationException("Expected the transaction-start check for the newly selected path.");
        }
        catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path.temporal-transaction-start")
        {
            // A subsequent bind must resolve the fresh path against the same original document.
            Check(reusable.Bind(inputs.With(selector, "$.\"a.b\"[1].v")).Single(session) == leap);
        }
        var local = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableTimestamp.Precision(3)).NullOnError();
        var localTemplate = SqlRenderer.Render(Sql.Select(local), profile);
        foreach (var (word, day) in new[] { ("0300-02-28 23:59:59.999501", new DateTime(300, 3, 1)),
            ("0400-02-28 23:59:59.999501", new DateTime(400, 2, 29)) })
        {
            JsonText? value = Sql.Json("{\"calendar.day\":\"" + word + "\"}");
            Check(localTemplate.Bind(ParameterValues.Empty.With(input, value)).Single(session) == day);
        }

        var instantType = SqlTypes.NullableTimestampTz.Precision(3);
        var instantValue = Sql.JsonValue(document, path).Returning(instantType).NullOnError();
        var instantQuery = Sql.JsonQuery(document, path).Returning(instantType).NullOnError();
        foreach (var field in new[] { instantValue, instantQuery })
        {
            var template = SqlRenderer.Render(Sql.Select(field), profile);
            DateTimeOffset? Read(string word) => template.Bind(ParameterValues.Empty.With(input,
                (JsonText?)Sql.Json("{\"calendar.day\":\"" + word + "\"}"))).Single(session);
            Check(Read("0300-03-01 00:00:01.123456+00:00:02") ==
                new DateTimeOffset(300, 2, 28, 23, 59, 59, TimeSpan.Zero).AddMilliseconds(123));
            // A stored projection exposes parser-depth failures that a direct read can miss.
            var definition = template.Sql.Replace("@p0", """'{"calendar.day":"0300-03-01 00:00:01.123456+00:00:02"}'""",
                StringComparison.Ordinal);
            SqlTemplates.DeclareMutation("CREATE TEMP VIEW utc_projection(instant) AS " + definition, profile, [])
                .Bind(ParameterValues.Empty).Execute(session);
            var view = Table.Define(Sql.Name("utc_projection"));
            Check(Sql.Select(view.Column("instant", instantType)).From(view).Single(session) ==
                new DateTimeOffset(300, 2, 28, 23, 59, 59, TimeSpan.Zero).AddMilliseconds(123));
            SqlTemplates.DeclareMutation("DROP VIEW utc_projection", profile, []).Bind(ParameterValues.Empty).Execute(session);
            Check(Read("0400-02-28 23:59:59.999501-00:00:42") == new DateTimeOffset(400, 2, 29, 0, 0, 42, TimeSpan.Zero));
            Check(Read("2024-01-01 00:00:00.000001+15:59:59") == new DateTimeOffset(2023, 12, 31, 8, 0, 1, TimeSpan.Zero));
            Check(Read("2024-01-01 12:34:56.123456-000042") ==
                new DateTimeOffset(2024, 1, 1, 13, 16, 56, TimeSpan.Zero).AddMilliseconds(123));
            Check(Read("2024-02-29T00:00:00+00:00:01") == new DateTimeOffset(2024, 2, 28, 23, 59, 59, TimeSpan.Zero));
            Check(Read("2024-02-29T00:00:00.12-00:00:01") ==
                new DateTimeOffset(2024, 2, 29, 0, 0, 1, TimeSpan.Zero).AddMilliseconds(120));
            Check(Read("2024-01-01 12:34:56.123456+155959") is null);
            Check(Read("0001-01-01 00:00:01.000001+16:00") is null);
            foreach (var word in new[] { "0001-01-01 00:00:01.000001+00:01:00", "9999-12-31 23:59:58.000001-00:01:00" })
            {
                try { _ = Read(word); }
                catch (SqliteException exception) when (exception.Message.Contains("integer overflow", StringComparison.OrdinalIgnoreCase)) { continue; }
                throw new InvalidOperationException("The UTC carrier accepted an instant outside years 1 through 9999.");
            }
        }

        var always = SqlRenderer.Render(Sql.Select(scalar).Where(Sql.True()), profile);
        Check(always.Bind(ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"calendar.day":"2024-02-29"}"""))).Single(session) == leap);
        var wrapped = Sql.JsonQuery(document, Sql.Literal("$.v[*]")).Returning(SqlTypes.NullableDate)
            .WithConditionalWrapper().NullOnError();
        var multiple = ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"v":["now","2024-02-29"]}"""));
        try
        {
            SqlRenderer.Render(Sql.Select(wrapped), profile).Bind(multiple);
            throw new InvalidOperationException("A wrapped multi-item conversion used the unwrapped cardinality rule.");
        }
        catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path.temporal-domain") { }

        var absolute = ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"calendar.day":"2024-02-29"}"""));
        var relative = ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"calendar.day":"now"}"""));
        foreach (var result in new[] { scalar, serialized })
        {
            var retained = SqlRenderer.Render(Sql.Select(result).LimitLiteral(1).Offset(Sql.Literal(0L)), profile);
            Check(retained.Bind(absolute).Single(session) == leap);
            try
            {
                retained.Bind(relative);
                throw new InvalidOperationException("The retained projection lost its transaction clock check.");
            }
            catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path.temporal-transaction-start") { }
        }
        SqlTemplates.DeclareMutation("CREATE TEMP TABLE frozen_dates(id INTEGER, fallback TEXT)", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        var frozenRows = Table.Define(Sql.Name("frozen_dates"));
        var fallback = frozenRows.Column("fallback", SqlTypes.NullableDate);
        foreach (var receiver in new[] { Sql.JsonValue(document, path), Sql.JsonQuery(document, path) })
        {
            var result = receiver.Returning(SqlTypes.NullableDate).DefaultOnEmpty(fallback).NullOnError();
            var tableTemplate = SqlRenderer.Render(Sql.Select(result).From(frozenRows), profile);
            Check(tableTemplate.Parameters.Count(parameter => parameter.Slot == input.Id) == 1);
            Check(tableTemplate.Bind(absolute).ToList(session).Count == 0);
            SqlTemplates.DeclareMutation("INSERT INTO frozen_dates VALUES(1,'1998-01-02'),(2,'1999-04-05')", profile, [])
                .Bind(ParameterValues.Empty).Execute(session);
            Check(tableTemplate.Bind(absolute).ToList(session).SequenceEqual(new DateOnly?[] { leap, leap }));
            var missingDay = ParameterValues.Empty.With(input, (JsonText?)Sql.Json("""{"unselected":"now"}"""));
            Check(tableTemplate.Bind(missingDay).ToList(session).Order().SequenceEqual(
                new DateOnly?[] { new DateOnly(1998, 1, 2), new DateOnly(1999, 4, 5) }));
            try
            {
                tableTemplate.Bind(relative);
                throw new InvalidOperationException("A conditionally evaluated relative date used an unverified conversion.");
            }
            catch (KordaOrmException e) when (e.Operation == "document.sqlite.json-path.temporal-domain") { }
            SqlTemplates.DeclareMutation("DELETE FROM frozen_dates", profile, []).Bind(ParameterValues.Empty).Execute(session);
            Check(SqlRenderer.Render(Sql.Select(result).From(frozenRows).Where(Sql.False()), profile).Bind(relative).ToList(session).Count == 0);
        }
        var selected = Sql.Select(scalar);
        var catalog = selected.From(Table.Define(Sql.Name("sqlite_schema")));
        foreach (var skipped in new[] { selected.Where(Sql.False()), selected.LimitLiteral(0), catalog.Where(Sql.False()), catalog.LimitLiteral(0) })
        {
            var template = SqlRenderer.Render(skipped, profile);
            Check(template.Parameters.Any(parameter => parameter.Slot == input.Id));
            Check(template.Bind(relative).ToList(session).Count == 0);
        }
        foreach (var uncertain in new[] { selected.LimitLiteral(1).Offset(Sql.Literal(1L)), selected.Limit(1) })
        {
            try { SqlRenderer.Render(uncertain, profile); }
            catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path.temporal-domain") { continue; }
            throw new InvalidOperationException("A potentially skipped projection installed an unconditional document constraint.");
        }
    }

    private static void CheckStoredDateColumns(OrmSession session, SqlProfile profile)
    {
        SqlTemplates.DeclareMutation("CREATE TEMP TABLE calendar_rows(id INTEGER, day TEXT, fallback TEXT)", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        SqlTemplates.DeclareMutation("""
            INSERT INTO calendar_rows VALUES (1,'0001-01-01','1980-07-01'),(2,NULL,'1991-03-25'),
                (3,'2000-02-29',NULL),(4,'9999-12-31','1980-07-01'),(5,'2023-02-29','1980-07-01')
            """, profile, []).Bind(ParameterValues.Empty).Execute(session);
        var table = Table.Define(Sql.Name("calendar_rows"));
        var day = table.Column("day", SqlTypes.NullableDate);
        var fallback = table.Column("fallback", SqlTypes.NullableDate);
        var id = table.Column("id", SqlTypes.Int32);
        var obj = Sql.JsonObject(Sql.Literal("v"), day);
        var array = Sql.JsonArray(day);
        foreach (var (receiver, jsonNull) in new[] {
            (Sql.JsonValue(obj, Sql.Literal("$.v")), (DateOnly?)null),
            (Sql.JsonQuery(obj, Sql.Literal("$.v")), new DateOnly(1991, 3, 25)),
            (Sql.JsonQuery(array, Sql.Literal("$[last]")).WithUnconditionalWrapper(), new DateOnly(1991, 3, 25)) })
        {
            var result = receiver.Returning(SqlTypes.NullableDate).DefaultOnEmpty(fallback).DefaultOnError(fallback);
            var selected = Sql.Select(result).From(table).Where(id.Lt(Sql.Literal(5))).OrderBy(id.Asc()).ToList(session);
            Check(selected.SequenceEqual(new DateOnly?[] { DateOnly.MinValue, jsonNull, new(2000, 2, 29), DateOnly.MaxValue }));
            try
            {
                Sql.Select(result).From(table).Where(id.Eq(Sql.Literal(5))).Single(session);
                throw new InvalidOperationException("An invalid date stored in a declared DateOnly column was accepted.");
            }
            catch (SqliteException error) when (error.Message.Contains("integer overflow", StringComparison.OrdinalIgnoreCase)) { }
        }
        var arbitrary = Sql.JsonObject(Sql.Literal("v"), table.Column("day", SqlTypes.NullableText));
        try
        {
            SqlRenderer.Render(Sql.Select(Sql.JsonValue(arbitrary, Sql.Literal("$.v")).Returning(SqlTypes.NullableDate)).From(table), profile);
            throw new InvalidOperationException("A text column was inferred to have the SQLite date storage contract.");
        }
        catch (KordaOrmException error) when (error.Operation == "document.sqlite.json-path.temporal-domain") { }
    }

    private static void CheckConstructedCalendars(OrmSession session, Table items)
    {
        var id = items.Column("id", SqlTypes.Int32);
        var firstDay = new DateOnly(1, 1, 1);
        var lastStamp = DateTime.MaxValue.AddTicks(-9);
        var calendar = Sql.Case(id).When(Sql.One(), Sql.JsonArray(Sql.Value(firstDay, SqlTypes.Date)))
            .Else(Sql.JsonArray(Sql.Value(lastStamp, SqlTypes.Timestamp)));
        foreach (bool query in new[] { false, true })
        {
            var member = Sql.Literal("$[0]");
            var days = query ? Sql.JsonQuery(calendar, member).Returning(SqlTypes.NullableDate) :
                Sql.JsonValue(calendar, member).Returning(SqlTypes.NullableDate);
            var stamps = query ? Sql.JsonQuery(calendar, member).Returning(SqlTypes.NullableTimestamp) :
                Sql.JsonValue(calendar, member).Returning(SqlTypes.NullableTimestamp);
            var dayRows = Sql.Select(days).From(items).OrderBy(id.Asc()).ToList(session);
            var stampRows = Sql.Select(stamps).From(items).OrderBy(id.Asc()).ToList(session);
            Check(dayRows.SequenceEqual(Enumerable.Repeat<DateOnly?>(DateOnly.MaxValue, 5).Prepend(firstDay)) &&
                stampRows.SequenceEqual(Enumerable.Repeat<DateTime?>(lastStamp, 5).Prepend(DateTime.MinValue)));
        }
    }

    private static void CheckFrozenDateRowPaths(OrmSession session, SqlProfile profile)
    {
        SqlTemplates.DeclareMutation("CREATE TEMP TABLE day_paths (p TEXT, fallback TEXT)", profile, [])
            .Bind(ParameterValues.Empty).Execute(session);
        SqlTemplates.DeclareMutation("""
            INSERT INTO day_paths VALUES ('$.v','1970-01-01'), ('$[0]','1980-01-01'), ('strict $.missing','1990-01-01'),
                ('$.v[ * ]','2000-01-01'), ('strict $[*][0]','2001-01-01'), ('$[*][0]','2002-01-01')
            """, profile, []).Bind(ParameterValues.Empty).Execute(session);
        var table = Table.Define(Sql.Name("day_paths"));
        var selector = table.Column("p", SqlTypes.Text);
        var fallback = table.Column("fallback", SqlTypes.NullableDate);
        var slot = Sql.Param("frozen", Sql.GetDataType<JsonText?>());
        var document = Sql.Value(slot);
        var leap = new DateOnly(2024, 2, 29);
        foreach (bool query in new[] { false, true })
        {
            var receiver = query ? Sql.JsonQuery(document, selector) : Sql.JsonValue(document, selector);
            var selected = Sql.Select(receiver.Returning(SqlTypes.NullableDate).NullOnEmpty().DefaultOnError(fallback)).From(table);
            var template = SqlRenderer.Render(selected, profile);
            Check(template.Parameters.Count(x => x.Slot == slot.Id) == 1);
            var source = query ? """[["2024-02-29"]]""" : """{"v":"now","v":"2024-02-29"}""";
            var actual = template.Bind(ParameterValues.Empty.With(slot, (JsonText?)Sql.Json(source))).ToList(session);
            Check(template.Bind(ParameterValues.Empty.With(slot, (JsonText?)null)).ToList(session).SequenceEqual(new DateOnly?[6]));
            if (query)
            {
                string nested = new string('[', 64) + "\"2024-02-29\"" + new string(']', 64);
                var deep = template.Bind(ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse(nested))).ToList(session);
                Check(deep.Contains(leap));
                foreach (var (numeric, strictIndex) in new[] { ("20240229", new DateOnly(2001, 1, 1)), ("[[2024060e-3]]", leap) })
                {
                    var value = ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse(numeric));
                    DateOnly?[] expectedNumbers = [null, leap, new(1990, 1, 1), null, strictIndex, leap];
                    Check(template.Bind(value).ToList(session).Order().SequenceEqual(expectedNumbers.Order()));
                }
            }
            DateOnly?[] expected = query
                ? [null, leap, new DateOnly(1990, 1, 1), null, leap, leap]
                : [leap, new DateOnly(1980, 1, 1), new DateOnly(1990, 1, 1), leap, new DateOnly(2001, 1, 1), new DateOnly(2002, 1, 1)];
            Check(actual.Order().SequenceEqual(expected.Order()));
            var bySelector = selected.Where(selector.Eq(Sql.Literal("$[0]"))).OrderBy(fallback.Desc());
            var frozen = ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse(source));
            var selectedRow = SqlRenderer.RenderAndBind(bySelector.Limit(1), profile, frozen).ToList(session);
            Check(selectedRow.SequenceEqual(new DateOnly?[] { query ? leap : new DateOnly(1980, 1, 1) }));
            Check(SqlRenderer.RenderAndBind(bySelector.Offset(1), profile, frozen).ToList(session).Count == 0);
            if (!query)
            {
                var many = ParameterValues.Empty.With(slot, (JsonText?)Sql.Json("""{"v":["2024-02-29","2024-03-01"]}"""));
                Check(template.Bind(many).ToList(session).Contains(new DateOnly(2000, 1, 1)));
            }
            if (query)
            {
                // A row can select the root. PostgreSQL reads the zone name in
                // this whole object and returns the date at the root path.
                var keyed = ParameterValues.Empty.With(slot, (JsonText?)Sql.Json("""{"UTC":"2024-02-29"}"""));
                try
                {
                    template.Bind(keyed);
                    throw new InvalidOperationException("A root object's date was discarded without a proven conversion.");
                }
                catch (KordaOrmException error) when (error.Operation == "document.sqlite.json-path.temporal-domain") { }
            }
            var uncertain = ParameterValues.Empty.With(slot, (JsonText?)Sql.Json("""{"v":"2024-02-29","unproved":"now"}"""));
            try
            {
                template.Bind(uncertain);
                throw new InvalidOperationException("An unknown row selector was treated as a known temporal source.");
            }
            catch (KordaOrmException error) when (error.Operation == "document.sqlite.json-path.temporal-domain") { }
            Check(SqlRenderer.Render(selected.Where(Sql.False()), profile).Bind(uncertain).ToList(session).Count == 0);
            Check(SqlRenderer.Render(bySelector.Limit(Sql.Literal(0)), profile).Bind(uncertain).ToList(session).Count == 0);
            var skipped = selected.Where(selector.Eq(Sql.Literal("$.absent_from_table"))).OrderBy(fallback.Asc());
            var damaged = ParameterValues.Empty.With(slot, (JsonText?)JsonText.Parse("""{"unselected":1e131072}"""));
            Check(SqlRenderer.Render(skipped, profile).Bind(damaged).ToList(session).Count == 0);
        }
    }
}
