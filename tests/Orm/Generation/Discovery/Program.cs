using Korda.Orm.Generation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Select(path => MetadataReference.CreateFromFile(path)).ToList();
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
    nullableContextOptions: NullableContextOptions.Enable);
void AddReference(string name, string text)
{
    var compilation = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(text)], references, options);
    using var buffer = new MemoryStream();
    var emitted = compilation.Emit(buffer);
    if (!emitted.Success) throw new Exception(string.Join(Environment.NewLine, emitted.Diagnostics));
    references.Add(MetadataReference.CreateFromImage(buffer.ToArray()));
}
AddReference("Korda.Orm.Contracts", """
    namespace Korda.Orm;
    public sealed class BoundCommand<TRow> { }
    public sealed class Query<TRow> { }
    public sealed class ReturningMutation<TResult> { }
    """);
AddReference("Korda.Orm.Execution", """
    using Korda.Orm;
    namespace Korda.Orm.Execution;
    public sealed class CompiledMapping<T> { }
    public sealed class OrmSession { }
    public static class RawExecutionExtensions
    {
        public static (T,U) QueryMultiple<T,U>(this OrmSession session, string sql) => default;
        public static (T,U,V) QueryMultipleAsync<T,U,V>(this OrmSession session, string sql) => default;
    }
    public static class QueryExecutionExtensions
    {
        public static T First<T>(this Query<T> query, OrmSession session) => default!;
        public static T First<T>(this BoundCommand<T> query, OrmSession session) => default!;
        public static T First<T>(this ReturningMutation<T> query, OrmSession session) => default!;
        public static T First<T>(this BoundCommand<T> query, OrmSession session, CompiledMapping<T> explicitMapping) => default!;
        public static T Lookalike<T>(this Query<T> query, OrmSession session) => default!;
    }
    public static class ExecutionCommandExtensions
    {
        public static object AsCommand<T>(this BoundCommand<T> command, object? options = null,
            CompiledMapping<T>? mapping = null) => command;
    }
    public sealed class CompiledQuery<TArgs,TResult>
    {
        public TResult First(OrmSession session, in TArgs args) => default!;
    }
    public sealed class ResultReader { public T Read<T>() => default!; }
    """);
var names = new[] { "QueryRow", "BoundRow", "ReturningRow", "GridRow", "RawOne", "RawTwo", "RawThree", "BatchRow", "Compiled" };
string records = string.Join("\n", names.Concat(["Manual", "Unused"]).Select(n => $"public sealed record {n}(int Id);"));
const string usages = """
    public static class Calls
    {
        static void Use(Korda.Orm.Execution.OrmSession session, Korda.Orm.Execution.ResultReader grid,
            Korda.Orm.BoundCommand<BoundRow> bound, Korda.Orm.Query<QueryRow> query,
            Korda.Orm.ReturningMutation<ReturningRow> returning, Korda.Orm.BoundCommand<Manual> manual,
            Korda.Orm.Execution.CompiledMapping<Manual> mapping, Korda.Orm.Query<Unused> unrelated,
            Korda.Orm.BoundCommand<BatchRow> batch, Korda.Orm.Execution.CompiledQuery<int,Compiled> compiled)
        {
            _ = query.First(session);
            _ = bound.First(session);
            _ = returning.First(session);
            _ = grid.Read<GridRow>();
            _ = session.QueryMultiple<RawOne,RawTwo>("fixture");
            _ = session.QueryMultipleAsync<RawOne,RawTwo,RawThree>("fixture");
            _ = manual.First(session, mapping);
            _ = manual.AsCommand(mapping: mapping);
            _ = unrelated.Lookalike(session);
            _ = batch.AsCommand();
            _ = compiled.First(session, 0);
        }
    }
    """;
var tree = CSharpSyntaxTree.ParseText("using Korda.Orm.Execution;\n" + records + "\n" + usages);
var target = CSharpCompilation.Create("Consumer", [tree], references, options);
if (target.GetDiagnostics().Any(x => x.Severity == DiagnosticSeverity.Error))
    throw new Exception(string.Join(Environment.NewLine, target.GetDiagnostics()));
GeneratorDriver driver = CSharpGeneratorDriver.Create([new RowGenerator().AsSourceGenerator()],
    driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
driver = driver.RunGenerators(target);
var run = driver.GetRunResult().Results.Single();
if (run.Diagnostics.Any()) throw new Exception(string.Join(Environment.NewLine, run.Diagnostics));
var rowFiles = run.GeneratedSources.Where(f => f.HintName.StartsWith("Row_", StringComparison.Ordinal)).ToList();
if (rowFiles.Count != names.Length || !names.All(name =>
    rowFiles.Count(f => f.SourceText.ToString().Contains("CompiledRow(typeof(global::" + name + ")", StringComparison.Ordinal)) == 1))
    throw new Exception("Resolved terminals did not generate exactly their default-map result types.");
var updated = target.AddSyntaxTrees(CSharpSyntaxTree.ParseText("internal class UnrelatedEdit { }"));
driver = driver.RunGenerators(updated);
var second = driver.GetRunResult().Results.Single();
var changes = second.TrackedSteps["KordaRowOutput"].SelectMany(s => s.Outputs).Select(item => item.Reason);
if (changes.Any(r => r is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)))
    throw new Exception("An unrelated syntax edit invalidated row outputs.");
Console.WriteLine("Resolved terminal demands and incremental cache passed.");
