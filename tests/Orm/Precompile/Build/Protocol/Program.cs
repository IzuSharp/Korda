using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Korda.Orm.Precompile.Build;
using Korda.Orm.Precompile.Protocol;

if (args is ["--hold", var lockPath]) return await HostOutcomes.Hold(lockPath);
if (args.Length != 0) return await Child(args);
var root = Directory.CreateTempSubdirectory("orm protocol ").FullName;
try { await Run(root); }
finally { Directory.Delete(root, recursive: true); }
return 0;

static async Task Run(string root)
{
    var input = Path.Combine(root, "Source.cs");
    File.WriteAllText(input, "// protocol input");
    var hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(input)));
    var doc = new ContentFile(input, "consumer/Source.cs", hash);
    var map = ImmutableDictionary<string, string>.Empty;
    var tool = new VersionedTool("tool", "1", hash);
    var host = Describe(Assembly.GetExecutingAssembly());
    var buildTask = Describe(typeof(PrecompileTask).Assembly);
    var invocation = Guid.NewGuid().ToString("N");
    var owned = Directory.CreateDirectory(Path.Combine(root, "KordaOrm", "requests", invocation)).FullName;
    var sample = new CompilerRequest(1, "0.4.0", "0.3.0", hash,
        new("Project", root, "Release", "net11.0", null, "Exe", "completed", false),
        new(tool, tool, host, buildTask, host, tool, tool, []), "Auto", 32, 4_194_304,
        new("15.0", ["A", "B"], "enable", false, true, "Release", null, [], [], null, [], map),
        [new(doc, "utf-8", map)], [], [], new([], [], []), [],
        new(Path.Combine(root, "profiles.json"), "profiles.json", false, false, null),
        new(root, invocation, Path.Combine(owned, "result.json"), "", []));
    HostOutcomes.Verify(sample);
    var first = CompilerProtocol.Fingerprint(sample);
    Check(first == CompilerProtocol.Fingerprint(sample with { Output = sample.Output with { InvocationId = "other" } }), "Invocation leaked into semantic hash");
    Check(first != CompilerProtocol.Fingerprint(sample with { Mode = "Require" }), "Mode omitted from semantic hash");
    var reordered = new CSharpInput("15.0", ["B", "A"], "enable", false, true, "Release", null, [], [], null, [], map);
    Check(first != CompilerProtocol.Fingerprint(sample with { CSharp = reordered }), "Ordered defines omitted");
    var path = Path.Combine(owned, "request.json");
    RejectPath(() => ProtocolPaths.Validate(sample, path, Path.Combine(root, "result.json")));
    var sameSource = sample with { Output = sample.Output with { ResultManifestPath = input } };
    RejectPath(() => ProtocolPaths.Validate(sameSource, path, input));
    Directory.Move(owned, owned + "-real");
    Directory.CreateSymbolicLink(owned, owned + "-real");
    RejectPath(() => ProtocolPaths.Validate(sample, path, sample.Output.ResultManifestPath));
    Directory.Delete(owned);
    Directory.Move(owned + "-real", owned);
    foreach (var (mode, code) in new (string, string?)[]
        { ("completed", null), ("rejected", "ORMPC002"), ("failed", "ORMPC025"), ("invalid-cli", "ORMPC019"),
          ("wrong-host", "ORMPC001"), ("wrong-build-task", "ORMPC001"),
          ("abrupt-exit", "ORMPC019"), ("wrong-exit", "ORMPC019"), ("completed-error", "ORMPC019"), ("missing", "ORMPC019"), ("corrupt", "ORMPC019"),
          ("wrong-hash", "ORMPC018"), ("wrong-id", "ORMPC018"), ("cancelled", "ORMPC019"), ("unknown-field", "ORMPC019"),
          ("duplicate-field", "ORMPC019"), ("null-metadata", "ORMPC019"), ("missing-field", "ORMPC019"), ("unknown-enum", "ORMPC019"), ("edited-input", "ORMPC018") })
    {
        var (request, task, engine) = SetUp(mode);
        Check(task.Execute() == (code is null), $"Wrong success status for {mode}");
        if (code is not null)
            Check(engine.Errors.Any(e => e.Code == code), $"Wrong diagnostic for {mode}: {string.Join(", ", engine.Errors.Select(e => e.Code + " " + e.Message))}");
        if (mode == "abrupt-exit")
            Check(!File.Exists(request.Output.ResultManifestPath) && engine.Errors.All(e => e.Message!.Length < 512),
                "An abruptly terminated host supplied outputs or unbounded diagnostics.");
        if (mode is "wrong-host" or "wrong-build-task")
            Check(!File.Exists(request.Output.ResultManifestPath), "Launched an incompatible compiler tool: " + mode);
        if (mode == "rejected")
            Check(engine.Errors.Single() is { LineNumber: 3, ColumnNumber: 5, EndColumnNumber: 9, File: "consumer/Source.cs" },
                "Original rejection span was lost");
        File.Delete(request.Output.ResultManifestPath);
        File.WriteAllText(input, "// protocol input");
    }
    foreach (var mode in new[] { "cooperate", "ignore", "race" })
    {
        var (_, task, engine) = SetUp(mode);
        var running = Task.Run(task.Execute);
        var ready = Path.Combine(root, mode + ".ready");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!File.Exists(ready)) await Task.Delay(30, deadline.Token);
        var unrelatedPath = Path.Combine(root, mode + ".unrelated");
        using var unrelated = await HostOutcomes.StartLockHolder(unrelatedPath);
        var elapsed = Stopwatch.StartNew();
        task.Cancel();
        Check(!await running.WaitAsync(deadline.Token) && engine.Errors.Any(e => e.Code == "ORMPC019"), "Cancellation accepted " + mode);
        Check(File.Exists(Path.Combine(root, mode + ".ack")), "Child did not receive the exact cancellation line " + mode);
        Check(!unrelated.HasExited, "The MSBuild task stopped a different invocation.");
        if (mode == "ignore")
        {
            Check(elapsed.Elapsed >= TimeSpan.FromSeconds(4.8), "The host lost its five-second cancellation grace.");
            // A zombie may still have a PID; reacquiring its exclusive file proves the descendant released it.
            using var acquired = File.Open(Path.Combine(root, "owned-child.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        unrelated.StandardInput.Close();
        await unrelated.WaitForExitAsync(deadline.Token);
        File.Delete(sample.Output.ResultManifestPath);
    }
    Console.WriteLine("Private compiler argument, result, fingerprint, stale-input and cancellation checks passed.");

    (CompilerRequest, PrecompileTask, Engine) SetUp(string mode)
    {
        var request = sample with { Project = sample.Project with { AssemblyName = mode } };
        if (mode == "wrong-host") request = request with { Tool = request.Tool with { Host = host with { Sha256 = hash } } };
        if (mode == "wrong-build-task") request = request with { Tool = request.Tool with { BuildTask = buildTask with { Sha256 = hash } } };
        request = request with { Output = request.Output with { InputHash = CompilerProtocol.Fingerprint(request) } };
        File.Delete(path);
        CompilerProtocol.WriteRequest(path, request);
        Check(CompilerProtocol.ReadRequest(path).Output.InputHash == request.Output.InputHash, "Request did not roundtrip");
        var engine = new Engine();
        return (request, new PrecompileTask { DotNetHostPath = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT")!, "dotnet"),
            CompilerPath = Assembly.GetExecutingAssembly().Location, RequestPath = path, ResultPath = sample.Output.ResultManifestPath, BuildEngine = engine }, engine);
    }
}

static VersionedTool Describe(Assembly assembly)
{
    using var stream = File.OpenRead(assembly.Location);
    var name = assembly.GetName();
    return new(name.Name!, name.Version!.ToString(), Convert.ToHexStringLower(SHA256.HashData(stream)));
}

static async Task<int> Child(string[] args)
{
    if (args is not ["--request", var requestFile, "--result", var resultFile] ||
        !Path.IsPathFullyQualified(requestFile) || !Path.IsPathFullyQualified(resultFile)) return 64;
    var r = CompilerProtocol.ReadRequest(requestFile);
    var mode = r.Project.AssemblyName;
    var result = new CompilerResult(1, "0.4.0", CompilerOutcome.Completed, r.Output.InvocationId, r.Output.InputHash,
        [], [], [], [], [], [], [], []);
    var code = 0;
    CompilerDiagnostic Error(string id) => new(id, ProtocolSeverity.Error, "Fixture diagnostic",
        new("consumer/Source.cs", 10, 4, 3, 5, 3, 9), null, null);
    switch (mode)
    {
        case "completed":
            var text = new string('x', 1_100_000);
            Console.Out.Write(text);
            Console.Error.Write(text);
            break;
        case "failed": result = WithDiagnostics(CompilerOutcome.Failed, Error("ORMPC025")); code = 2; break;
        case "rejected": result = WithDiagnostics(CompilerOutcome.Rejected, Error("ORMPC002")); code = 1; break;
        case "cancelled": result = WithDiagnostics(CompilerOutcome.Cancelled, Error("ORMPC019")); code = 130; break;
        case "completed-error": result = WithDiagnostics(CompilerOutcome.Completed, Error("ORMPC002")); break;
        case "wrong-exit": code = 2; break;
        case "abrupt-exit":
            Console.Error.Write(new string('e', 200_000));
            Console.Error.Flush();
            Process.GetCurrentProcess().Kill();
            return 137;
        case "invalid-cli": return 64;
        case "missing": return 0;
        case "corrupt": File.WriteAllText(resultFile, "{"); return 0;
        case "wrong-id": result = result with { InvocationId = Guid.NewGuid().ToString("N") }; break;
        case "wrong-hash": result = result with { InputHash = new string('0', 64) }; break;
        case "edited-input": File.AppendAllText(r.Sources[0].File.FullPath, " edit"); break;
        case "cooperate" or "ignore" or "race":
            using (var descendant = mode == "ignore" ?
                await HostOutcomes.StartLockHolder(Path.Combine(r.Output.IntermediateRoot, "owned-child.lock")) : null)
            {
                File.WriteAllText(Path.Combine(r.Output.IntermediateRoot, mode + ".ready"), "");
                Check(await Console.In.ReadLineAsync() == "cancel", "Unexpected control line");
                File.WriteAllText(Path.Combine(r.Output.IntermediateRoot, mode + ".ack"), "");
                if (mode == "ignore") await Task.Delay(Timeout.Infinite);
                if (mode == "cooperate") return 130;
            }
            break;
    }
    CompilerProtocol.WriteResult(resultFile, result);
    if (mode == "unknown-field" || mode == "unknown-enum")
    {
        var json = JsonNode.Parse(File.ReadAllBytes(resultFile))!.AsObject();
        json[mode == "unknown-field" ? "unrecognised" : "outcome"] = "unknown";
        File.WriteAllText(resultFile, json.ToJsonString());
    }
    if (mode is "null-metadata" or "missing-field")
    {
        var json = JsonNode.Parse(File.ReadAllBytes(resultFile))!.AsObject();
        if (mode == "null-metadata")
            json["replacements"] = JsonNode.Parse("""[{"originalLogicalPath":"a","replacementRelativePath":"b","itemMetadata":{"Tag":null}}]""");
        else json.Remove("inputHash");
        File.WriteAllText(resultFile, json.ToJsonString());
    }
    if (mode == "duplicate-field")
        File.WriteAllText(resultFile, File.ReadAllText(resultFile).Replace("{", "{\"schemaVersion\":1,", StringComparison.Ordinal));
    return code;

    CompilerResult WithDiagnostics(CompilerOutcome outcome, CompilerDiagnostic diagnostic) =>
        new(1, "0.4.0", outcome, r.Output.InvocationId, r.Output.InputHash, [], [], [], [], [diagnostic], [], [], []);
}

static void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
}

static void RejectPath(Action validate)
{
    try { validate(); }
    catch (ProtocolException e) when (e.Code == "ORMPC018") { return; }
    throw new Exception("Accepted a path outside the private request owner");
}
