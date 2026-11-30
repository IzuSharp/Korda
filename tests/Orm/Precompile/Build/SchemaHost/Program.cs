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
static ContentFile Capture(string path) => new(path, Path.GetFileName(path),
    Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))));
var references = File.ReadAllLines(referenceInventory).Select(p => new ReferenceInput(Capture(p),
    System.Reflection.AssemblyName.GetAssemblyName(p).FullName, [], false, null)).ToImmutableArray();
var project = new ProjectInput("Model", Path.GetDirectoryName(snapshotPath)!, "Release", "net11.0", null, "Library", "Model", false);
var csharp = new CSharpInput("15", ["ACTIVE"], "enable", false, true, "Release", null, [], [], null, [],
    ImmutableDictionary<string, string>.Empty);
var sourcePath = Path.GetTempFileName();
CSharpCompilation compilation;
try
{
    File.WriteAllText(sourcePath, "#if ACTIVE\nclass Consumer { public object Archive => Example.Archive.Tables.Archive; }\n#endif");
    var source = new SourceInput(Capture(sourcePath), "utf-8", ImmutableDictionary<string, string>.Empty);
    compilation = CompilationInputLoader.Load(project, csharp, [source], references, default);
    if (compilation.GetTypeByMetadataName("Consumer") is null || !compilation.Options.CheckOverflow)
        throw new Exception("The SDK compilation options did not reach the host.");
    File.AppendAllText(sourcePath, " ");
    try
    {
        CompilationInputLoader.Load(project, csharp, [source], references, default);
        throw new Exception("The host used an edited original.");
    }
    catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC018", StringComparison.Ordinal)) { }
}
finally { File.Delete(sourcePath); }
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

var pg = Korda.Orm.PostgreSqlProfile.Create();
string settings = System.Text.Json.JsonSerializer.Serialize(pg.Settings);
var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
string json = $$"""{"formatVersion":1,"defaultProfiles":[],"profiles":[{"name":"pg","family":"PostgreSql","minimumVersion":"18.0","maximumExclusive":"19.0","placeholders":"Numbered","settings":{{settings}}}]}""";
try
{
    ConfiguredProfiles Parse(byte[] utf8)
    {
        File.WriteAllBytes(path, utf8);
        return ProfilesConfigurationReader.Read(new(path, "profiles.json", true, true,
            Convert.ToHexStringLower(SHA256.HashData(utf8))))!;
    }

    var exact = Parse(System.Text.Encoding.UTF8.GetBytes(json));
    if (!exact.DefaultProfiles.IsEmpty || exact.Profiles is not [{ Name: "pg" } match] || !match.Profile.Equals(pg))
        throw new Exception("Explicit profile changed or was selected without a default.");
    foreach (var invalid in new[] { json.Replace("[]", "[\"unknown\"]"),
        json.Replace("\"formatVersion\":1", "\"formatVersion\":1,\"formatVersion\":1"),
        json.Replace("Numbered", "Named"), json.Replace("\"rules_version\"", "\"invalid_key\"") })
    {
        try { Parse(System.Text.Encoding.UTF8.GetBytes(invalid)); throw new Exception("Accepted invalid profiles."); }
        catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC006", StringComparison.Ordinal)) { }
    }
}
finally { File.Delete(path); }

var contract = references.Single(r => r.AssemblyIdentity.StartsWith("Korda.Orm.Contracts,", StringComparison.Ordinal));
var runtime = Capture(Path.Combine(AppContext.BaseDirectory, "Korda.Orm.Contracts.dll"));
var implementation = new ImplementationInput(contract.AssemblyIdentity, "0.4.0", runtime, runtime);
if (contract.File.Sha256 == runtime.Sha256)
    throw new Exception("The fixture must exercise distinct reference and implementation assemblies.");
SemanticAssemblyVerifier.Verify([contract with { Implementation = runtime }], [implementation]);
try
{
    SemanticAssemblyVerifier.Verify([contract with { Implementation = contract.File }],
        [implementation with { ApplicationImplementation = contract.File }]);
    throw new Exception("The host accepted the reference assembly as the executable semantic implementation.");
}
catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC001", StringComparison.Ordinal)) { }
