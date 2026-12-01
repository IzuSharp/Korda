using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class AdvancedTests
{
    internal static async Task RoundTrip(MySqlConnection db, MySqlServices services)
    {
        await using var session = OrmSession.Borrow(db, services.Profile, services);
        var jsonNull = Sql.Select(Sql.Value(Sql.Json(null))).Single(session);
        var sqlNull = Sql.Select(Sql.Value((JsonText?)null)).Single(session);
        var length = Sql.Select(Sql.JsonArrayLength(Sql.Value(Sql.Json("[null,17]")))).Single(session);
        if (jsonNull.JsonData() != "null" || sqlNull is not null || length != 2)
            throw new Exception("A projected JSON parameter or its array length changed its SQL type or value.");
        var array = Sql.JsonArray(Sql.Literal<string?>(null));
        var present = Sql.Select(Sql.JsonGetElement(array, Sql.Zero())).Single(session);
        var missing = Sql.Select(Sql.JsonGetElement(array, Sql.One())).Single(session);
        if (present?.JsonData() != "null" || missing.HasValue)
            throw new Exception("JSON extraction lost a JSON null or assigned a value to a missing element.");
        string json = """{"n":17,"v":"O'Reilly"}""";
        var local = new DateTime(2032, 3, 4, 5, 6, 7, DateTimeKind.Unspecified).AddTicks(1234560);
        var instant = new DateTimeOffset(DateTime.SpecifyKind(local,DateTimeKind.Utc));
        await using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TEMPORARY TABLE korda_driver_codecs (
                small_value SMALLINT, large_value BIGINT UNSIGNED, logical TINYINT,
                uuid_value CHAR(36), doc JSON, bin BINARY(2), stamp DATETIME(6), instant TIMESTAMP(6)
            )
            """;
        await command.ExecuteNonQueryAsync();
        var uuid = Guid.NewGuid();
        try
        {
            command.CommandText = "INSERT INTO korda_driver_codecs VALUES (@small,@large,@logical,@uuid,@doc,@bin,@stamp,@instant)";
            Add(SqlTypes.Int16,short.MinValue,"small");
            Add(SqlTypes.UInt64,ulong.MaxValue,"large");
            Add(SqlTypes.Boolean,true,"logical");
            Add(SqlTypes.Uuid,uuid,"uuid");
            Add(AdvancedTypeCatalog.Json,JsonText.Parse(json),"doc");
            Add(SqlTypes.Binary,new byte[]{0,255},"bin");
            Add(SqlTypes.Timestamp,local,"stamp");
            Add(SqlTypes.TimestampTz,instant,"instant");
            await command.ExecuteNonQueryAsync();
            command.Parameters.Clear();
            command.CommandText = "SELECT small_value,large_value,logical,uuid_value,doc,bin,stamp,instant, JSON_UNQUOTE(JSON_EXTRACT(doc,'$.n')),JSON_UNQUOTE(JSON_EXTRACT(doc,'$.v')) FROM korda_driver_codecs";
            await using (var row = await command.ExecuteReaderAsync())
            {
                if (!await row.ReadAsync()) throw new Exception("Missing codec fixture row.");
                if (Cell(0) is not DynamicCell<short?> {Value:short.MinValue} ||
                    Cell(1) is not DynamicCell<ulong?> {Value:ulong.MaxValue} ||
                    Cell(3) is not DynamicCell<string> s || s.Value != uuid.ToString("D") ||
                    Cell(5) is not DynamicCell<byte[]> b || !b.Value.SequenceEqual(new byte[]{0,255}))
                    throw new Exception("Dynamic mapping changed signedness, CHAR or binary identity.");
                var jsonCell = Cell(4);
                if (services.Profile.Family == DatabaseFamily.MySql ? jsonCell is not DynamicCell<JsonText?> : jsonCell is not DynamicCell<string>)
                    throw new Exception("Dynamic mapping lost family-specific JSON metadata.");
                if (!Read<bool>(2) || Read<Guid>(3) != uuid ||
                    !Read<JsonText>(4).ToString().Contains("O'Reilly",StringComparison.Ordinal) ||
                    row.GetString(8) != "17" || row.GetString(9) != "O'Reilly" ||
                    Read<DateTime>(6) != local || Read<DateTime>(6).Kind != DateTimeKind.Unspecified ||
                    Read<DateTimeOffset>(7) != instant)
                    throw new Exception("Typed JSON, bool, UUID or timestamp roundtrip failed.");
                ScalarTests.Reject("KORM-MAP-002",() => Cell(2));
                ScalarTests.Reject("KORM-MAP-002",() => Read<long>(1));

                DynamicCell Cell(int i) => services.BindRawDynamicReader(row,i)(row,i);
                T Read<T>(int i) => services.BindRawReader<T>(row,i,new(i,row.GetName(i),typeof(T),false))(row,i);
            }
            command.CommandText = "UPDATE korda_driver_codecs SET logical=2,doc=NULL";
            await command.ExecuteNonQueryAsync();
            command.CommandText = "SELECT logical,doc FROM korda_driver_codecs";
            await using (var invalid = await command.ExecuteReaderAsync())
            {
                if (!await invalid.ReadAsync()) throw new Exception("Missing invalid boolean row.");
                var booleanReader = services.BindRawReader<bool>(invalid,0,new(0,"logical",typeof(bool),false));
                ScalarTests.Reject("KORM-TYPE-005",() => booleanReader(invalid,0));
                var doc = services.BindRawReader<JsonText?>(invalid,1,new(1,"doc",typeof(JsonText?),true));
                if (doc(invalid,1) != null) throw new Exception("SQL NULL became JSON data.");
            }
            foreach (string text in new[] { "null", "\"null\"" })
            {
                command.CommandText = "UPDATE korda_driver_codecs SET doc=@value";
                Add(AdvancedTypeCatalog.Json, JsonText.Parse(text), "value");
                await command.ExecuteNonQueryAsync();
                command.Parameters.Clear();
                command.CommandText = "SELECT doc FROM korda_driver_codecs";
                await using var result = await command.ExecuteReaderAsync();
                if (!await result.ReadAsync()) throw new Exception("Missing JSON fixture row.");
                var read = services.BindRawReader<JsonText?>(result, 0, new(0, "doc", typeof(JsonText?), true));
                if (read(result, 0)?.ToString() != text) throw new Exception("JSON literal and JSON string null were conflated.");
            }
        }
        finally
        {
            command.CommandText = "DROP TEMPORARY TABLE korda_driver_codecs";
            await command.ExecuteNonQueryAsync();
        }

        void Add<T>(SqlType<T> type,T value,string name)
        {
            int i = command.Parameters.Count;
            var occurrence = new ParameterOccurrence(new(i+1),0,i,name,type.Descriptor);
            command.Parameters.Add(services.Parameters.Create(command,type,value,occurrence));
        }
    }
}
