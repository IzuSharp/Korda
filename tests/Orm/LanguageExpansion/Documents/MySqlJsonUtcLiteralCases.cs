using Korda.Orm;

internal static class MySqlJsonUtcLiteralCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        List<(string Name, string Document, int Precision)> cases = [
            ("offset", """{"v":"2000-01-01T00:00:00.123456+05:45"}""", 6),
            ("array", """{"v":[["2000-01-01T00:00:00.123456+05:45"]]}""", 6),
            ("json-null", """{"v":null}""", 6), ("missing", "{}", 6), ("strict", "{}", 6),
            ("split-negative", """{"v":"2000-02-29 040506-04:30"}""", 6),
            ("epoch", """{"v":"epoch"}""", 6),
            ("before-minimum", """{"v":"1970-01-01T00:00:00.999999Z"}""", 6),
            ("round-into-wire", """{"v":"1970-01-01T05:45:00.999999+05:45"}""", 0),
            ("after-maximum", """{"v":"2038-01-19T03:14:07.500000Z"}""", 6),
            ("round-out-of-wire", """{"v":"2038-01-18T22:14:07.499999-05"}""", 5),
            ("minimum", """{"v":"1970-01-01T05:45:01+05:45"}""", 6),
            ("maximum", """{"v":"2038-01-18T22:14:07.499999-05"}""", 6)
        ];
        for (int precision = 0; precision < 6; precision++)
        {
            string half = new string('0', precision) + "5";
            foreach (var (label, date) in new[] { ("old", "1999-01-01"), ("new", "2000-01-01") })
                cases.Add(($"{label}-tie-{precision}", "{\"v\":\"" + date + "T05:45:00." + half + "+05:45\"}", precision));
        }
        foreach (var (name, input, precision) in cases)
        {
            var doc = Sql.Literal(Sql.Json(input));
            var path = Sql.Literal(name == "strict" ? "strict $.v" : "$.v");
            var target = SqlTypes.NullableTimestampTz.Precision(precision);
            var empty = Sql.Param("absent", target);
            var error = Sql.Param("invalid", target);
            foreach (var (label, field) in new[] { ("value", Sql.JsonValue(doc, path)), ("query", Sql.JsonQuery(doc, path)),
                         ("conditional", Sql.JsonQuery(doc, path).WithConditionalWrapper()),
                         ("array", Sql.JsonQuery(doc, path).WithUnconditionalWrapper()) })
            {
                var result = field.Returning(target).DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
                var bindings = new List<SlotId>();
                string sql = new TestWriter(profile, p => bindings.Add(p.Slot)).Render(result.Node);
                if (!bindings.SequenceEqual([empty.Id, error.Id])) throw new InvalidOperationException("UTC fallback slots changed order.");
                File.WriteAllText(Path.Combine(directory, $"{family}-utc-literal-{name}-{label}.sql"), "SELECT " + sql + " AS n");
            }
        }

        if (family == DatabaseFamily.MariaDb)
        {
            var stored = Table.Define(Sql.Name("utc_packet")).As("j");
            var payload = stored.Column("payload", Sql.NullableJsonType);
            var field = Sql.JsonQuery(payload, Sql.Literal("$.type()")).Returning(SqlTypes.NullableTimestampTz).NullOnError();
            var selected = SqlRenderer.Render(Sql.Select(field).From(stored),
                profile with { Rules = new MySqlDocumentPathCases.ColumnRules() });
            File.WriteAllText(Path.Combine(directory, "MariaDb-utc-stored-type.sql"), selected.Sql);
        }

        var source = Sql.Param("document", Sql.NullableJsonType);
        var absent = Sql.Param("absent", SqlTypes.NullableTimestampTz);
        var invalid = Sql.Param("invalid", SqlTypes.NullableTimestampTz);
        foreach (var (label, field) in new[] {
            ("value", Sql.JsonValue(Sql.Value(source), Sql.Literal("$.type()"))),
            ("query", Sql.JsonQuery(Sql.Value(source), Sql.Literal("strict $.type()")).WithUnconditionalWrapper())
        })
        {
            var result = field.Returning(SqlTypes.NullableTimestampTz);
            var slots = new List<SlotId>();
            string sql = new TestWriter(profile, p => slots.Add(p.Slot)).Render(
                result.DefaultOnEmpty(Sql.Value(absent)).DefaultOnError(Sql.Value(invalid)).Node);
            if (!slots.SequenceEqual([absent.Id, invalid.Id, source.Id])) throw new InvalidOperationException("Root type-name UTC slots changed.");
            File.WriteAllText(Path.Combine(directory, $"{family}-utc-type-{label}.sql"), "SELECT " + sql + " AS n");
            sql = new TestWriter(profile, _ => { }).Render(result.NullOnEmpty().NullOnError().Node);
            File.WriteAllText(Path.Combine(directory, $"{family}-utc-type-{label}-null.sql"), "SELECT " + sql);
            sql = new TestWriter(profile, _ => { }).Render(result.ErrorOnEmpty().ErrorOnError().Node);
            File.WriteAllText(Path.Combine(directory, $"{family}-utc-type-{label}-error.sql"), "SELECT " + sql);
        }

        foreach (var (token, missing) in new[] {
                     (" now ", "temporal-transaction-start"), ("today", "temporal-transaction-start"),
                     ("04/05/2001 06:07:08+00", "temporal-date-order"), ("2000-01-01T00:00:00", "temporal-session-zone"),
                     ("2000-01-01 00:00:00 America/New_York", "temporal-zone-rules")
                 })
        {
            var document = Sql.Literal(Sql.Json("{\"v\":\"" + token + "\"}"));
            var member = Sql.Literal("$.v");
            foreach (var field in new[] { Sql.JsonValue(document, member), Sql.JsonQuery(document, member),
                         Sql.JsonQuery(document, member).WithConditionalWrapper(), Sql.JsonQuery(document, member).WithUnconditionalWrapper() })
                Reject(field.Returning(SqlTypes.NullableTimestampTz).DefaultOnEmpty(Sql.Value(absent)).DefaultOnError(Sql.Value(invalid)).Node, missing);
        }

        var escaped = Sql.Literal(Sql.Json("""{"v":"\tNOW\n"}"""));
        var selector = Sql.Literal("$.v");
        Reject(Sql.JsonValue(escaped, selector).Returning(SqlTypes.NullableTimestampTz).NullOnError().Node, "temporal-transaction-start");
        foreach (var (label, field) in new[] { ("query", Sql.JsonQuery(escaped, selector)),
                     ("conditional", Sql.JsonQuery(escaped, selector).WithConditionalWrapper()),
                     ("array", Sql.JsonQuery(escaped, selector).WithUnconditionalWrapper()) })
        {
            var result = field.Returning(SqlTypes.NullableTimestampTz).DefaultOnEmpty(Sql.Value(absent)).DefaultOnError(Sql.Value(invalid));
            string sql = new TestWriter(profile, _ => { }).Render(result.Node);
            File.WriteAllText(Path.Combine(directory, $"{family}-utc-escaped-{label}.sql"), "SELECT " + sql + " AS n");
            foreach (bool fail in new[] { false, true })
            {
                var policy = field.Returning(SqlTypes.NullableTimestampTz);
                var observed = fail ? policy.NullOnEmpty().ErrorOnError() : policy.ErrorOnEmpty().NullOnError();
                string branch = fail ? "fail" : "null";
                File.WriteAllText(Path.Combine(directory, $"{family}-utc-escaped-{label}-{branch}.sql"),
                    "SELECT " + new TestWriter(profile).Render(observed.Node));
            }
        }

        // A bound value, a captured selector or an invalid JSONB sibling cannot establish the selected clock dependency.
        Reject(Sql.JsonValue(Sql.Value(source), selector).Returning(SqlTypes.NullableTimestampTz).Node, null);
        Reject(Sql.JsonQuery(Sql.Literal(Sql.Json("""{"v":"now"}""")), Sql.Value(Sql.Param("path", SqlTypes.Text))).Returning(SqlTypes.NullableTimestampTz).Node, null);
        Reject(Sql.JsonValue(Sql.Literal(Sql.Json("""{"v":"now","bad":1e131072}""")), selector).Returning(SqlTypes.NullableTimestampTz).Node, null);
        foreach (var token in new[] { "infinity", "0001-01-01T00:00:00Z" })
        {
            var document = Sql.Literal(Sql.Json("\"" + token + "\""));
            foreach (var field in new[] { Sql.JsonValue(document, Sql.Literal("$")), Sql.JsonQuery(document, Sql.Literal("$")) })
                Reject(field.Returning(SqlTypes.NullableTimestampTz).Node, null);
        }

        void Reject(SqlNode node, string? missing)
        {
            const string prefix = "document.mysql-family.json-path.temporal-";
            try { new TestWriter(profile, _ => { }).Render(node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001")
            {
                if (missing is null ? !error.Operation.StartsWith(prefix, StringComparison.Ordinal) :
                    error.Operation == "document.mysql-family.json-path." + missing && error.Profile == profile) return;
                throw new InvalidOperationException($"Wrong UTC diagnostic {error.Operation} for {missing ?? "an unproved input"}.", error);
            }
            throw new InvalidOperationException("An unproved UTC input was admitted.");
        }
    }
}
