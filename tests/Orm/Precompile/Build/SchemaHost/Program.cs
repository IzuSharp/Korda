using System.Collections.Immutable;
using System.Security.Cryptography;
using Korda.Orm.Compiler.Inputs;
using Korda.Orm.Precompile.Protocol;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var (snapshotPath, referenceInventory) = (args[0], args[1]);
byte[] bytes = File.ReadAllBytes(snapshotPath);
var snapshot = SchemaSnapshotCodec.Read(bytes).Snapshot!;
var file = new ContentFile(snapshotPath, "schema/Archive.korda-schema.json",
    Convert.ToHexStringLower(SHA256.HashData(bytes)));
var input = new SchemaInput("korda-schema-v1:" + snapshot.Generation.Namespace, SchemaSnapshotCodec.Fingerprint(snapshot),
    new AdditionalFileInput(file, ImmutableDictionary<string, string>.Empty),
    ImmutableDictionary<string, string>.Empty.Add("KordaOrmGeneration", "None"));
var references = File.ReadAllLines(referenceInventory).Select(p => MetadataReference.CreateFromFile(p));
var compilation = CSharpCompilation.Create("Model", [CSharpSyntaxTree.ParseText(
    "class Consumer { public object Archive => Example.Archive.Tables.Archive; }")],
    references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
var result = SchemaStage.Prepare(compilation, [input], default);
var errors = result.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
if (!result.Diagnostics.IsEmpty || result.Sources.IsEmpty || errors.Length != 0)
    throw new Exception(string.Join("\n", result.Diagnostics.Concat(errors)));
if (!result.Compilation.Assembly.GetAttributes().Any(a => a.AttributeClass?.Name == "CompiledSchemaAttribute"))
    throw new Exception("Physical declarations lack compiled schema metadata.");
var duplicate = SchemaStage.Prepare(compilation, [input, input], default);
if (duplicate.Diagnostics is not [{ Id: "ORMGEN009" }] || !duplicate.Sources.IsEmpty || duplicate.Compilation != compilation)
    throw new Exception("A rejected ownership conflict must not expose partial physical declarations.");
try
{
    SchemaStage.Prepare(compilation, [input with { Fingerprint = new string('0', 64) }], default);
    throw new Exception("Changed snapshot accepted.");
}
catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC018", StringComparison.Ordinal)) { }


var mapped = snapshot with { Generation = snapshot.Generation with { GenerateMappings = true } };
string temporary = Path.GetTempFileName();
try
{
    bytes = SchemaSnapshotCodec.Write(mapped);
    File.WriteAllBytes(temporary, bytes);
    var mappingInput = input with
    {
        Original = input.Original with { File = file with { FullPath = temporary,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) } },
        Fingerprint = SchemaSnapshotCodec.Fingerprint(mapped)
    };
    var mappedResult = SchemaStage.Prepare(compilation, [mappingInput], default);
    errors = mappedResult.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    if (!mappedResult.Diagnostics.IsEmpty || !mappedResult.Sources.Any(s => s.HintName.StartsWith("Row_")) || errors.Length != 0)
        throw new Exception(string.Join("\n", mappedResult.Diagnostics.Concat(errors)));
}
finally { File.Delete(temporary); }
