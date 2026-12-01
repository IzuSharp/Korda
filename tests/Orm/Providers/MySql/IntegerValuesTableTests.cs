using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class IntegerValuesTableTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, SqlProfile profile)
    {
        await Values(SqlTypes.NullableInt8, sbyte.MinValue, sbyte.MaxValue, MySqlDbType.Int64);
        await Values(SqlTypes.NullableUInt8, byte.MinValue, byte.MaxValue, MySqlDbType.UInt64);
        await Values(SqlTypes.NullableUInt16, ushort.MinValue, ushort.MaxValue, MySqlDbType.UInt64);
        await Values(SqlTypes.NullableUInt32, uint.MinValue, uint.MaxValue, MySqlDbType.UInt64);
        var max = BigInteger.Pow(10, 65) - 1;
        await Values(SqlTypes.NullableDecimalInteger, -max, max, MySqlDbType.NewDecimal);

        async Task Values<T>(SqlType<T?> type, T low, T high, MySqlDbType expectedWire) where T : struct
        {
            var source = Sql.Values(Sql.Row(Sql.Value<T?>(null, type)), Sql.Row(Sql.Value<T?>(low, type)), Sql.Row(Sql.Literal<T?>(high, type)));
            var col = source.Column("c1", type);
            var result = await Sql.Select(col).From(source).OrderBy(col.Asc()).ToListAsync(session);
            if (!result.SequenceEqual(new T?[] { null, low, high }))
                throw new Exception($"VALUES changed a {type.Descriptor.Id.Value} endpoint or SQL NULL.");

            var literals = Sql.Values(Sql.Row(Sql.Literal<T?>(null, type)), Sql.Row(Sql.Literal<T?>(high, type)));
            var lit = literals.Column("c1", type);
            await using var command = connection.CreateCommand();
            command.CommandText = SqlRenderer.Render(Sql.Select(lit).From(literals), profile).Sql;
            await using var reader = await command.ExecuteReaderAsync();
            if (reader.GetColumnSchema()[0] is not MySqlDbColumn column || column.ProviderType != expectedWire)
                throw new Exception($"Expected {type.Descriptor.Id.Value} VALUES to report {expectedWire}.");
        }
    }
}
