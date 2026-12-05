using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task Intervals(OrmSession session, SqliteConnection connection, SqliteServices services)
    {
        var before = new DateTime(2024, 2, 29, 23, 59, 59, DateTimeKind.Unspecified).AddTicks(9_999_990);
        var after = before.AddDays(2).AddTicks(10);
        var elapsed = Sql.TimestampDiff(after, before);
        var reverse = Sql.LocalDateTimeDiff(before, after);
        Check(await Sql.Select(elapsed.As("value")).SingleAsync(session) == after - before);
        Check(await Sql.Select(reverse.As("value")).SingleAsync(session) == before - after);
        Check(await Sql.Select(Sql.TimestampDiff(before.AddTicks(10), before).As("value")).SingleAsync(session) == TimeSpan.FromTicks(10));
        Check(await Sql.Select(Sql.TimestampDiff(before, before).As("value")).SingleAsync(session) == TimeSpan.Zero);
        var last = DateTime.MaxValue.AddTicks(-9);
        Check(await Sql.Select(Sql.TimestampDiff(last, DateTime.MinValue).As("value")).SingleAsync(session) == last - DateTime.MinValue);
        Check(await Sql.Select(Sql.TimestampDiffNullable((DateTime?)null, before).As("value")).SingleAsync(session) == null);

        var seconds = Sql.Param("seconds", SqlTypes.NullableInt64);
        var selector = Sql.Param("member", SqlTypes.Text);
        var obj = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), Sql.Value(seconds))).NullOnNull();
        var typed = Sql.JsonValue(obj, Sql.Value(selector)).Returning(SqlTypes.NullableDayToSecond);
        var template = SqlRenderer.Render(Sql.Select(typed.DefaultOnEmpty(
            Sql.Literal((TimeSpan?)TimeSpan.FromSeconds(13), SqlTypes.NullableDayToSecond))), services.Profile);
        Check(template.Bind(ParameterValues.Empty.With(seconds, (long?)-2).With(selector, "$.v")).Single(session) == TimeSpan.FromSeconds(-2));
        Check(template.Bind(ParameterValues.Empty.With(seconds, (long?)null).With(selector, "$.v")).Single(session) is null);
        Check(template.Bind(ParameterValues.Empty.With(seconds, (long?)2).With(selector, "$.missing")).Single(session) == TimeSpan.FromSeconds(13));
        Check(template.Bind(ParameterValues.Empty.With(seconds, (long?)2).With(selector, "$")).Single(session) is null);

        var selectedArray = Sql.Case().When(Sql.Value(seconds).IsNull(), Sql.JsonArray()).Else(Sql.JsonArray(Sql.Value(seconds)));
        var arrays = Sql.JsonArray(selectedArray, Sql.JsonArray());
        var wrapped = Sql.JsonQuery(arrays, Sql.Literal("$[*]")).WithUnconditionalWrapper().Returning(SqlTypes.NullableDayToSecond);
        var wrappedTemplate = SqlRenderer.Render(Sql.Select(wrapped.DefaultOnError(
            Sql.Literal((TimeSpan?)TimeSpan.FromSeconds(-3), SqlTypes.NullableDayToSecond))), services.Profile);
        Check(wrappedTemplate.Bind(ParameterValues.Empty.With(seconds, (long?)4)).Single(session) == TimeSpan.FromSeconds(4));
        Check(wrappedTemplate.Bind(ParameterValues.Empty.With(seconds, (long?)null)).Single(session) == TimeSpan.FromSeconds(-3));
        Check(SqlRenderer.Render(Sql.Select(Sql.JsonQuery(arrays, Sql.Literal("$[*]")).WithoutWrapper()
            .Returning(SqlTypes.NullableDayToSecond).NullOnError()), services.Profile)
            .Bind(ParameterValues.Empty.With(seconds, (long?)4)).Single(session) is null);

        var json = Sql.Literal(Sql.Json("""{"elapsed":"-1 day +02:03:04.555555"}"""));
        var intervalType = SqlTypes.Define(SqlTypes.NullableDayToSecond.Descriptor with { Facets = new(Precision: 3) },
            SqlTypes.NullableDayToSecond);
        var path = Sql.Literal("$.elapsed");
        var calendar = Sql.JsonQuery(json, path).WithUnconditionalWrapper().Returning(intervalType);
        Check(await Sql.Select(calendar).SingleAsync(session) == TimeSpan.FromMilliseconds(-79_015_444));
        foreach (var (lexeme, fits) in new[] { ("922337203685.477580", true), ("922337203685.477581", false) })
        {
            var selected = Sql.JsonValue(Sql.Literal(Sql.Json(lexeme)), Sql.Literal("$")).Returning(SqlTypes.NullableDayToSecond);
            var read = Sql.Select(selected.NullOnError());
            if (fits) Check(await read.SingleAsync(session) == TimeSpan.FromTicks(9_223_372_036_854_775_800));
            else
            {
                try
                {
                    _ = await read.SingleAsync(session);
                    throw new InvalidOperationException("A valid SQL interval exceeded the TimeSpan wire boundary.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-MAP-002" && error.ColumnOrdinal == 0) { }
            }
        }

        VerifyFrozenElapsed(session, services);

        var duration = TimeSpan.FromTicks(-12_340);
        using var command = connection.CreateCommand();
        ParameterOccurrence occurrence = new(default, -1, 0, "duration", SqlTypes.DayToSecond.Descriptor);
        ParameterOccurrence nullable = new(default, -1, 1, "empty", SqlTypes.NullableDayToSecond.Descriptor);
        command.Parameters.Add(services.Parameters.Create(command, SqlTypes.DayToSecond, duration, occurrence));
        command.Parameters.Add(services.Parameters.Create(command, SqlTypes.NullableDayToSecond, (TimeSpan?)null, nullable));
        Throws("KORM-BIND-005", () => services.Parameters.Create(command, SqlTypes.DayToSecond, TimeSpan.FromTicks(1), occurrence));
        command.CommandText = "SELECT @duration, @empty, 9223372036854775807, 1000, '1000', typeof(@duration)";
        using var rows = command.ExecuteReader();
        Check(rows.Read());
        Check(rows.GetInt64(0) == -1234 && rows.GetString(5) == "integer");
        const string conversion = "sqlite.interval-day-second.micros.v1";
        var decoder = services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor, conversion);
        Check(decoder(rows, 0) == duration);
        Check(services.BindReader<TimeSpan?>(SqlTypes.NullableDayToSecond.Descriptor, conversion)(rows, 1) == null);
        Throws("KORM-MAP-002", () => decoder(rows, 2));
        Throws("KORM-MAP-002", () => decoder(rows, 4));
        var milliseconds = SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: 3) };
        var readMillis = services.BindReader<TimeSpan>(milliseconds, conversion);
        Check(readMillis(rows, 3) == TimeSpan.FromMilliseconds(1));
        Throws("KORM-MAP-002", () => readMillis(rows, 0));
        Check(services.BindReader<TimeSpan>(milliseconds with { Facets = new() }, conversion)(rows, 0) == duration);
        var ticks = SqlTypes.Define<TimeSpan>(milliseconds with { Facets = new(Precision: 7) }, static value => value);
        Throws("KORM-DIALECT-001", () => services.BindReader<TimeSpan>(ticks.Descriptor, conversion));
        Throws("KORM-DIALECT-001", () => services.ValidateParameter(ticks.Descriptor));
    }

    private static void VerifyFrozenElapsed(OrmSession session, SqliteServices services)
    {
        var document = Sql.Param("source", SqlTypes.Nullable(AdvancedTypeCatalog.Json));
        var selector = Sql.Param("selector", SqlTypes.Text);
        var type = SqlTypes.Define(SqlTypes.NullableDayToSecond.Descriptor with { Facets = new(Precision: 3) },
            SqlTypes.NullableDayToSecond);
        var doc = Sql.Value(document);
        var path = Sql.Value(selector);
        var wrapped = Sql.JsonQuery(doc, path).WithUnconditionalWrapper().Returning(type);
        var field = wrapped.DefaultOnEmpty(Sql.Literal((TimeSpan?)TimeSpan.FromMinutes(1), type))
            .DefaultOnError(Sql.Literal((TimeSpan?)TimeSpan.FromMinutes(2), type));
        var template = SqlRenderer.Render(Sql.Select(field), services.Profile);
        var input = ParameterValues.Empty.With(document, (JsonText?)Sql.Json(
            """{"v":"-1 day +02:03:04.555555","a":[[12]],"iso":"P-1DT2H-3M-4.555555S","unknown":"-1 day 02:03:04","n":null}"""));
        Check(template.Bind(input.With(selector, "$.v")).Single(session) == TimeSpan.FromMilliseconds(-79_015_444));
        Check(template.Bind(input.With(selector, "$.a")).Single(session) == TimeSpan.FromSeconds(12));
        // The ISO interval parser accepts scalar text; serialized JSON_QUERY keeps its quotes.
        Check(template.Bind(input.With(selector, "$.iso")).Single(session) == TimeSpan.FromMinutes(2));
        var value = Sql.JsonValue(doc, path).Returning(type).NullOnError();
        Check(SqlRenderer.Render(Sql.Select(value), services.Profile).Bind(input.With(selector, "$.iso")).Single(session)
            == TimeSpan.FromMilliseconds(-79_384_556));
        Check(template.Bind(input.With(selector, "$.missing")).Single(session) == TimeSpan.FromMinutes(1));
        Check(template.Bind(input.With(selector, "strict $.missing")).Single(session) == TimeSpan.FromMinutes(2));
        Check(template.Bind(input.With(selector, "$.n")).Single(session) == TimeSpan.FromMinutes(2));
        try
        {
            template.Bind(input.With(selector, "$.unknown"));
            throw new InvalidOperationException("A selected interval with an unproven interpretation was accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "document.sqlite.json-path.returning") { }

        var scalar = Sql.JsonValue(doc, Sql.Literal("$.v")).Returning(SqlTypes.NullableDayToSecond).NullOnError();
        var checkedRead = SqlRenderer.Render(Sql.Select(scalar), services.Profile);
        foreach (string lexeme in new[] { "922337203685.477580", "922337203685.477581" })
        {
            var values = ParameterValues.Empty.With(document, (JsonText?)Sql.Json("{\"v\":" + lexeme + "}"));
            if (lexeme.EndsWith("580", StringComparison.Ordinal))
                Check(checkedRead.Bind(values).Single(session) == TimeSpan.FromTicks(9_223_372_036_854_775_800));
            else
            {
                try
                {
                    _ = checkedRead.Bind(values).Single(session);
                    throw new InvalidOperationException("The frozen interval escaped the checked TimeSpan reader.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-MAP-002" && error.ColumnOrdinal == 0) { }
            }
        }
        var page = Sql.Select(field).LimitLiteral(0);
        Check(SqlRenderer.Render(page, services.Profile).Bind(input.With(selector, "$.unknown")).ToList(session).Count == 0);
    }
}
