using Korda.Orm.Generation.Analysis;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var snapshot = SchemaSnapshotCodec.Read(File.ReadAllBytes(args[0])).Snapshot!;
var references = File.ReadAllLines(Path.Combine(args[2], "references.txt"))
    .Select(path => MetadataReference.CreateFromFile(path));
var trees = File.ReadAllLines(Path.Combine(args[2], "compile.txt")).Select(path =>
    CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path));
var compilation = CSharpCompilation.Create(args[1], trees, references,
    new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
var declarations = SchemaSourceEmitter.GenerateDeclarations(snapshot);
var bound = SchemaMappingContextBuilder.Bind(snapshot, declarations, compilation, Location.None, default);
if (bound.Error is not null) throw new Exception(bound.Error.ToString());
var output = SchemaSourceEmitter.Generate(snapshot, bound.Context!);
foreach (var source in output)
{
    var generated = Directory.GetFiles(args[2], source.HintName, SearchOption.AllDirectories).Single();
    if (source.Text != File.ReadAllText(generated))
        throw new Exception("Physical and incremental source differ for " + source.HintName);
}
Console.WriteLine("Target-bound physical and analyzer sources match.");
