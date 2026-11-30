using System.Data.Common;
using System.Runtime.CompilerServices;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

/// <summary>Runs the same transaction and parameter-isolation observations against one selected Korda driver.</summary>
public static class ProviderCases
{
    public static async Task Run(OrmSession session, DbConnection connection, Func<DbTransaction, Task<OrmSession>> borrow)
    {
        Require(!RuntimeFeature.IsDynamicCodeSupported);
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
        setup.CommandText = "select n from batch_probe order by n";
        using var rows = setup.ExecuteReader();
        Require(rows.Read() && rows.GetInt64(0) == 10 && rows.Read() && rows.GetInt64(0) == 20 && !rows.Read());
    }

    private static void Require(bool value, [CallerArgumentExpression(nameof(value))] string? message = null)
    {
        if (!value) throw new InvalidDataException(message);
    }
}
