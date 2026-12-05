using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

public static class ResultProviderCases
{
    public static async Task Run(OrmSession session, DbConnection connection, Func<DbTransaction, Task<OrmSession>> borrow)
    {
        Require(!RuntimeFeature.IsDynamicCodeSupported);
        var profile = session.Profile;
        if (profile.Family != DatabaseFamily.Sqlite) await ProcedureOutputCases.Run(session, connection);
        await using var probe = connection.CreateCommand();
        probe.CommandText = "create temporary table grid_numbers(amount bigint not null primary key)";
        await probe.ExecuteNonQueryAsync();
        probe.CommandText = "insert into grid_numbers values(11),(13),(37),(38),(39),(41),(42),(43)";
        await probe.ExecuteNonQueryAsync();
        var shape = ResultShape.Flat([new(0, "amount", SqlTypes.Int64.Descriptor)]);
        var value = Sql.Param("value", SqlTypes.Int64);
        bool numbered = profile.Placeholders == PlaceholderStyle.Numbered;
        var marker = numbered ? "$1" : "@p0";
        var query = SqlTemplates.Declare<long>($"select amount from grid_numbers where amount={marker}", profile,
            [new(value.Id, -1, 0, numbered ? "" : "p0", value.Type.Descriptor)], shape);
        ExecutionCommand Select(long n) => query.Bind(ParameterValues.Empty.With(value, n)).AsCommand();
        var tuple = await BatchPlan.Create(Select(11), Select(13)).QueryMultipleAsync<long, long>(session);
        Require(tuple.Item1.SequenceEqual([11]) && tuple.Item2.SequenceEqual([13]));
        const string first = "select amount from grid_numbers where amount in (37,38) order by amount";
        const string last = "select amount as other from grid_numbers where amount=39";
        var text = new ExecutionCommand($"{first}; {last}", profile, CommandType.Text, new(),
            new RuntimeExecutionArguments(new(new("multi-result-provider"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
        await using (var grid = await text.QueryMultipleAsync(session))
        {
            await foreach (long row in grid.StreamAsync<long>()) { Require(row == 37); break; }
            Require(grid.ResultIndex == 1 && await grid.ReadSingleAsync<long>() == 39);
            await grid.CompleteAsync();
            Require(grid.IsCompleted);
        }
        RowMappings<long, long>.EnsureRegistered();
        RowMappings<long, long, long>.EnsureRegistered();
        probe.CommandText = "create temporary table grid_shapes(a bigint not null, b bigint not null, c bigint not null)";
        await probe.ExecuteNonQueryAsync();
        probe.CommandText = "insert into grid_shapes values(17,19,0),(23,29,31)";
        await probe.ExecuteNonQueryAsync();
        const string two = "select b as Value2, a as Value1 from grid_shapes where a=17";
        const string three = "select c as Value3, a as Value1, b as Value2 from grid_shapes where a=23";
        var distinct = new ExecutionCommand($"{two}; {three}", profile, CommandType.Text, new(),
            new RuntimeExecutionArguments(new(new("distinct-mapped-rows"), [], ParameterValues.Empty)), ExecutionResultContract.UnknownRaw);
        var mapped = await distinct.QueryMultipleAsync<Row<long, long>, Row<long, long, long>>(session);
        Require(mapped.Item1.Single() == new Row<long, long>(17, 19));
        Require(mapped.Item2.Single() == new Row<long, long, long>(23, 29, 31));
        probe.CommandText = "create temporary table grid_rollback(amount bigint)";
        await probe.ExecuteNonQueryAsync();
        var write = SqlTemplates.DeclareMutation("insert into grid_rollback values(40)", profile, [])
            .Bind(ParameterValues.Empty).AsCommand();
        await using var incomplete = await BatchPlan.Create(write, Select(41), Select(42)).QueryMultipleAsync(session,
            new(TransactionMode: BatchTransactionMode.Atomic));
        Require(incomplete.ReadFirst<long>() == 41);
        await incomplete.DisposeAsync();
        Require(!incomplete.IsCompleted && connection.State == ConnectionState.Open);
        probe.CommandText = "select count(*) from grid_rollback";
        Require(Convert.ToInt64(await probe.ExecuteScalarAsync()) == 0);
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await using var borrowed = await borrow(transaction);
            foreach (bool complete in new[] { false, true })
            {
                var callerWrite = SqlTemplates.DeclareMutation("insert into grid_rollback values(53)", profile, [])
                    .Bind(ParameterValues.Empty).AsCommand();
                await using var grid = await BatchPlan.Create(callerWrite, Select(41), Select(42)).QueryMultipleAsync(borrowed);
                Require(await grid.ReadFirstAsync<long>() == 41);
                if (complete) await grid.CompleteAsync(); else await grid.DisposeAsync();
                Require(grid.IsCompleted == complete && connection.State == ConnectionState.Open);
            }
            probe.Transaction = transaction;
            Require(Convert.ToInt64(await probe.ExecuteScalarAsync()) == 2);
            await transaction.RollbackAsync();
            probe.Transaction = null;
        }
        Require(Convert.ToInt64(await probe.ExecuteScalarAsync()) == 0);
        using var final = Select(43).QueryMultiple(session);
        Require(final.ReadSingle<long>() == 43);
        final.Complete();
    }

    private static void Require(bool value, [CallerArgumentExpression(nameof(value))] string? message = null)
    {
        if (!value) throw new InvalidDataException(message);
    }
}
