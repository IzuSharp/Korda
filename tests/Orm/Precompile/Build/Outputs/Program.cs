using System.Collections.Immutable;
using System.Security.Cryptography;
using Korda.Orm.Precompile.Protocol;

string project = args[0], invocation = args[1];
string intermediate = Path.Combine(project, "obj");
var config = ImmutableDictionary<string, string>.Empty;
var metadata = config.Add("Link", "linked/A.cs").Add("Role", "original");
ContentFile Input(string name, string logical) => new(Path.Combine(project, name), logical, Hash(Path.Combine(project, name)));
var first = Input("A.cs", "linked/A.cs");
var second = Input("B.cs", "B.cs");
var tool = new VersionedTool("fixture", "1", first.Sha256);
string work = Path.Combine(intermediate, "KordaOrm", "requests", invocation);
Directory.CreateDirectory(work);
var request = new CompilerRequest(1, "0.4.0", "0.3.0", first.Sha256,
    new("app", project, "Release", "net11.0", null, "Exe", "fixture", false),
    new(tool, tool, tool, tool, tool, tool, tool, []), "Auto", 32, 4_194_304,
    new("15.0", [], "enable", false, false, "Release", null, [], [], null, [], config),
    [new(first, "utf-8", metadata), new(second, "utf-8", config)], [], [], new([], [], []), [],
    new(Path.Combine(project, "profiles.json"), "profiles.json", false, false, null),
    new(intermediate, invocation, Path.Combine(work, "result.json"), "", []));
string hash = CompilerProtocol.Fingerprint(request);
request = request with { Output = request.Output with { InputHash = hash } };
CompilerProtocol.WriteRequest(Path.Combine(work, "request.json"), request);
string prefix = "KordaOrm/generations/" + hash + "/";
string generation = Path.Combine(intermediate, prefix);
Directory.CreateDirectory(generation);
GeneratedFile Add(string filename, string kind, string? owner)
{
    string path = Path.Combine(generation, filename);
    if (!File.Exists(path)) File.WriteAllText(path, "// " + kind + " " + hash);
    return new(prefix + filename, kind, owner, Hash(path));
}
var result = new CompilerResult(1, "0.4.0", CompilerOutcome.Completed, invocation, hash,
    [Add("Replaced.cs", "Replacement", first.LogicalPath), Add("Plan.cs", "Plan", null), Add("Schema.cs", "Schema", null)],
    [new(first.LogicalPath, prefix + "Replaced.cs", metadata)],
    [new(first.LogicalPath, first.Sha256, first.Sha256), new(second.LogicalPath, second.Sha256, second.Sha256)],
    [], [], [], [], []);
string manifest = Path.Combine(generation, "manifest.json");
if (!File.Exists(manifest)) CompilerProtocol.WriteResult(manifest, result);
CompilerProtocol.WriteResult(request.Output.ResultManifestPath, result);

static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
