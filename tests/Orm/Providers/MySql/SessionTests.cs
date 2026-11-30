using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class SessionTests
{
    internal static async Task CallerTransaction(MySqlConnection connection, MySqlServices services, OrmSession session)
    {
        var profile = services.Profile;
        await using var ddl = connection.CreateCommand();
        ddl.CommandText = "CREATE TEMPORARY TABLE korda_driver_tx (id BIGINT NOT NULL PRIMARY KEY)";
        await ddl.ExecuteNonQueryAsync();
        try
        {
            var table = Table.Define(new(["korda_driver_tx"]));
            var id = table.Column("id", SqlTypes.Int64);
            var rows = Sql.Select(id).From(table).OrderBy(id.Asc());
            await using (var transaction = await connection.BeginTransactionAsync())
            {
                await using (var borrowed = await MySqlSession.BorrowAsync(connection, profile.Family, transaction))
                {
                    await Insert(1).ExecuteAsync(borrowed);
                    await Sql.Savepoint("keep_one").ExecuteAsync(borrowed);
                    await Insert(99).ExecuteAsync(borrowed);
                    await Sql.Rollback().ToSavepoint("keep_one").ExecuteAsync(borrowed);
                    await Sql.ReleaseSavepoint("keep_one").ExecuteAsync(borrowed);
                    await Insert(2).ExecuteAsync(borrowed);
                }
                await transaction.CommitAsync();
            }
            await using (var transaction = await connection.BeginTransactionAsync())
            {
                await using (var borrowed = await MySqlSession.BorrowAsync(connection, profile.Family, transaction))
                    await Insert(88).ExecuteAsync(borrowed);
                await transaction.RollbackAsync();
                try
                {
                    await using var invalid = await MySqlSession.BorrowAsync(connection, profile.Family, transaction);
                    throw new InvalidOperationException("The completed caller transaction was admitted.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }
            }
            try
            {
                await Insert(77).ExecuteAsync(session, new CancellationToken(true));
                throw new InvalidOperationException("The pre-cancelled insert completed.");
            }
            catch (OperationCanceledException) { }
            await using (var stream = rows.StreamAsync(session).GetAsyncEnumerator())
            {
                if (!await stream.MoveNextAsync() || stream.Current != 1L)
                    throw new InvalidOperationException("The first committed row was missing.");
            }
            if (!(await rows.ToListAsync(session)).SequenceEqual([1L, 2L]))
                throw new InvalidOperationException("Borrowing, savepoint, cancellation or stream cleanup changed committed rows.");

            var ids = Sql.ListParam("ids", SqlTypes.Int64);
            var shape = ResultShape.Flat([new(0, "id", SqlTypes.Int64.Descriptor)]);
            ImmutableArray<ParameterOccurrence> occurrences = [
                new ParameterOccurrence(ids.Id, 1, 0, "p0", SqlTypes.Int64.Descriptor),
                new ParameterOccurrence(ids.Id, 0, 1, "p1", SqlTypes.Int64.Descriptor),
                new ParameterOccurrence(ids.Id, 1, 2, "p2", SqlTypes.Int64.Descriptor)
            ];
            var ordered = SqlTemplates.Declare<long>(
                "SELECT id FROM korda_driver_tx WHERE id=@p0 AND @p1=1 AND @p2=2", profile,
                occurrences, [new(ids.Id, SqlTypes.Int64.Descriptor, 2)], shape);
            var single = SqlTemplates.Declare<long>("SELECT id FROM korda_driver_tx WHERE id=@p0", profile,
                [new(ids.Id, 0, 0, "p0", SqlTypes.Int64.Descriptor)], [new(ids.Id, SqlTypes.Int64.Descriptor, 1)], shape);
            var empty = SqlTemplates.Declare<long>("SELECT id FROM korda_driver_tx WHERE 1=0", profile,
                [], [new(ids.Id, SqlTypes.Int64.Descriptor, 0)], shape);
            if (await ordered.Bind(ParameterValues.Empty.WithList(ids, [1L, 2L])).SingleAsync(session) != 2 ||
                await single.Bind(ParameterValues.Empty.WithList(ids, [1L])).SingleAsync(session) != 1 ||
                (await empty.Bind(ParameterValues.Empty.WithList(ids, Array.Empty<long>())).ToListAsync(session)).Count != 0)
                throw new InvalidOperationException("A physical list occurrence changed index, order or cardinality.");

            await NestedPayloads.Run(connection, services, table, id);
            Mutation Insert(long value) => Sql.InsertInto(table, id).Values(Sql.Value(value, SqlTypes.Int64));
        }
        finally
        {
            ddl.CommandText = "DROP TEMPORARY TABLE korda_driver_tx";
            await ddl.ExecuteNonQueryAsync();
        }
    }
}
