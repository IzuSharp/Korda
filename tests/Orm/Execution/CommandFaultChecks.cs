using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private sealed class FaultConnection() : SqliteConnection("Data Source=:memory:")
    {
        internal int Disposals;
        internal int Creations;
        internal Exception? DisposeFailure;
        internal Action? Disposing;
        internal int LastTimeout;
        internal int? NonQueryResult;

        protected override DbCommand CreateDbCommand()
        {
            Creations++;
            return new FaultCommand(this);
        }

        private sealed class FaultCommand(FaultConnection owner) : SqliteCommand("", owner)
        {
            public override int ExecuteNonQuery() => owner.NonQueryResult ?? base.ExecuteNonQuery();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    owner.LastTimeout = CommandTimeout;
                    owner.Disposals++;
                    owner.Disposing?.Invoke();
                }
                base.Dispose(disposing);
                if (disposing && owner.DisposeFailure is { } failure) throw failure;
            }
        }
    }

    private sealed class OutputArguments(OutputValue<long> slot, ImmutableArray<IOutputSlot> slots, Action? onStage = null)
        : ExecutionArguments<BoundArguments>(new(new("output-fixture"), [], ParameterValues.Empty))
    {
        public override ImmutableArray<IOutputSlot> OutputSlots => slots;
        public override void Preflight(ProviderServices services, CommandType commandType) { }
        protected override Dapper.CommandFactory<BoundArguments> Factory(ProviderServices services) => services.Commands;
        public override void Bind(in ParameterTarget target, ProviderServices services) { }
        public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending)
        {
            pending.Stage(slot, 37L);
            onStage?.Invoke();
        }
    }

    private sealed class ObservedFactory : Dapper.CommandFactory<int>
    {
        internal int Affected;
        public override bool RequirePostProcess => true;
        public override void PostProcess(in Dapper.UnifiedCommand command, int args, int rowCount)
            => Affected = rowCount;
    }

    private sealed class ImmutableFailure : Exception
    {
        public override System.Collections.IDictionary Data => throw new NotSupportedException("Read-only failure metadata.");
    }

    private sealed class FailingCompiledFactory(ProviderServices services, Exception failure) : CompiledArgumentFactory<Args>(services)
    {
        public override void Validate(in Args args) { }
        protected override void Add(in ParameterTarget target, in Args args) => throw failure;
    }

    private sealed class UnprotectedFactory(Exception failure) : Dapper.CommandFactory<int>
    {
        internal DbCommand? Incomplete;
        public override void AddParameters(in Dapper.UnifiedCommand command, int args)
        {
            Incomplete = command.Command;
            throw failure;
        }
    }

    private sealed class ThrowingEncoder(Exception failure) : ParameterEncoder
    {
        public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
            => throw failure;
        public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type, ParameterDirection direction,
            T input, ParameterOccurrence occurrence) => throw failure;
    }

    private static async Task CommandFaultsAsync(TestServices services)
    {
        using var connection = new FaultConnection();
        var session = OrmSession.Borrow(connection, services.Profile, services);
        var slot = Sql.Param("required", SqlTypes.Int64);
        var where = new ParameterOccurrence(slot.Id, -1, 0, "p0", slot.Type.Descriptor);
        var binding = SqlTemplates.DeclareMutation("select @p0", services.Profile, [where]);
        Code("KORM-BIND-001", () => binding.Bind(ParameterValues.Empty));
        var wrongType = SqlTemplates.DeclareMutation("select @p0", services.Profile, [where with { Type = SqlTypes.Int32.Descriptor }]);
        Code("KORM-BIND-002", () => wrongType.Bind(ParameterValues.Empty.With(slot, 1L)));
        var list = Sql.ListParam("empty", SqlTypes.Int64);
        Code("KORM-BIND-003", () => SqlTemplates.DeclareMutation("select 1", services.Profile, [], [new(list.Id, list.ElementType.Descriptor, 0)])
            .Bind(ParameterValues.Empty.WithList(list, [1L])));
        Code("KORM-BIND-004", () => ParameterValues.Empty.With(Sql.Param("required_text", SqlTypes.Text), null!));
        services.RequiredInputs = new ProviderCodecCatalogBuilder().Build();
        var missingCodec = binding.Bind(ParameterValues.Empty.With(slot, 1L));
        Code("KORM-BIND-005", () => missingCodec.Execute(session));
        services.RequiredInputs = null;
        Require(connection.Creations == 0, "A failed pure binding or codec validation created a driver command.");

        var command = SqlTemplates.DeclareMutation("create table fixture(x integer)", services.Profile, []);
        Require(connection.State == ConnectionState.Closed, "Borrow opened a closed connection.");
        await command.Bind(ParameterValues.Empty).ExecuteAsync(session);
        Require(connection.State == ConnectionState.Closed && connection.Disposals == 1 && connection.LastTimeout == 30,
            "The original runtime did not close the connection it opened and dispose its command.");
        connection.Open();
        var insert = SqlTemplates.DeclareMutation("create table fixture(x integer)", services.Profile, []);
        foreach (int timeout in new[] { 0, 7 })
        {
            var entry = insert.Bind(ParameterValues.Empty).AsCommand(new(timeout));
            using var cleanup = connection.CreateCommand();
            cleanup.CommandText = "drop table if exists fixture";
            cleanup.ExecuteNonQuery();
            _ = entry.Execute(session);
            Require(connection.LastTimeout == timeout, "An explicit command timeout was lost.");
        }

        connection.NonQueryResult = -1;
        var ddl = Sql.CreateTable("sentinel_probe").Column("id", SqlTypes.Int64).ToCommand();
        Require(ddl.Execute(session) == -1, "A negative DDL sentinel was normalized.");
        connection.NonQueryResult = null;
        var observed = new ObservedFactory();
        var checkedCommand = Dapper.DapperAotExtensions.Command(connection, "insert into fixture values(4), (5)",
            CommandType.Text, -1, DeclaredNonQueryFactory<int>.For(observed, true));
        Require(checkedCommand.Execute(0) == 2 && observed.Affected == 2, "The checked command dropped provider post-processing.");

        var op = new InvalidDataException("binding failed");
        var cleanupFault = new ApplicationException("dispose failed");
        var input = Sql.Param("v", SqlTypes.Int64);
        var args = new BoundArguments(new("fault-test"), [new(input.Id, -1, 0, "v", SqlTypes.Int64.Descriptor)],
            ParameterValues.Empty.With(input, 1L));
        var control = new UnprotectedFactory(op);
        int initialDisposals = connection.Disposals;
        try { control.GetCommand(connection, "select 1", CommandType.Text, 0); throw new InvalidDataException("Expected binding failure."); }
        catch (InvalidDataException failure) when (ReferenceEquals(failure, op)) { }
        Require(connection.Disposals == initialDisposals && control.Incomplete is not null,
            "The upstream handoff gap changed; reevaluate the ownership guard.");
        control.Incomplete!.Dispose();
        var factory = new LayoutCommandFactory(new ThrowingEncoder(op), services);
        connection.DisposeFailure = cleanupFault;
        int disposals = connection.Disposals;
        try { factory.GetCommand(connection, "select @v", CommandType.Text, args); throw new InvalidDataException("Expected bind failure."); }
        catch (InvalidDataException failure) when (ReferenceEquals(failure, op))
        {
            Require(ReferenceEquals(failure.Data["KordaCleanupException"], cleanupFault), "Cleanup replaced the first failure.");
        }
        Require(connection.Disposals == disposals + 1, "The incomplete command leaked or disposed twice.");
        var immutable = new ImmutableFailure();
        var compiled = new FailingCompiledFactory(services, immutable);
        disposals = connection.Disposals;
        try { compiled.GetCommand(connection, "select 1", CommandType.Text, default); throw new InvalidDataException("Expected compiled factory fault."); }
        catch (ImmutableFailure error) when (ReferenceEquals(error, immutable)) { }
        Require(connection.Disposals == disposals + 1, "The failing compiled factory did not dispose its command once.");
        connection.DisposeFailure = null;

        ExecutionCommand Entry(OutputValue<long> slot, params IOutputSlot[] slots)
            => new("insert into fixture values(1)", services.Profile, CommandType.Text, new(),
                new OutputArguments(slot, [.. slots]), ExecutionResultContract.UnknownRaw);
        var output = new OutputValue<long>();
        Code("KORM-EXEC-OUTPUT", () => _ = output.Value);
        int before = connection.Creations;
        var procedure = new ExecutionCommand("unsupported_procedure", services.Profile, CommandType.StoredProcedure,
            new(), new OutputArguments(output, []), ExecutionResultContract.UnknownRaw);
        Code("KORM-EXEC-001", () => procedure.Execute(session));
        Require(connection.Creations == before && procedure.TryClaim(), "An unsupported procedure created or consumed a command.");
        var duplicate = Entry(output, output, output);
        Code("KORM-EXEC-OUTPUT", () => duplicate.Execute(session));
        Require(connection.Creations == before, "A duplicate output dispatched SQL.");
        connection.Disposing = () => Require(!output.IsAvailable, "Output was published before command disposal.");
        Require(await Entry(output, output).ExecuteAsync(session) == 1 && output.TryGetValue(out var result) && result == 37,
            "Output staging did not publish the typed result after cleanup.");
        connection.Disposing = null;

        var raced = new OutputValue<long>();
        using var staged = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var competitor = new FaultConnection();
        await using var otherSession = OrmSession.Borrow(competitor, services.Profile, services);
        var owner = new ExecutionCommand("insert into fixture values(2)", services.Profile, CommandType.Text, new(),
            new OutputArguments(raced, [raced], () => { staged.Set(); release.Wait(TimeSpan.FromSeconds(10)); }),
            ExecutionResultContract.UnknownRaw);
        var ownerTask = Task.Run(() => owner.Execute(session));
        try
        {
            Require(staged.Wait(TimeSpan.FromSeconds(10)), "The output owner failed before staging.");
            Require(!raced.IsAvailable, "The staged output was visible during execution.");
            Code("KORM-EXEC-OUTPUT", () => Entry(raced, raced).Execute(otherSession));
            Require(competitor.Creations == 0, "A losing output claim dispatched SQL on the competing session.");
        }
        finally { release.Set(); }
        Require(await ownerTask == 1 && raced.Value == 37L, "A losing claim invalidated the successful owner's result.");

        var failed = new OutputValue<long>();
        connection.DisposeFailure = cleanupFault;
        try { Entry(failed, failed).Execute(session); throw new InvalidDataException("Expected disposal failure."); }
        catch (ApplicationException ex) when (ReferenceEquals(ex, cleanupFault)) { }
        connection.DisposeFailure = null;
        Require(!failed.TryGetValue(out _) && !((IOutputSlot)failed).TryClaim(), "Failed cleanup left its output usable.");
        var prefix = new OutputValue<long>();
        var suffix = new OutputValue<long>();
        Code("KORM-EXEC-OUTPUT", () => Entry(prefix, prefix, output, suffix).Execute(session));
        Require(!((IOutputSlot)prefix).TryClaim() && output.Value == 37 && ((IOutputSlot)suffix).TryClaim(),
            "A failed multi-slot claim affected a competing owner or its unclaimed suffix.");
        await session.DisposeAsync();
        Require(connection.State == ConnectionState.Open, "Disposing a borrowed session closed its connection.");
        await OrmSession.Own(connection, services.Profile, services).DisposeAsync();
        Require(connection.State == ConnectionState.Closed, "Disposing an owned session kept its connection open.");
    }
}
