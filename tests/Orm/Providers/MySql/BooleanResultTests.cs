using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class BooleanResultTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, MySqlServices services)
    {
        foreach (bool? left in new bool?[] { true, false, null })
        foreach (bool? right in new bool?[] { true, false, null })
        {
            var predicate = Sql.Condition(left).Xor(Sql.Condition(right));
            if (await Sql.Select(Sql.Field(predicate)).SingleAsync(session) != (left ^ right))
                throw new Exception("A Boolean projection changed a three-valued XOR result.");
        }

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT CAST(2 AS SIGNED), CAST(18446744073709551615 AS UNSIGNED), 1.0, '1', NULL";
        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new Exception("Missing Boolean result wire row.");
        var type = SqlTypes.NullableBoolean.Descriptor;
        void Validate(int i) => services.ValidateReaderColumn(reader, i, new(i, "flag", type), new(i, "flag", typeof(bool?), true));
        var decode = services.BindReader<bool?>(type);
        for (int i = 0; i < 2; i++)
        {
            Validate(i);
            ScalarTests.Reject("KORM-TYPE-005", () => decode(reader, i));
            ScalarTests.Reject("KORM-MAP-002", () => services.BindRawReader<bool?>(reader, i, new(i, "flag", typeof(bool?), true)));
        }
        foreach (int invalid in new[] { 2, 3 }) ScalarTests.Reject("KORM-MAP-002", () => Validate(invalid));
        Validate(4);
        if (decode(reader, 4).HasValue) throw new Exception("Typed SQL NULL was converted to a Boolean value.");
    }
}
