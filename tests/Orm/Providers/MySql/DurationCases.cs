using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class DurationCases
{
    internal static async Task CheckFluent(OrmSession session, SqlProfile profile)
    {
        var midnight = new DateTime(2030, 6, 2);
        var first = Sql.Param("first", SqlTypes.Timestamp);
        var second = Sql.Param("second", SqlTypes.Timestamp);
        var elapsed = Sql.Select(Sql.TimestampDiff(Sql.Value(first), Sql.Value(second)).As("elapsed"));
        var midnightMinusOne = midnight.AddTicks(-10);
        var bound = SqlRenderer.RenderAndBind(elapsed, profile,
            ParameterValues.Empty.With(first, midnight).With(second, midnightMinusOne));
        if (!bound.Template.Parameters.Select(occurrence => occurrence.Slot).SequenceEqual([second.Id, first.Id]) ||
            await bound.SingleAsync(session) != TimeSpan.FromTicks(10))
            throw new InvalidOperationException("The reversed physical endpoints changed a one-microsecond difference.");
        var before = midnight.AddDays(-2).AddTicks(-10);
        var firstSupported = new DateTime(1000, 1, 1);
        var last = new DateTime(9999, 12, 30).AddTicks(10);
        if (await Sql.Select(Sql.TimestampDiff(last, firstSupported).As("long_span")).SingleAsync(session) != last - firstSupported ||
            await Sql.Select(Sql.LocalDateTimeDiff(before, midnight).As("elapsed")).SingleAsync(session) != before - midnight ||
            await Sql.Select(Sql.TimestampDiff(midnight, midnight).As("zero")).SingleAsync(session) != TimeSpan.Zero ||
            await Sql.Select(Sql.TimestampDiffNullable(Sql.Value(midnight), (DateTime?)null).As("missing")).SingleAsync(session) is not null)
            throw new InvalidOperationException("Elapsed intervals across long endpoints, a negative span, zero or SQL NULL changed.");
    }

    internal static async Task Run(MySqlConnection connection, MySqlServices services)
    {
        string codecId = services.Profile.Family == DatabaseFamily.MySql
            ? "mysql.interval-day-second.micros.v1" : "mariadb.interval-day-second.micros.v1";
        string otherCodec = services.Profile.Family == DatabaseFamily.MySql
            ? "mariadb.interval-day-second.micros.v1" : "mysql.interval-day-second.micros.v1";
        var type = SqlTypes.DayToSecond;
        ScalarTests.Reject("KORM-MAP-002", () => services.BindReader<TimeSpan>(type.Descriptor, otherCodec));
        var nullable = SqlTypes.NullableDayToSecond;
        var read = services.BindReader<TimeSpan>(type.Descriptor, codecId);
        var readNullable = services.BindReader<TimeSpan?>(nullable.Descriptor, codecId);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT CAST(@delta AS SIGNED), CAST(@absent AS SIGNED), CAST(0 AS SIGNED),
                CAST(9223372036854775807 AS SIGNED), CAST(-9223372036854775808 AS SIGNED), '1000', CAST(@positive AS SIGNED)
            """;
        var elapsed = TimeSpan.FromDays(-2) + TimeSpan.FromMicroseconds(-1);
        var arg = new ParameterOccurrence(new(1), -1, 0, "delta", type.Descriptor);
        var absent = new ParameterOccurrence(new(2), -1, 1, "absent", nullable.Descriptor);
        var encoded = services.Parameters.Create(command, type, elapsed, arg);
        if (encoded.Value is not long micros || micros != elapsed.Ticks / 10)
            throw new InvalidOperationException("The bound signed interval lost a microsecond.");
        command.Parameters.Add(encoded);
        command.Parameters.Add(services.Parameters.Create(command, nullable, (TimeSpan?)null, absent));
        var positive = TimeSpan.FromTicks(10);
        var writer = services.PrepareWriter(type);
        var positiveUse = new ParameterOccurrence(new(3), -1, 2, "positive", type.Descriptor);
        writer.Add(command, ParameterCapture.Capture(type, positive), positiveUse);
        ScalarTests.Reject("KORM-BIND-005", () => services.ValidateValue(type, positive.Add(TimeSpan.FromTicks(1)), arg));
        var unsupported = SqlTypes.Define<TimeSpan>(type.Descriptor with { Facets = new(Precision: 7) });
        ScalarTests.Reject("KORM-DIALECT-001", () => services.BindReader<TimeSpan>(unsupported.Descriptor, codecId));
        ScalarTests.Reject("KORM-DIALECT-001", () => services.ValidateParameter(unsupported.Descriptor));
        ScalarTests.Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Literal(TimeSpan.Zero, unsupported)), services.Profile));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("Missing signed interval row.");
        var member = new RowMember(0, "delta", typeof(TimeSpan), false);
        var result = new ResultColumn(0, "delta", type.Descriptor, codecId);
        services.ValidateResult(result, member);
        services.ValidateReaderColumn(reader, 0, result, member);
        if (read(reader, 0) != elapsed || readNullable(reader, 1) is not null ||
            read(reader, 2) != TimeSpan.Zero || read(reader, 6) != positive)
            throw new InvalidOperationException("Signed duration, zero or NULL changed in transport.");
        ScalarTests.Reject("KORM-MAP-002", () => read(reader, 3));
        ScalarTests.Reject("KORM-MAP-002", () => read(reader, 4));
        var milliseconds = type.Descriptor with { Facets = new(Precision: 3) };
        var readMillis = services.BindReader<TimeSpan>(milliseconds, codecId);
        ScalarTests.Reject("KORM-MAP-002", () => readMillis(reader, 6));
        ScalarTests.Reject("KORM-MAP-002", () => services.ValidateReaderColumn(reader, 5, result, member));
    }
}
