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
                ("""{"calendar.day":"0300-02-29"}""", error),
                ("""{"calendar.day":"0400-02-29"}""", new DateOnly(400, 2, 29)),
                ("""{"calendar.day":"2023-02-29"}""", error), ("""{"calendar.day":false}""", error)
            })
            {
                JsonText? value = text is null ? null : JsonText.Parse(text);
                Check(template.Bind(ParameterValues.Empty.With(input, value)).Single(session) == result);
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
                ("Feb 29 2024", "temporal-domain")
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
            ("$.\"a.b\".v", error), ("$.absent", empty), ("strict $.absent", error)
        })
            Check(reusable.Bind(inputs.With(selector, pathText)).Single(session) == expected);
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

        // The engine can skip a filtered projection entirely. Its temporal
        // operator cannot use the eager document constraint.
        try { SqlRenderer.Render(Sql.Select(scalar).Where(Sql.False()), profile); }
        catch (KordaOrmException exception) when (exception.Operation == "document.sqlite.json-path.temporal-domain") { return; }
        throw new InvalidOperationException("A filtered projection installed an unconditional document constraint.");
    }
}
