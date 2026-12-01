using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class IntegerValueCases
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, MySqlServices services)
    {
        async Task Project<T>(T value, MySqlDbType wire) where T : struct
        {
            var type = Sql.GetDataType<T>();
            await using var command = connection.CreateCommand();
            var parameter = (MySqlParameter)services.Parameters.Create(command, type, value,
                new(default, -1, 0, "n", type.Descriptor));
            if (parameter.MySqlDbType != wire || (wire == MySqlDbType.NewDecimal && (parameter.Precision != 65 || parameter.Scale != 0)))
                throw new Exception("Incorrect exact integer parameter metadata.");
            if (!EqualityComparer<T>.Default.Equals(await Sql.Select(Sql.Value(value)).SingleAsync(session), value) ||
                !EqualityComparer<T>.Default.Equals(await Sql.Select(Sql.Literal(value)).SingleAsync(session), value) ||
                await Sql.Select(Sql.Value((T?)null)).SingleAsync(session) is not null ||
                await Sql.Select(Sql.Literal((T?)null)).SingleAsync(session) is not null)
                throw new Exception("The integer projection changed its value or declared nullability.");
        }

        await Project(sbyte.MinValue, MySqlDbType.Byte);
        await Project(sbyte.MaxValue, MySqlDbType.Byte);
        await Project(byte.MaxValue, MySqlDbType.UByte);
        await Project(ushort.MaxValue, MySqlDbType.UInt16);
        await Project(uint.MaxValue, MySqlDbType.UInt32);
        var widerOutput = new MySqlParameter { MySqlDbType = MySqlDbType.UInt64, Value = 65535ul };
        if (services.ReadOutput(widerOutput, SqlTypes.UInt16) != ushort.MaxValue)
            throw new Exception("A widened integral output lost its declared range.");
        widerOutput.Value = 65536ul;
        ScalarTests.Reject("KORM-TYPE-005", () => services.ReadOutput(widerOutput, SqlTypes.UInt16));
        var limit = BigInteger.Pow(10, 65);
        await Project(limit - 1, MySqlDbType.NewDecimal);
        await Project(1 - limit, MySqlDbType.NewDecimal);
        foreach (var outside in new[] { limit, -limit })
        {
            var type = SqlTypes.DecimalInteger;
            ScalarTests.Reject("KORM-BIND-005", () => services.ValidateValue(type, outside, new(default, -1, 0, "v", type.Descriptor)));
        }

        await using var schema = connection.CreateCommand();
        schema.CommandText = """
            CREATE TEMPORARY TABLE a02_integer_wires (
                a TINYINT,b TINYINT UNSIGNED,c SMALLINT,d SMALLINT UNSIGNED,e MEDIUMINT,
                f MEDIUMINT UNSIGNED,g INT,h INT UNSIGNED,i BIGINT,j BIGINT UNSIGNED)
            """;
        await schema.ExecuteNonQueryAsync();
        schema.CommandText = "INSERT INTO a02_integer_wires VALUES (7,7,7,7,7,7,7,7,7,7)";
        await schema.ExecuteNonQueryAsync();
        schema.CommandText = """
            SELECT a,b,c,d,e,f,g,h,i,j,-129,128,-1,256,65536,4294967296,
                   CAST('18446744073709551615' AS UNSIGNED),CAST('7.000' AS DECIMAL(6,3)),CAST('7.001' AS DECIMAL(6,3)),
                   7e0,'7' FROM a02_integer_wires
            """;
        {
            await using var row = await schema.ExecuteReaderAsync();
            if (!await row.ReadAsync()) throw new Exception("Missing integer wire row.");
            void Wires<T>(SqlType<T> type, T seven, params int[] overflows)
            {
                var decode = services.BindReader<T>(type.Descriptor);
                for (int i = 0; i < 10; i++)
                    if (!EqualityComparer<T>.Default.Equals(decode(row, i), seven)) throw new Exception("Wrong wire conversion.");
                foreach (int i in overflows) ScalarTests.Reject("KORM-TYPE-005", () => decode(row, i));
                ScalarTests.Reject("KORM-MAP-002", () => decode(row, 19));
                ScalarTests.Reject("KORM-MAP-002", () => decode(row, 20));
            }
            Wires(SqlTypes.Int8, (sbyte)7, 10, 11, 16);
            Wires(SqlTypes.UInt8, (byte)7, 12, 13, 16);
            Wires(SqlTypes.UInt16, (ushort)7, 12, 14, 16);
            Wires(SqlTypes.UInt32, 7u, 12, 15, 16);
            Wires(SqlTypes.DecimalInteger, new BigInteger(7), 18);
            var decimalInteger = services.BindReader<BigInteger>(SqlTypes.DecimalInteger.Descriptor);
            if (decimalInteger(row, 16) != ulong.MaxValue || decimalInteger(row, 17) != 7)
                throw new Exception("Exact DECIMAL or unsigned 64-bit result lost precision.");
        }
        schema.CommandText = "DROP TEMPORARY TABLE a02_integer_wires";
        await schema.ExecuteNonQueryAsync();
    }
}
