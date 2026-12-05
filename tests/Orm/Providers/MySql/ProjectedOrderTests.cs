using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class ProjectedOrderTests
{
    internal static async Task Run(OrmSession session, SqlProfile profile, MySqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE projected_order(id INT PRIMARY KEY,k INT); " +
            "INSERT INTO projected_order VALUES(1,30),(2,NULL),(3,10),(4,NULL),(5,20)";
        await command.ExecuteNonQueryAsync();
        try
        {
            var table = Table.Define(Sql.Name("projected_order"));
            var id = table.Column("id", SqlTypes.Int32);
            var key = table.Column("k", SqlTypes.NullableInt32);
            var random = Sql.Rand().As("sample");
            var samples = await Sql.Select(random).From(table).OrderBy(random.Asc().NullsLast()).ToListAsync(session);
            if (samples.Count != 5 || !samples.SequenceEqual(samples.Order()))
                throw new InvalidOperationException("The server ordered by a different RAND() evaluation.");

            var uuid = Sql.Uuid().As("token");
            var byUuid = Sql.Select(uuid).From(table).OrderBy(uuid.Asc().NullsLast());
            var uuids = await byUuid.ToListAsync(session);
            if (uuids.Count != 5 || uuids.Distinct().Count() != 5 ||
                !SqlRenderer.Render(byUuid, profile).Sql.EndsWith("ORDER BY 1 ASC", StringComparison.Ordinal))
                throw new InvalidOperationException("The server must reuse the five projected UUIDs.");

            foreach (var function in new[] { Sql.RowNumber(), Sql.Rank(), Sql.DenseRank() })
            {
                var rank = function.Over(Sql.Window().OrderBy(id.Asc())).As("position");
                var rows = await Sql.Select(rank).From(table).OrderBy(rank.Desc().NullsFirst()).ToListAsync(session);
                if (!rows.SequenceEqual(new long[] { 5, 4, 3, 2, 1 }))
                    throw new InvalidOperationException("The projected ranking did not determine the result order.");
            }

            // LAST_INSERT_ID(expr) stores the value on this physical connection.
            command.CommandText = "SELECT LAST_INSERT_ID(0)";
            await command.ExecuteScalarAsync();
            var evaluated = Sql.Fragment(profile, "LAST_INSERT_ID(LAST_INSERT_ID() + 1) > 0").AsCondition();
            var observed = Sql.Case(SqlTypes.NullableInt32).When(evaluated, key).End().As("observed");
            var all = Sql.Select(observed).From(table);
            var distinct = Sql.SelectDistinct(observed).From(table);
            var nativeOrder = distinct.OrderBy(observed.Desc().NullsLast());
            var metadata = SqlRenderer.Render(nativeOrder, profile).Result.Columns[0];
            string? expectedCodec = profile.Family == DatabaseFamily.MySql ? "cast.int32.checked" : null;
            if (metadata.Type != SqlTypes.NullableInt32.Descriptor || metadata.ConversionId != expectedCodec)
                throw new InvalidOperationException("The materialized signed CASE must retain its logical Int32 identity.");
            var ordered = await nativeOrder.ToListAsync(session);
            command.CommandText = "SELECT LAST_INSERT_ID()";
            long calls = Convert.ToInt64(await command.ExecuteScalarAsync());
            if (!ordered.SequenceEqual(new int?[] { 30, 20, 10, null }) || calls != 5)
                throw new InvalidOperationException($"Observed {calls} evaluations and distinct values [{string.Join(",", ordered)}].");

            foreach (var unsupported in new[] { all.OrderBy(observed.Desc().NullsLast(), id.Asc()),
                all.OrderBy(observed.Asc().NullsLast()), distinct.OrderBy(observed.Asc().NullsLast()) })
            {
                try
                {
                    SqlRenderer.Render(unsupported, profile);
                    throw new InvalidOperationException("The nullable sort would evaluate a volatile projection again.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-006" && error.Operation == "order.nulls") { }
            }
        }
        finally
        {
            command.CommandText = "DROP TEMPORARY TABLE projected_order";
            await command.ExecuteNonQueryAsync();
        }
    }
}
