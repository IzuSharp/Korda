using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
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
        cmd.CommandText = "SELECT 32767, -32768, 2147483647, NULL, 2147483648, 2, '123', 9223372036854775807";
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
            Throws("KORM-TYPE-005", () => services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor)(r,7));
            Throws("KORM-MAP-002", () => services.BindRawDynamicReader(r,3));
        }
        cmd.CommandText = "SELECT 32768, -32769, 'bad', '1.00'";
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
