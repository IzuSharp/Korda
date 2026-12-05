using System.Globalization;
using System.Numerics;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class MariaStoredJsonIntegerTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TEMPORARY TABLE stored_json_integer_results(id INT PRIMARY KEY, document LONGTEXT,
                selector TEXT, missing DECIMAL(65,0), invalid DECIMAL(65,0))
            """;
        await command.ExecuteNonQueryAsync();
        var maximum = BigInteger.Pow(10, 65) - 1;
        command.CommandText = """
            INSERT INTO stored_json_integer_results VALUES
                (1,CONCAT('{"n":',@maximum,'}'),'$.n',11,-11),
                (2,'{"n":"12"}','$.n',12,-12),
                (3,'{"n":7}','$.missing',13,-13),
                (4,'{"n":7}',NULL,14,-14),
                (5,NULL,'$.n',15,-15),
                (6,'{"items":[1,2]}','$.items[*]',16,-16),
                (7,CONCAT('{"v":0.',REPEAT('0',150000),'1e150001}'),'$.v',17,-17),
                (8,'{"n":3,"unused":0e-16384}','$.n',18,-18)
            """;
        command.Parameters.AddWithValue("@maximum", maximum.ToString(CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
        BigInteger?[] expected = [maximum, -12, 13, -14, null, -16, 1];
        for (int i = 0; i < expected.Length; i++)
        {
            var actual = await MariaStoredJsonIntegerQuery.Read(session, i + 1);
            if (actual != expected[i])
                throw new InvalidDataException($"Stored JSON integer row {i + 1} returned {actual}, expected {expected[i]}.");
        }
        await VerifyValues(session, connection, maximum);
        try { _ = await MariaStoredJsonIntegerQuery.Read(session, 8); }
        catch (MySqlException ex) when (ex.Number == 1690 && ex.SqlState == "22003") { return; }
        throw new InvalidDataException("An unselected sibling exceeded the input numeric range.");
    }

    private static async Task VerifyValues(OrmSession session, MySqlConnection connection, BigInteger maximum)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE selected AS SELECT * FROM stored_json_integer_results";
        await command.ExecuteNonQueryAsync();
        command.CommandText = """
            INSERT INTO selected VALUES
                (9,'{"n":" -0x_FF "}','$.n',19,-19),
                (10,'{"n":"-0x_F__F"}','$.n',20,-20),
                (11,'{"n":null}','$.n',21,-21),
                (12,'{"n":"1e-20000"}','$.n',22,-22),
                (13,'{"n":"1e65"}','$.n',23,-23)
            """;
        await command.ExecuteNonQueryAsync();
        (int Id, BigInteger? Expected)[] cases = [(1, maximum), (2, 12), (3, 13), (4, -14),
            (5, null), (6, -16), (7, 1), (9, -255), (10, -20), (11, null), (12, -22)];
        foreach (var (id, expected) in cases)
        {
            var actual = await MariaStoredJsonIntegerQuery.ReadValue(session, id);
            if (actual != expected)
                throw new InvalidDataException($"Stored JSON_VALUE integer row {id} returned {actual}, expected {expected}.");
        }
        foreach (int id in new[] { 8, 13 })
        {
            try { _ = await MariaStoredJsonIntegerQuery.ReadValue(session, id); }
            catch (MySqlException ex) when (ex.Number == 1690 && ex.SqlState == "22003") { continue; }
            throw new InvalidDataException($"Expected stored JSON_VALUE integer row {id} to report numeric overflow.");
        }
    }
}
