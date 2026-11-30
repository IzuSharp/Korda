using Korda.Orm;
using Korda.Orm.Execution;

internal static class ProcedureResults
{
    internal static async Task Check(OrmSession session)
    {
        var name = "korda_raw_outputs_" + Guid.NewGuid().ToString("N");
        await session.ExecuteAsync($"CREATE PROCEDURE {name}(INOUT amount bigint, OUT doubled bigint) LANGUAGE sql AS 'SELECT amount + 1, (amount + 1) * 2'");
        try
        {
            ExecutionCommand Call(OutputValue<long> amount, OutputValue<long> doubled) => session.Procedure(name,
                RawParameters.Empty.WithInputOutput("amount", SqlTypes.Int64, 20L, amount)
                    .WithOutput("doubled", SqlTypes.Int64, doubled));

            var abandonedAmount = new OutputValue<long>();
            var abandonedDouble = new OutputValue<long>();
            await using (var abandoned = await Call(abandonedAmount, abandonedDouble).QueryMultipleAsync(session)) { }
            if (abandonedAmount.IsAvailable || abandonedDouble.IsAvailable)
                throw new InvalidDataException("Abandoning the PostgreSQL CALL published its outputs.");

            var amount = new OutputValue<long>();
            var doubled = new OutputValue<long>();
            await using var grid = await Call(amount, doubled).QueryMultipleAsync(session);
            var returned = await grid.ReadSingleAsync<DynamicRecord>();
            if (!returned.Shape.Columns.Select(column => column.Alias).SequenceEqual(["amount", "doubled"]) ||
                returned.Cells[0] is not DynamicCell<long?> { Value: 21 } ||
                returned.Cells[1] is not DynamicCell<long?> { Value: 42 } || amount.IsAvailable || doubled.IsAvailable)
                throw new InvalidDataException("The PostgreSQL CALL row and pending Raw outputs disagreed.");
            await grid.CompleteAsync();
            if (amount.Value != 21 || doubled.Value != 42)
                throw new InvalidDataException("Completing the PostgreSQL CALL lost a Raw output.");
        }
        finally
        {
            await session.ExecuteAsync($"DROP PROCEDURE {name}");
        }
    }
}
