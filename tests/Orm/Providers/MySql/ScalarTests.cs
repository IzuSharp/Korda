using System.Data;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class ScalarTests
{
    internal static async Task Run(MySqlConnection connection, MySqlServices services)
    {
        await using var cmd = connection.CreateCommand();
        var amount = SqlTypes.Define<decimal>(new(new("decimal"),typeof(decimal),SqlNullability.NonNull,new(Precision:5,Scale:2)));
        var decimalUse = Use(amount, "amount");
        services.ValidateValue(amount,999.99m,decimalUse);
        Reject("KORM-BIND-005",() => services.ValidateValue(amount,1000m,decimalUse));
        Reject("KORM-BIND-005",() => services.ValidateValue(amount,1.001m,decimalUse));
        Reject("KORM-BIND-005",() => services.ValidateValue(SqlTypes.Timestamp,new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc),Use(SqlTypes.Timestamp,"local")));
        Reject("KORM-BIND-005",() => services.ValidateValue(SqlTypes.DayToSecond,TimeSpan.FromTicks(1),Use(SqlTypes.DayToSecond,"micros")));
        var binary = new byte[]{0,255};
        var frozen = ParameterCapture.Capture(SqlTypes.Binary,binary);
        binary[0] = 17;
        services.PrepareWriter(SqlTypes.Binary).Add(cmd,frozen,Use(SqlTypes.Binary,"frozen"));
        var interval = TimeSpan.FromTicks(-123456780);
        cmd.Parameters.Add(services.Parameters.Create(cmd,SqlTypes.DayToSecond,interval,Use(SqlTypes.DayToSecond,"elapsed")));
        cmd.CommandText = "SELECT UNCOMPRESS(COMPRESS(@frozen)), CAST(@elapsed AS SIGNED), CAST('9223372036854775807' AS SIGNED), CAST(@elapsed AS SIGNED)*-1";
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new Exception("Expected scalar test row.");
        var readMicros = services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor);
        if (!reader.GetFieldValue<byte[]>(0).SequenceEqual(new byte[]{0,255}) || readMicros(reader,1) != interval ||
            readMicros(reader,3) != -interval) throw new Exception("Binary capture or interval sign changed.");
        Reject("KORM-TYPE-005", () => readMicros(reader,2));
    }

    internal static void Reject(string code,Action check)
    {
        try { check(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new Exception("Expected " + code);
    }

    private static ParameterOccurrence Use<T>(SqlType<T> type,string name) => new(new(1),0,0,name,type.Descriptor);
}
