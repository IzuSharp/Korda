using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task CurrentInstant(OrmSession session, SqliteConnection connection, SqliteServices services)
    {
        var clock = Sql.CurrentInstant();
        var query = Sql.Select(clock.As("instant"));
        var actual = await query.SingleAsync(session);
        Check(actual.Offset == TimeSpan.Zero && actual.Ticks % TimeSpan.TicksPerSecond == 0);

        using var command = connection.CreateCommand();
        var template = SqlRenderer.Render(query, services.Profile);
        command.CommandText = "SELECT typeof(instant), instant, " +
            "strftime('%Y-%m-%dT%H:%M:%S.000000Z', 'now') FROM (" + template.Sql + ")";
        using (var reader = command.ExecuteReader())
        {
            Check(reader.Read() && reader.GetString(0) == "text" && reader.GetString(1) == reader.GetString(2));
        }

        var offsetClock = Sql.Select(Sql.CurrentOffsetDateTime().As("observed"));
        var offsetTemplate = SqlRenderer.Render(offsetClock, services.Profile);
        command.CommandText = "SELECT typeof(observed), observed, instant FROM (" + offsetTemplate.Sql + "), (" + template.Sql + ")";
        using (var reader = command.ExecuteReader())
            Check(reader.Read() && reader.GetString(0) == "text" && reader.GetString(1) == reader.GetString(2));
        var offsetResult = await offsetClock.SingleAsync(session);
        Check(offsetResult.Offset == TimeSpan.Zero && offsetResult.Ticks % TimeSpan.TicksPerSecond == 0);

        var captured = new DateTimeOffset(2024, 2, 29, 12, 34, 56, TimeSpan.Zero).AddMicroseconds(123456);
        var cte = Sql.Cte("utc_input", Sql.Select(Sql.OffsetDateTime(captured).As("value")));
        var source = cte.As("t");
        var forwarded = Sql.Select(Sql.OffsetDateTime(source.Column("value", SqlTypes.TimestampTz))).From(source).With(cte);
        Check((await forwarded.SingleAsync(session)).EqualsExact(captured));
        Check((await Sql.Select(Sql.OffsetDateTime("2024-02-29T12:34:56.123456Z")).SingleAsync(session))?.EqualsExact(captured) == true);
        Check(await Sql.Select(Sql.OffsetDateTimeNullable((DateTimeOffset?)null)).SingleAsync(session) is null);

        var past = DateTimeOffset.UnixEpoch.AddTicks(10);
        var future = DateTimeOffset.MaxValue.AddTicks(-9);
        command.CommandText = "CREATE TEMP TABLE instant_bounds(value TEXT); INSERT INTO instant_bounds VALUES (@past), (@future)";
        var type = SqlTypes.TimestampTz;
        command.Parameters.Add(services.Parameters.Create(command, type, past, new(default, -1, 0, "past", type.Descriptor)));
        command.Parameters.Add(services.Parameters.Create(command, type, future, new(default, -1, 1, "future", type.Descriptor)));
        command.ExecuteNonQuery();
        var bounds = Table.Define(Sql.Name("instant_bounds"));
        var value = bounds.Column("value", type);
        Check(await Sql.Select(value).From(bounds).Where(value.Lt(clock)).SingleAsync(session) == past);
        Check(await Sql.Select(value).From(bounds).Where(value.Gt(clock)).SingleAsync(session) == future);
    }

    private static void Storage(SqliteConnection connection, SqliteServices services)
    {
        void RoundTrip<T>(SqlType<T> type,T value,Func<T,T,bool>? same = null)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT @p0,@p1";
            for (int i=0;i<2;i++)
                command.Parameters.Add(services.Parameters.Create(command,type,value,new(default,-1,i,"p"+i,type.Descriptor)));
            using var r = command.ExecuteReader();
            Check(r.Read());
            var read = services.BindReader<T>(type.Descriptor);
            same ??= EqualityComparer<T>.Default.Equals;
            Check(same(value,read(r,0)) && same(value,read(r,1)));
        }
        RoundTrip(SqlTypes.NullableInt64,null);
        RoundTrip(SqlTypes.Int64,long.MinValue);
        RoundTrip(SqlTypes.Int64,long.MaxValue);
        RoundTrip(SqlTypes.Text,"O'Brien\0one");
        RoundTrip(SqlTypes.Binary,new byte[]{0,255,2},(a,b) => a.SequenceEqual(b));
        RoundTrip(SqlTypes.Uuid,Guid.NewGuid());
        RoundTrip(SqlTypes.Boolean,true);
        RoundTrip(SqlTypes.Boolean,false);
        var fixedPoint = SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Facets = new(Precision:5, Scale:2) });
        RoundTrip(fixedPoint,999.99m);
        using (var canonical = connection.CreateCommand())
        {
            canonical.CommandText = "SELECT typeof(@p0), @p0, @p1, @p2, @p3, @p4";
            void Bind<T>(SqlType<T> type, T value)
            {
                int ordinal = canonical.Parameters.Count;
                canonical.Parameters.Add(services.Parameters.Create(canonical, type, value,
                    new(default, -1, ordinal, "p" + ordinal, type.Descriptor)));
            }
            Bind(fixedPoint, 12.30m);
            Bind(SqlTypes.Uuid, Guid.Parse("242FD9EE-F02C-46D6-8AC9-528E700F82B0"));
            Bind(SqlTypes.Date, new DateOnly(2024, 2, 29));
            var instant = new DateTime(2024, 2, 29, 23, 59, 58).AddTicks(1234560);
            Bind(SqlTypes.Timestamp, instant);
            Bind(SqlTypes.TimestampTz, new DateTimeOffset(instant, TimeSpan.Zero));
            using var stores = canonical.ExecuteReader();
            Check(stores.Read());
            Check(Enumerable.Range(0, 6).Select(stores.GetString).SequenceEqual([
                "text", "12.3", "242fd9ee-f02c-46d6-8ac9-528e700f82b0", "2024-02-29",
                "2024-02-29T23:59:58.123456", "2024-02-29T23:59:58.123456Z"]));
        }
        void Reject<T>(SqlType<T> type, T value) => Throws("KORM-BIND-005", () =>
            services.ValidateValue(type,value,new(default,-1,0,"p0",type.Descriptor)));
        Reject(fixedPoint,1000m);
        Reject(fixedPoint,1.001m);
        Reject(SqlTypes.Timestamp,DateTime.UnixEpoch);
        Reject(SqlTypes.Timestamp,new DateTime(2024,1,1).AddTicks(1));
        Throws("KORM-BIND-005", () => services.ValidateParameter(AdvancedTypeCatalog.Jsonb.Descriptor));
        Throws("KORM-EXEC-001", () => services.ValidateOutput(SqlTypes.Int64,System.Data.ParameterDirection.Output));
        RoundTrip(Sql.GetDataType<JsonText?>(), null);
        RoundTrip(SqlTypes.Date,new DateOnly(2021,12,29));
        RoundTrip(SqlTypes.Timestamp,new DateTime(2021,12,29).AddTicks(1234560));
        RoundTrip(SqlTypes.TimestampTz,new DateTimeOffset(2021,12,29,23,24,25,TimeSpan.Zero).AddTicks(1234560));
        RoundTrip(SqlTypes.DayToSecond,TimeSpan.FromTicks(-12340));
        RoundTrip(AdvancedTypeCatalog.Json,JsonText.Parse("null"),(a,b) => a.ToString() == b.ToString());
        RoundTrip(AdvancedTypeCatalog.Json,JsonText.Parse("\"null\""),(a,b) => a.ToString() == b.ToString());
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT CAST(32767 AS INTEGER), CAST(-32768 AS INTEGER), CAST(2147483647 AS INTEGER), CAST(NULL AS INTEGER), 2147483648, 2, '123', 9223372036854775807";
        using(var r = cmd.ExecuteReader())
        {
            Check(r.Read());
            var shortCast = services.BindReader<short>(SqlTypes.Int16.Descriptor,"cast.int16.checked");
            var intCast = services.BindReader<int>(SqlTypes.Int32.Descriptor,"cast.int32.checked");
            Check(shortCast(r,0)==short.MaxValue && shortCast(r,1)==short.MinValue && intCast(r,2)==int.MaxValue);
            Check(services.BindReader<int?>(SqlTypes.NullableInt32.Descriptor,"cast.int32.checked")(r,3) == null);
            Throws("KORM-TYPE-005", () => intCast(r,4));
            Throws("KORM-MAP-003", () => intCast(r,3));
            Throws("KORM-TYPE-005", () => services.BindReader<bool>(SqlTypes.Boolean.Descriptor)(r,5));
            Throws("KORM-MAP-002", () => services.BindReader<long>(SqlTypes.Int64.Descriptor)(r,6));
            Throws("KORM-MAP-002", () => services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor)(r,7));
            Throws("KORM-MAP-002", () => services.BindRawDynamicReader(r,3));
        }
        var castColumn = new ResultColumn(0, "amount", SqlTypes.Int16.Descriptor, "cast.int16.checked");
        var castMember = new RowMember(0, "amount", typeof(short), false);
        services.ValidateResult(castColumn, castMember);
        Throws("KORM-MAP-002", () => services.ValidateResult(castColumn, castMember with { ConversionId = "cast.int32.checked" }));
        cmd.CommandText = "SELECT CAST(32768 AS INTEGER), CAST(-32769 AS INTEGER), 'bad', '1.00'";
        using (var invalid = cmd.ExecuteReader())
        {
            Check(invalid.Read());
            var narrow = services.BindReader<short>(SqlTypes.Int16.Descriptor, "cast.int16.checked");
            Throws("KORM-TYPE-005", () => narrow(invalid,0));
            Throws("KORM-TYPE-005", () => narrow(invalid,1));
            Throws("KORM-TYPE-005", () => services.BindReader<JsonText>(AdvancedTypeCatalog.Json.Descriptor)(invalid,2));
            Throws("KORM-TYPE-005", () => services.BindReader<decimal>(fixedPoint.Descriptor)(invalid,3));
        }
        cmd.CommandText = "SELECT '123'";
        using (var first = cmd.ExecuteReader())
        {
            Check(first.Read());
            Throws("KORM-MAP-002", () => services.BindRawReader<long>(first, 0, new(0, "id", typeof(long), false)));
        }
        var ordinaryInteger = new ResultColumn(0, "amount", SqlTypes.Int64.Descriptor);
        Throws("KORM-MAP-002", () => services.ValidateResult(ordinaryInteger, castMember));
        cmd.CommandText = "SELECT 9223372036854775807 + 1, sum(1.5)";
        using (var promoted = cmd.ExecuteReader())
        {
            Check(promoted.Read());
            Throws("KORM-MAP-002", () => services.BindReader<long>(SqlTypes.Int64.Descriptor)(promoted, 0));
            Check(services.BindReader<double?>(SqlTypes.NullableFloat64.Descriptor, "aggregate.floating.double")(promoted, 1) == 1.5);
        }
        Throws("KORM-MAP-002", () => services.BindReader<long>(SqlTypes.NullableInt64.Descriptor));
        var json = AdvancedTypeCatalog.Json;
        Throws("KORM-BIND-005", () => services.ValidateValue(json, default, new(default, -1, 0, "p0", json.Descriptor)));
        cmd.CommandText = "SELECT 1 UNION ALL SELECT NULL UNION ALL SELECT '2'";
        using(var r = cmd.ExecuteReader())
        {
            Check(r.Read());
            var read = services.BindRawDynamicReader(r,0);
            read(r,0);
            Check(r.Read());
            read(r,0);
            Check(r.Read());
            Throws("KORM-MAP-002", () => read(r,0));
        }
    }
    private static void Throws(string code, Action run)
    {
        try { run(); } catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new Exception("Expected "+code);
    }
}
