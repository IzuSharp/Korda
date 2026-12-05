using System.Data;
using System.Data.Common;
using Dapper;
using System.Runtime.CompilerServices;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

/// <summary>Runs the same transaction and parameter-isolation observations against one selected Korda driver.</summary>
public static class ProviderCases
{
    public static async Task Run(OrmSession session, DbConnection connection, Func<DbTransaction, Task<OrmSession>> borrow)
    {
        Require(!RuntimeFeature.IsDynamicCodeSupported);
        await MixedMutations(session, connection);
        var profile = session.Profile;
        bool sqlite = profile.Family == DatabaseFamily.Sqlite;
        bool mysql = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        await using var setup = connection.CreateCommand();
        setup.CommandText = "create temporary table batch_probe(n bigint primary key)";
        await setup.ExecuteNonQueryAsync();
        var value = Sql.Param("number", SqlTypes.Int64);
        var marker = profile.Placeholders == PlaceholderStyle.Numbered ? "$1" : "@p0";
        var insert = SqlTemplates.DeclareMutation($"insert into batch_probe values({marker})", profile,
            [new(value.Id, -1, 0, marker == "$1" ? "" : "p0", value.Type.Descriptor)]);
        ExecutionCommand Entry(long n) => insert.Bind(ParameterValues.Empty.With(value, n)).AsCommand();
        var plan = BatchPlan.Create(Entry(10), Entry(20));
        if (sqlite)
        {
            try { _ = plan.ExecuteAsync(session, new(BatchTransport.NativeRequired)); throw new InvalidDataException(); }
            catch (InvalidOperationException e) when (Equals(e.Data["KordaCode"], "KORM-BATCH-CAPABILITY")) { }
        }
        var result = await plan.ExecuteAsync(session);
        Require(result.Kind == (sqlite ? BatchExecutionKind.Sequential : BatchExecutionKind.ProviderBatch));
        Require(result.RecordsAffected == 2 && result.Commands.Select(c => c.RecordsAffected).SequenceEqual(mysql ? [null, null] : [1, 1]));
        await using (var tx = await connection.BeginTransactionAsync())
        {
            await using var transactional = await borrow(tx);
            Require(BatchPlan.Create(Entry(30)).Execute(transactional, new(TimeoutSeconds: 7)).RecordsAffected == 1);
            if (mysql)
            {
                // Pinned Dapper.AOT's native array route leaves DbBatch.Transaction unset.
                var original = DapperAotExtensions.Command(connection, tx, insert.Sql, CommandType.Text, 7,
                    session.Services.Commands);
                BoundArguments Arguments(long n) => new(insert.Id, insert.Parameters, ParameterValues.Empty.With(value, n));
                try
                {
                    original.Execute(new[] { Arguments(31), Arguments(32) }, batchSize: -1);
                    throw new InvalidDataException("Expected the upstream transaction assignment gap.");
                }
                catch (InvalidOperationException error) when (error.Message.Contains("transaction", StringComparison.OrdinalIgnoreCase)) { }
            }
            await tx.RollbackAsync();
        }
        try
        {
            await BatchPlan.Create(Entry(40), Entry(10)).ExecuteAsync(session, new(TransactionMode: BatchTransactionMode.Atomic));
            throw new InvalidDataException("Duplicate insert succeeded.");
        }
        catch (DbException e)
        {
            Require(e.Data["KordaBatchFailure"] is BatchFailureContext { DispatchStarted: true, Outcome: BatchOutcome.RolledBack });
        }
        if (profile.Family == DatabaseFamily.PostgreSql)
        {
            try
            {
                BatchPlan.Create(Entry(50), Entry(10)).Execute(session);
                throw new InvalidDataException("Duplicate insert succeeded without a caller transaction.");
            }
            catch (DbException) { }
        }
        if (!sqlite)
        {
            string wait = mysql ? "select sleep(10)" : "select pg_sleep(10)";
            var slow = SqlTemplates.DeclareMutation(wait, profile, []).Bind(ParameterValues.Empty).AsCommand();
            using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
            try
            {
                await BatchPlan.Create(slow).ExecuteAsync(session, cancellationToken: stop.Token);
                throw new InvalidDataException("The provider failed to cancel the executing batch.");
            }
            catch (OperationCanceledException e) when (stop.IsCancellationRequested)
            {
                Require(e.Data["KordaBatchFailure"] is BatchFailureContext { DispatchStarted: true, Outcome: BatchOutcome.Unknown });
            }
        }
        setup.CommandText = "select n from batch_probe order by n";
        using var rows = setup.ExecuteReader();
        Require(rows.Read() && rows.GetInt64(0) == 10 && rows.Read() && rows.GetInt64(0) == 20 && !rows.Read());
    }

    private static async Task MixedMutations(OrmSession session, DbConnection connection)
    {
        await using var inspect = connection.CreateCommand();
        inspect.CommandText = "create temporary table mixed_entries(amount bigint not null)";
        await inspect.ExecuteNonQueryAsync();
        var table = Table.Define(new(["mixed_entries"]));
        var column = table.Column("amount", SqlTypes.Int64);
        var parameter = Sql.Param("amount", SqlTypes.Int64);
        var mutation = Sql.InsertInto(table, column).Values(Sql.Value(parameter));
        var template = SqlRenderer.Render(mutation, session.Profile);
        var insert = template.Bind(ParameterValues.Empty.With(parameter, 11L)).AsCommand();
        bool positional = session.Profile.Placeholders == PlaceholderStyle.Numbered;
        string name = template.Parameters.Single().Name;
        string marker = positional ? "$1" : "@" + name;
        var arguments = positional ? RawParameters.Empty.WithPosition(1, SqlTypes.Int64, 7L)
            : RawParameters.Empty.With(name, SqlTypes.Int64, 7L);
        var update = session.Command($"update mixed_entries set amount = amount + {marker} + {marker}", arguments);
        var result = await BatchPlan.Create(insert, update).ExecuteAsync(session);
        Require(result.RecordsAffected == 2 && result.Commands.Length == 2);
        inspect.CommandText = "select amount from mixed_entries";
        Require(Convert.ToInt64(await inspect.ExecuteScalarAsync()) == 25 && connection.State == ConnectionState.Open);
    }

    private static void Require(bool value, [CallerArgumentExpression(nameof(value))] string? message = null)
    {
        if (!value) throw new InvalidDataException(message);
    }
}
