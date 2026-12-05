using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonFrozenTemporalTests
{
    internal static void Run(OrmSession session, SqlProfile profile)
    {
        JsonFrozenUtcTests.Run(session, profile);
        var source = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var selector = Sql.Param("selector", SqlTypes.Text);
        var document = Sql.Value(source);
        DateOnly? empty = new(1991, 1, 1), error = new(1992, 1, 1), leap = new(2024, 2, 29);
        foreach (bool dynamicPath in new[] { false, true })
        {
            var path = dynamicPath ? Sql.Value(selector) : Sql.Literal("$.v");
            var field = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(error));
            var template = SqlRenderer.Render(Sql.Select(field), profile);
            foreach (var (text, member, expected) in new (string?, string, DateOnly?)[]
            {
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
            var bad = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"now","bad":1e131072}"""));
            if (dynamicPath)
            {
                relative = relative.With(selector, "$.v");
                bad = bad.With(selector, "$.v");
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
        var fractional = Sql.JsonQuery(document, Sql.Literal("$.v")).Returning(SqlTypes.NullableTimestamp.Precision(3));
        var rounded = SqlRenderer.Render(Sql.Select(fractional), profile);
        var midnight = ParameterValues.Empty.With(source, (JsonText?)Sql.Json("""{"v":"2024-02-29 23:59:59.999500"}"""));
        if (rounded.Bind(midnight).Single(session) != new DateTime(2024, 3, 1))
            throw new InvalidDataException("Timestamp rounding lost the carry across a leap day.");
    }
}
