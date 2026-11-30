using System.Data;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Outputs(NpgsqlConnection conn, PostgreSqlServices services)
    {
        async Task<T> Call<T>(string name, SqlType<T> type, T input)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = name;
            var parameter = services.Parameters.CreateOutput(ParameterTarget.For(cmd), type, ParameterDirection.InputOutput,
                input, new(default, -1, 0, "value", type.Descriptor));
            cmd.Parameters.Add(parameter);
            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync()) { }
            }
            return services.ReadOutput(parameter, type);
        }
        Check(await Call("bump", SqlTypes.Int64, 41L) == 42L);
        Check(await Call("clear_value", SqlTypes.NullableInt64, (long?)41L) == null);
        try { await Call("clear_value", SqlTypes.Int64, 41L); throw new Exception("Required NULL output accepted"); }
        catch(KordaOrmException error) when (error.Code == "KORM-MAP-003") { }

        await using var aggregate = conn.CreateCommand();
        aggregate.CommandText = "SELECT sum(i),sum(i::bigint) FROM generate_series(1,5) AS i";
        await using var values = await aggregate.ExecuteReaderAsync();
        Check(await values.ReadAsync());
        var read = services.BindReader<decimal?>(SqlTypes.NullableDecimal.Descriptor, "aggregate.int-sum.decimal");
        Check(read(values,0) == 15m && read(values,1) == 15m);
    }
}
