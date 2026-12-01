using Korda.Orm.Generation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Select(path => MetadataReference.CreateFromFile(path)).ToList();
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
    nullableContextOptions: NullableContextOptions.Enable);
void AddReference(string name, string text, string? alias = null)
{
    var compilation = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(text)], references, options);
    using var buffer = new MemoryStream();
    var emitted = compilation.Emit(buffer);
    if (!emitted.Success) throw new Exception(string.Join(Environment.NewLine, emitted.Diagnostics));
    var properties = alias is null ? MetadataReferenceProperties.Assembly : MetadataReferenceProperties.Assembly.WithAliases(["global", alias]);
    references.Add(MetadataReference.CreateFromImage(buffer.ToArray(), properties));
}
AddReference("Korda.Orm.Contracts", """
    namespace Korda.Orm;
    public sealed class BoundCommand<TRow> { }
    public sealed class Query<TRow> { }
    public sealed class ReturningMutation<TResult> { }
    public readonly record struct SqlTupleId(uint Block, ushort Offset);
    public readonly record struct SqlInet;
    public readonly record struct JsonText;
    public readonly record struct JsonbText;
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
AddReference("Korda.Orm.AdvancedTypes", "namespace Korda.Orm; public readonly record struct SqlRange<T>;");
var names = new[] { "QueryRow", "BoundRow", "ReturningRow", "GridRow", "RawOne", "RawTwo", "RawThree", "BatchRow", "Compiled" };
string records = string.Join("\n", names.Concat(["Manual", "Unused"]).Select(n => $"public sealed record {n}(int Id);"));
const string usages = """
    namespace Foreign { public sealed record SqlRange<T>(int Id); public sealed record JsonText(int Id); }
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
            _ = grid.Read<System.DayOfWeek>();
            _ = grid.Read<System.DayOfWeek?>();
            _ = grid.Read<sbyte?>();
            _ = grid.Read<byte>();
            _ = grid.Read<ushort?>();
            _ = grid.Read<uint>();
            _ = grid.Read<System.Numerics.BigInteger?>();
            _ = grid.Read<System.Net.IPNetwork>();
            _ = grid.Read<Korda.Orm.SqlInet?>();
            _ = grid.Read<Korda.Orm.JsonText>();
            _ = grid.Read<Korda.Orm.JsonText?>();
            _ = grid.Read<Korda.Orm.JsonbText>();
            _ = grid.Read<Korda.Orm.JsonbText?>();
            _ = grid.Read<Foreign.JsonText>();
            _ = grid.Read<Korda.Orm.SqlRange<int>>();
            _ = grid.Read<Korda.Orm.SqlRange<long>?>();
            _ = grid.Read<System.Collections.Immutable.ImmutableDictionary<string,string?>>();
            _ = grid.Read<Foreign.SqlRange<int>>();
            _ = grid.Read<Korda.Orm.SqlTupleId?>();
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
if (rowFiles.Count != names.Length + 2 || !names.Concat(["Foreign.SqlRange<int>", "Foreign.JsonText"]).All(name =>
    rowFiles.Count(f => f.SourceText.ToString().Contains("CompiledRow(typeof(global::" + name + ")", StringComparison.Ordinal)) == 1))
    throw new Exception("Resolved terminals did not generate exactly their default-map result types.");
var updated = target.AddSyntaxTrees(CSharpSyntaxTree.ParseText("internal class UnrelatedEdit { }"));
driver = driver.RunGenerators(updated);
var second = driver.GetRunResult().Results.Single();
var changes = second.TrackedSteps["KordaRowOutput"].SelectMany(s => s.Outputs).Select(item => item.Reason);
if (changes.Any(r => r is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)))
    throw new Exception("An unrelated syntax edit invalidated row outputs.");
var editedTree = CSharpSyntaxTree.ParseText(tree.ToString().Replace("record QueryRow(int Id)", "record QueryRow(long Id)"));
var edited = updated.ReplaceSyntaxTree(tree, editedTree);
driver = driver.RunGenerators(edited);
var third = driver.GetRunResult().Results.Single();
var old = run.GeneratedSources.ToDictionary(f => f.HintName, f => f.SourceText.ToString());
var changed = third.GeneratedSources.Where(f => old[f.HintName] != f.SourceText.ToString()).ToArray();
if (changed.Length != 1 || !changed[0].SourceText.ToString().Contains("CompiledRow(typeof(global::QueryRow)", StringComparison.Ordinal) ||
    third.TrackedSteps["KordaRowOutput"].SelectMany(s => s.Outputs).Count(x => x.Reason == IncrementalStepRunReason.Modified) != 1)
    throw new Exception("One row edit must affect only that row's source and descriptor.");
string reversed = string.Join("\n", records.Split('\n').Reverse());
var reordered = target.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText("using Korda.Orm.Execution;\n" + reversed + "\n" + usages));
var replay = driver.RunGenerators(reordered).GetRunResult().Results.Single();
if (replay.GeneratedSources.Length != old.Count || replay.GeneratedSources.Any(f => old[f.HintName] != f.SourceText.ToString()))
    throw new Exception("Reordering equivalent source declarations changed generated bytes.");
Console.WriteLine("Resolved terminal demands and incremental cache passed.");

AddReference("FirstLibrary", "namespace Duplicates; public sealed record Same(long Id);", "FirstLibrary");
AddReference("SecondLibrary", "namespace Duplicates; public sealed record Same(long Id);");
var aliased = CSharpSyntaxTree.ParseText("""
    extern alias FirstLibrary;
    using Korda.Orm.Execution;
    static class Consumer
    {
        static object Read(Korda.Orm.Query<FirstLibrary::Duplicates.Same> query, OrmSession session) => query.First(session);
    }
    """);
var ambiguous = CSharpCompilation.Create("AmbiguousConsumer", [aliased], references, options);
if (ambiguous.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
    throw new Exception(string.Join(Environment.NewLine, ambiguous.GetDiagnostics()));
var result = driver.RunGenerators(ambiguous).GetRunResult().Results.Single();
if (result.Diagnostics is not [{ Id: "ORMGEN001" }] || result.GeneratedSources.Any(f => f.HintName.StartsWith("Row_", StringComparison.Ordinal)))
    throw new Exception("Two external types with the same C# name need an ambiguity diagnostic before emission.");
