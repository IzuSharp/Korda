using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private sealed record Example(long Value);
    private sealed class ExampleMapping() : CompiledMapping<Example>([new(0, "Value", typeof(long), false)])
    {
        public override RowFactory<Example> Bind(ResultShape shape, ProviderServices services) => throw new NotSupportedException();
        public override RowFactory<Example> BindRaw(ProviderServices services) => throw new NotSupportedException();
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    private static void Code(string expected, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == expected) { return; }
        catch (Exception error) when (Equals(error.Data["KordaCode"], expected)) { return; }
        throw new InvalidDataException($"Expected {expected}.");
    }

    private static void Argument(string code, string parameter, Action action)
    {
        try { action(); }
        catch (ArgumentNullException error) when (error.ParamName == parameter && Equals(error.Data["KordaCode"], code)) { return; }
        throw new InvalidDataException($"Expected {code} for null '{parameter}'.");
    }

    private static void DdlCaptureChecks()
    {
        var name = Sql.Name("scope");
        long Observe() => Sql.NamedTable(name).Id.Value;
        long before = Observe(), inside = 0;
        var capture = new CompiledDdlCapture(1, () =>
        {
            inside = Observe();
            return Sql.DropSchema(name).ToCommand();
        });
        Require(Observe() == before + 2, "A DDL argument did not reserve its identity at source evaluation.");
        int success = 0;
        Parallel.For(0, 4, _ =>
        {
            try { capture.Replay(); Interlocked.Increment(ref success); }
            catch (InvalidOperationException e) when (e.Message.Contains("only once", StringComparison.Ordinal)) { }
        });
        Require(success == 1 && inside == before + 1 && Observe() == before + 3, "Concurrent DDL replay duplicated an identity.");
        var overdraw = new CompiledDdlCapture(0, () => Sql.DropTable(name).ToCommand());
        try { overdraw.Replay(); throw new InvalidDataException("Out-of-range DDL replay obtained a fresh identity."); }
        catch (InvalidOperationException e) when (e.Message.Contains("exceeded", StringComparison.Ordinal)) { }
        var incomplete = new CompiledDdlCapture(1, () => Sql.DropSchema(name).ToCommand());
        try { incomplete.Replay(); throw new InvalidDataException("Under-consumed DDL replay succeeded."); }
        catch (InvalidOperationException e) when (e.Message.Contains("did not use", StringComparison.Ordinal)) { }
        Require(Observe() == before + 5, "A failed DDL replay leaked its allocation scope.");
        var declaration = Table.Define(name);
        var retained = new CompiledDdlCapture(1);
        var reconstructed = retained.Replay(declaration, static table => Sql.DropTable(table).ToCommand());
        Require(reconstructed is not null, "A typed DDL replay lost its retained table.");
        try { retained.Replay(declaration, static table => Sql.DropTable(table).ToCommand()); throw new InvalidDataException("Repeated typed replay succeeded."); }
        catch (InvalidOperationException error) when (error.Message.Contains("only once", StringComparison.Ordinal)) { }
    }

    private static void Main(string[] args)
    {
        if (args[0] == "native")
            Require(!RuntimeFeature.IsDynamicCodeSupported, "Execution consumer must be native.");
        VerifyAssemblyInputs(args[1]);
        CatalogChecks();
        DdlCaptureChecks();
        var mapping = new ExampleMapping();
        Code("KORM-MAP-001", () => Mapping<Example>.Get());
        Parallel.For(0, 32, _ => Mapping<Example>.RegisterGenerated(mapping, new string('a', 64)));
        Require(ReferenceEquals(mapping, Mapping<Example>.Get()), "Registration changed.");
        Code("KORM-MAP-001", () => Mapping<Example>.RegisterGenerated(mapping, new string('b', 64)));
        Code("KORM-MAP-001", () => Mapping<Example>.Register(mapping));
        Code("KORM-EXEC-001", () => _ = new CommandOptions(-1));
        Code("KORM-EXEC-001", () => _ = default(ParameterTarget).Parameters);
        var services = new TestServices();
        Argument("KORM-EXEC-001", "connection", () => OrmSession.Borrow(null!, services.Profile, services));
        Argument("KORM-EXEC-001", "command", () => ParameterTarget.For((DbCommand)null!));
        Argument("KORM-MAP-001", "mapping", () => Mapping<Example>.Register(null!));
        Argument("KORM-MAP-002", "shape", () => Mapping<long>.Get().Bind(null!, services));
        Argument("KORM-EXEC-001", "services", () => Mapping<long>.Get().BindRaw(null!));
        BatchTargetChecks(services);
        var slot = Sql.Param("shared", SqlTypes.Int64);
        var other = Sql.Param("shared", SqlTypes.Int64);
        BoundArguments Bind(long a, long b) => new(new("fixture"),
            [new(slot.Id, -1, 0, "p0", slot.Type.Descriptor),
             new(other.Id, -1, 1, "p1", other.Type.Descriptor),
             new(slot.Id, -1, 2, "p2", slot.Type.Descriptor)],
            ParameterValues.Empty.With(slot, a).With(other, b));
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        const string sql = "select @p0 * 100 + @p1 * 10 + @p2 as Amount";
        using (var command = services.Commands.GetCommand(connection, sql, CommandType.Text, Bind(2, 7)))
        {
            Require(command.Parameters.Count == 3, "Expected three physical occurrences.");
            Require(command.Parameters.Cast<DbParameter>().Select(p => p.ParameterName).SequenceEqual(["p0", "p1", "p2"]),
                "Parameter order differs.");
            Require(command.Parameters.Cast<DbParameter>().Select(p => (long)p.Value!).SequenceEqual([2L, 7L, 2L]),
                "Repeated slot did not retain its own value.");
        }
        LifecycleAsync(connection, services).GetAwaiter().GetResult();
        CommandFaultsAsync(services).GetAwaiter().GetResult();
        var runtime = DapperAotExtensions.Command(connection, sql, CommandType.Text, -1, services.Commands);
        var shape = ResultShape.Flat([new(0, "Amount", SqlTypes.Int64.Descriptor)]);
        var scalar = Mapping<long>.Get().Bind(shape, services);
        Require(runtime.QuerySingle(Bind(2, 7), scalar) == 272L && runtime.QuerySingle(Bind(4, 1), scalar) == 414L,
            "Reused template retained invocation values.");
        var dynamicRow = runtime.QuerySingle(Bind(1, 2), Mapping<DynamicRecord>.Get().Bind(shape, services));
        Require(dynamicRow.Get("Amount", SqlTypes.Int64) == 121L, "Dynamic scalar cell did not retain its type.");
        var renamedShape = new ResultShape(shape.Columns, [shape.Members[0] with { Name = "LogicalAmount" }]);
        var renamedRow = runtime.QuerySingle(Bind(1, 2), Mapping<DynamicRecord>.Get().Bind(renamedShape, services));
        Require(renamedRow.Get("Amount", SqlTypes.Int64) == 121L && renamedRow.GetMember("LogicalAmount", SqlTypes.Int64) == 121L,
            "A checked logical result label changed its physical reader column.");
        var externalPair = RowProducer.Register();
        RowMappings<long, long>.EnsureRegistered();
        Require(ReferenceEquals(externalPair, Mapping<Row<long, long>>.Get()), "Two assemblies installed different closed Row mappings.");
        var pair = DapperAotExtensions.Command(connection, "select 23 as Value2, 19 as Value1",
            CommandType.Text, -1, services.Commands);
        var pairShape = ResultShape.Flat([new(0, "Value2", SqlTypes.Int64.Descriptor), new(1, "Value1", SqlTypes.Int64.Descriptor)]);
        var noArgs = new BoundArguments(new("no-args"), [], ParameterValues.Empty);
        var pairMapping = Mapping<Row<long, long>>.Get();
        Require(pair.QuerySingle(noArgs, pairMapping.Bind(pairShape, services)) == new Row<long, long>(19, 23),
            "Declared physical order was mistaken for constructor order.");
        Require(pair.QuerySingle(noArgs, pairMapping.BindRaw(services)) == new Row<long, long>(19, 23),
            "Raw actual reader aliases did not bind the closed row.");
        var wrong = ResultShape.Flat([new(0, "Other", SqlTypes.Int64.Descriptor)]);
        Code("KORM-MAP-002", () => runtime.QuerySingle(Bind(1, 2), Mapping<long>.Get().Bind(wrong, services)));
        Require(runtime.QuerySingle(Bind(1, 0), scalar) == 101L, "Connection could not continue after a shape error.");
    }
}
