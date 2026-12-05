using Korda.Orm;

internal static class MySqlJsonQueryTemporalCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        MySqlJsonUtcLiteralCases.Run(directory, family);
        MySqlJsonIntervalCases.Run(directory, family);
        var profile = ExpansionFixtureProfiles.For(family);
        var raw = Sql.Param("document", Sql.NullableJsonType);
        var stored = Sql.Value(raw);
        string[] dates = ["2024-02-29", "2020-034", "epoch", "20000203"];
        foreach (var (name, token) in dates.Index())
        {
            var json = Sql.Literal(Sql.Json("{\"date\":[[" + (name == 3 ? token : "\"" + token + "\"") + "]],\"other\":true}"));
            Write("date" + name, Sql.JsonQuery(json, Sql.Literal("strict $.date")), SqlTypes.NullableDate,
                new DateOnly(2001,2,3), new DateOnly(2004,5,6));
        }
        Write("clock", Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"09:10:11.123500"}""")), Sql.Literal("$.v")),
            SqlTypes.NullableTime.Precision(3), new TimeOnly(1,2,3), new TimeOnly(4,5,6));
        foreach (var (name, token) in new[] { ("old", "1999-12-31T23:59:59.999500"), ("new", "2000-01-01 23:59:59.999500") })
            Write(name, Sql.JsonQuery(Sql.Literal(Sql.Json("[\"" + token + "\"]")), Sql.Literal("$[0]")),
                SqlTypes.NullableTimestamp.Precision(3), new DateTime(2001,2,3,1,2,3), new DateTime(2004,5,6,4,5,6));
        Write("date-type", Sql.JsonQuery(stored, Sql.Literal("$.v.type()")), SqlTypes.NullableDate,
            new DateOnly(2001,2,3), new DateOnly(2004,5,6), raw.Id);
        Write("strict-time-type", Sql.JsonQuery(stored, Sql.Literal("strict $.v.type()")), SqlTypes.NullableTime.Precision(3),
            new TimeOnly(1,2,3), new TimeOnly(4,5,6), raw.Id);
        Write("multiple-type", Sql.JsonQuery(stored, Sql.Literal("$.v[*].type()")), SqlTypes.NullableTimestamp,
            new DateTime(2001,2,3,1,2,3), new DateTime(2004,5,6,4,5,6), raw.Id);

        Write("filtered-type", Sql.JsonQuery(stored, Sql.Literal("$.v[*] ? (@ == true).type()")), SqlTypes.NullableDate,
            new DateOnly(2001,2,3), new DateOnly(2004,5,6), raw.Id);

        Boundary("stamp-outside", "9999-12-31T23:59:59.500000", SqlTypes.NullableTimestamp.Precision(6), new DateTime(2004,5,6,4,5,6));
        Boundary("stamp-edge", "9999-12-31T23:59:59.499999", SqlTypes.NullableTimestamp.Precision(6), new DateTime(2004,5,6,4,5,6));
        Boundary("stamp-round-past", "9999-12-31T23:59:59.499500", SqlTypes.NullableTimestamp.Precision(3), new DateTime(2004,5,6,4,5,6));
        Boundary("stamp-round-inside", "9999-12-31T23:59:59.499499", SqlTypes.NullableTimestamp.Precision(3), new DateTime(2004,5,6,4,5,6));
        Boundary("stamp-next-year", "9999-12-31T23:59:59.500001", SqlTypes.NullableTimestamp.Precision(0), new DateTime(2004,5,6,4,5,6));
        Boundary("clock-next-day", "23:59:59.999500", SqlTypes.NullableTime.Precision(3), new TimeOnly(4,5,6));
        Boundary("clock-last", "23:59:59.999499", SqlTypes.NullableTime.Precision(3), new TimeOnly(4,5,6));
        Boundary("date-too-early", "0999-02-03", SqlTypes.NullableDate, new DateOnly(2004,5,6));
        Boundary("offset-date", "2020-02-03 00:15:16.654321+03:30", SqlTypes.NullableDate, new DateOnly(2004,5,6));
        Boundary("offset-clock", "2020-02-03 00:15:16.654321+03:30", SqlTypes.NullableTime, new TimeOnly(4,5,6));
        Boundary("offset-near-midnight", "2020-02-03 23:45:54.123500-04:30", SqlTypes.NullableTimestamp.Precision(3),
            new DateTime(2004,5,6));
        Boundary("meridiem-clock", "11:45 PM", SqlTypes.NullableTime.Precision(3), new TimeOnly(4,5,6));
        Boundary("meridiem-stamp", "2020-02-03 11:45 PM", SqlTypes.NullableTimestamp, new DateTime(2004,5,6));
        Boundary("padded-clock", "  4:05 PM ", SqlTypes.NullableTime.Precision(3), new TimeOnly(4,5,6));
        Boundary("padded-compact-offset", "  2000-02-29 040506.123500-04:30 ", SqlTypes.NullableTimestamp.Precision(3),
            new DateTime(2004,5,6));
        Boundary("clock-end-of-day", "24:00:00", SqlTypes.NullableTime, new TimeOnly(4,5,6));
        Boundary("compact-offset-fraction", "2000-02-29 040506.123500-04:30", SqlTypes.NullableTimestamp.Precision(3),
            new DateTime(2004,5,6));

        var dateArg = Sql.Param("day", SqlTypes.NullableDate);
        var stampArg = Sql.Param("stamp", SqlTypes.NullableTimestamp);
        Write("day-as-stamp", Sql.JsonQuery(Sql.JsonArray(Sql.Value(dateArg)), Sql.Literal("$[0]")),
            SqlTypes.NullableTimestamp.Precision(3), new DateTime(2001,2,3), new DateTime(2004,5,6), dateArg.Id);
        Write("stamp-as-day", Sql.JsonQuery(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), Sql.Value(stampArg))), Sql.Literal("$.v")),
            SqlTypes.NullableDate, new DateOnly(2001,2,3), new DateOnly(2004,5,6), stampArg.Id);

        var clockArg = Sql.Param("clock", SqlTypes.NullableTime);
        for (int digits = 0; digits < 6; digits++)
        {
            Write($"narrow-clock-{digits}", Sql.JsonQuery(Sql.JsonArray(Sql.Value(clockArg)), Sql.Literal("$[0]")),
                SqlTypes.NullableTime.Precision(digits), new TimeOnly(1,2,3), new TimeOnly(4,5,6), clockArg.Id);
            Write($"narrow-stamp-{digits}", Sql.JsonQuery(Sql.JsonArray(Sql.Value(stampArg)), Sql.Literal("$[0]")),
                SqlTypes.NullableTimestamp.Precision(digits), new DateTime(2001,2,3), new DateTime(2004,5,6), stampArg.Id);
        }

        var instant = Sql.Param("instant", SqlTypes.NullableTimestampTz);
        var utcDocument = Sql.JsonArray(Sql.Value(instant)).NullOnNull();
        for (int digits = 0; digits < 6; digits++)
        {
            var target = SqlTypes.NullableTimestampTz.Precision(digits);
            var empty = Sql.Param("utcEmpty", target);
            var error = Sql.Param("utcError", target);
            var path = Sql.Literal("$[0]");
            var query = Sql.JsonQuery(utcDocument, path).Returning(target);
            foreach (var (form, field) in new[] { ("without", query.WithoutWrapper()), ("conditional", query.WithConditionalWrapper()),
                ("array", query.WithUnconditionalWrapper()), ("scalar", Sql.JsonValue(utcDocument, path).Returning(target)) })
            {
                var result = field.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                var slots = new List<SlotId>();
                string text = new TestWriter(profile, p => slots.Add(p.Slot)).Render(result.Node);
                if (!slots.SequenceEqual([empty.Id, error.Id, instant.Id]))
                    throw new InvalidOperationException("Unexpected UTC result or input bindings.");
                File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-narrow-utc-{digits}-{form}.sql"), "SELECT " + text + " AS n");
            }
        }

        var errorClock = Sql.JsonQuery(Sql.JsonArray(Sql.Value(clockArg)), Sql.Literal("$[0]"))
            .Returning(SqlTypes.NullableTime.Precision(0)).ErrorOnError();
        File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-narrow-error.sql"),
            "SELECT " + new TestWriter(profile, _ => { }).Render(errorClock.Node));

        foreach (var (label, value) in new[] { ("inside", "9999-12-31T23:59:59.499999"), ("outside", "9999-12-31T23:59:59.500000") })
        {
            var document = Sql.Literal(Sql.Json('"' + value + '"'));
            var field = Sql.JsonQuery(document, Sql.Literal("$")).Returning(SqlTypes.NullableTimestamp.Precision(6));
            string sql = new TestWriter(profile, _ => { }).Render(field.ErrorOnEmpty().ErrorOnError().Node);
            File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-boundary-error-{label}.sql"), "SELECT " + sql);
            if (label == "outside")
            {
                sql = new TestWriter(profile, _ => { }).Render(field.NullOnError().Node);
                File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-boundary-null.sql"), "SELECT " + sql);
            }
        }

        void Boundary<T>(string name, string value, SqlType<T?> type, T error) where T : struct
        {
            var document = Sql.Literal(Sql.Json('"' + value + '"'));
            Write(name, Sql.JsonQuery(document, Sql.Literal("$")), type, error, error);
        }

        var rows = Table.Define(Sql.Name("temporal_rows")).As("j");
        var input = rows.Column("payload", Sql.NullableJsonType);
        var id = rows.Column("id", SqlTypes.Int32);
        foreach (var (label, selector) in new[] { ("lax", "$.v[*].type()"), ("strict", "strict $.v[*].type()"),
                ("filtered", "$.v[*] ? (@ == true).type()") })
        {
            var field = Sql.JsonQuery(input, Sql.Literal(selector)).WithUnconditionalWrapper().Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(rows.Column("missing", SqlTypes.NullableDate)).DefaultOnError(rows.Column("invalid", SqlTypes.NullableDate));
            var selected = Sql.Select(field).From(rows).OrderBy(id.Asc());
            var rendered = SqlRenderer.Render(selected, profile with { Rules = new MySqlDocumentPathCases.ColumnRules() });
            if (!rendered.Parameters.IsEmpty) throw new InvalidOperationException("Stored JSON and date defaults introduced a parameter.");
            File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-row-{label}.sql"), rendered.Sql);
        }

        var checkedType = Sql.JsonQuery(stored, Sql.Literal("$.v.type()")).Returning(SqlTypes.NullableDate)
            .ErrorOnEmpty().ErrorOnError();
        File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-errors.sql"),
            "SELECT " + new TestWriter(profile, _ => { }).Render(checkedType.Node));

        Reject(Sql.JsonQuery(stored, Sql.Literal("$.v")).Returning(SqlTypes.NullableDate).Node);
        Reject(Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"01/02/03 04:05:06"}""")), Sql.Literal("$.v")).Returning(SqlTypes.NullableDate).Node);
        Reject(Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"2020-02-03T00:15:16+03:30"}""")), Sql.Literal("$.v")).Returning(SqlTypes.NullableTime).Node);
        Write("compact-invalid", Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"2000-02-29 040506-04:30"}""")), Sql.Literal("$.v")),
            SqlTypes.NullableTimestamp, new DateTime(2001,2,3), new DateTime(2004,5,6));

        void Reject(SqlNode node)
        {
            try { new TestWriter(profile, _ => throw new InvalidOperationException("Visited an unproved document.")).Render(node); }
            catch (KordaOrmException e) when (e.Operation == "document.json-table-path.returning") { return; }
            throw new InvalidOperationException("Expected the unproved temporal selection to be rejected.");
        }

        void Write<T>(string name, Field<JsonText?> query, SqlType<T?> type, T empty, T error, params SlotId[] expected) where T : struct
        {
            var result = query.Returning(type);
            foreach (var (kind, field) in new[] { ("without", result.WithoutWrapper()), ("conditional", result.WithConditionalWrapper()),
                    ("array", result.WithUnconditionalWrapper()) })
            {
                var slots = new List<SlotId>();
                string text = new TestWriter(profile, p => slots.Add(p.Slot)).Render(
                    field.DefaultOnEmpty(Sql.Literal<T?>(empty, type)).DefaultOnError(Sql.Literal<T?>(error, type)).Node);
                if (!slots.SequenceEqual(expected)) throw new InvalidOperationException("Unexpected temporal path bindings.");
                File.WriteAllText(Path.Combine(directory, $"{family}-query-temporal-{name}-{kind}.sql"), "SELECT " + text + " AS n");
            }
        }
    }
}
