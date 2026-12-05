using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using Dapper;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

// Exercise the ExecutionCommand seam with real driver-owned parameters independently of Raw's capture API.
internal static class ProcedureOutputCases
{
    internal static async Task Run(OrmSession session, DbConnection connection)
    {
        var name = "grid_outputs_" + Guid.NewGuid().ToString("N");
        await using var ddl = connection.CreateCommand();
        ddl.CommandText = session.Profile.Family == DatabaseFamily.PostgreSql
            ? $"create procedure {name}(inout amount bigint, out doubled bigint) language sql as 'select amount + 1, (amount + 1) * 2'"
            : $"create procedure {name}(inout amount bigint, out doubled bigint) begin select amount as observed; set amount = amount + 1; set doubled = 2 * amount; end";
        await ddl.ExecuteNonQueryAsync();
        try
        {
            ExecutionCommand Entry(Outputs outputs) => new(name, session.Profile, CommandType.StoredProcedure, new(),
                new Arguments(outputs), ExecutionResultContract.UnknownRaw);
            var early = new Outputs();
            await using (var grid = await Entry(early).QueryMultipleAsync(session))
            {
                await grid.DisposeAsync();
                if (grid.IsCompleted || early.Amount.IsAvailable || early.Doubled.IsAvailable)
                    throw new InvalidDataException("Early disposal published procedure outputs.");
            }
            var missing = new Outputs();
            try
            {
                await Entry(missing).QueryMultipleAsync<DynamicRecord, long, long>(session);
                throw new InvalidDataException("The procedure unexpectedly supplied three results.");
            }
            catch (InvalidOperationException error) when (Equals(error.Data["KordaCode"], "KORM-GRID-MISSING"))
            {
                if (missing.Amount.IsAvailable || missing.Doubled.IsAvailable)
                    throw new InvalidDataException("The incomplete tuple published procedure outputs.");
            }
            var completed = new Outputs();
            await using (var grid = await Entry(completed).QueryMultipleAsync(session))
            {
                await grid.SkipAsync();
                if (completed.Amount.IsAvailable || completed.Doubled.IsAvailable)
                    throw new InvalidDataException("Exhaustion published procedure outputs before Complete.");
                await grid.CompleteAsync();
            }
            if (completed.Amount.Value != 21 || completed.Doubled.Value != 42)
                throw new InvalidDataException("The stored procedure's output values were lost.");
        }
        finally
        {
            ddl.CommandText = $"drop procedure {name}";
            await ddl.ExecuteNonQueryAsync();
        }
    }

    private sealed class Outputs
    {
        internal OutputValue<long> Amount { get; } = new();
        internal OutputValue<long> Doubled { get; } = new();
    }

    private sealed class Arguments(Outputs outputs) : ExecutionArguments<Outputs>(outputs)
    {
        public override ImmutableArray<IOutputSlot> OutputSlots => [Values.Amount, Values.Doubled];

        public override void Preflight(ProviderServices services, CommandType commandType)
        {
            if (commandType != CommandType.StoredProcedure) throw new ArgumentException(nameof(commandType));
            services.ValidateOutput(SqlTypes.Int64, ParameterDirection.InputOutput);
            services.ValidateOutput(SqlTypes.Int64, ParameterDirection.Output);
        }

        public override void Bind(in ParameterTarget target, ProviderServices services) => Add(target, services);

        internal static void Add(in ParameterTarget target, ProviderServices services)
        {
            var type = SqlTypes.Int64;
            target.Parameters.Add(services.Parameters.CreateOutput(target, type, ParameterDirection.InputOutput,
                20L, new(new(1), -1, 0, "amount", type.Descriptor)));
            target.Parameters.Add(services.Parameters.CreateOutput(target, type, ParameterDirection.Output,
                default, new(new(2), -1, 1, "doubled", type.Descriptor)));
        }

        public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending)
        {
            pending.Stage(Values.Amount, services.ReadOutput(target.Parameters[0], SqlTypes.Int64));
            pending.Stage(Values.Doubled, services.ReadOutput(target.Parameters[1], SqlTypes.Int64));
        }

        protected override CommandFactory<Outputs> Factory(ProviderServices services) => new ProcedureFactory(services);
    }

    private sealed class ProcedureFactory(ProviderServices services) : CommandFactory<Outputs>
    {
        public override DbCommand GetCommand(DbConnection connection, string sql, CommandType commandType, Outputs args)
        {
            var command = connection.CreateCommand();
            try
            {
                command.CommandType = commandType;
                command.CommandText = sql;
                Arguments.Add(ParameterTarget.For(command), services);
                return command;
            }
            catch { command.Dispose(); throw; }
        }
    }
}
