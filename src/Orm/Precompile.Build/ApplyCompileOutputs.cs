using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Korda.Orm.Precompile.Build;

/// <summary>Applies a completed invocation's verified source inventory to an SDK Compile list.</summary>
public sealed class ApplyCompileOutputs : Microsoft.Build.Utilities.Task, ICancelableTask
{
    private readonly CancellationTokenSource cancellation = new();

    /// <inheritdoc/>
    public void Cancel()
    {
        cancellation.Cancel();
        Log.LogMessage(MessageImportance.Low, "Cancelling compiler output application.");
    }

    /// <summary>Project owning the exclusively leased output root.</summary>
    [Required] public string ProjectFile { get; set; } = "";
    /// <summary>Project intermediate directory for this inner build.</summary>
    [Required] public string IntermediateRoot { get; set; } = "";
    /// <summary>Identity of the invocation for which the host ran.</summary>
    [Required] public string InvocationId { get; set; } = "";
    /// <summary>Original request manifest written for this invocation.</summary>
    [Required] public string RequestPath { get; set; } = "";
    /// <summary>Input fingerprint returned by the preparation task in this invocation.</summary>
    [Required] public string ExpectedInputHash { get; set; } = "";
    /// <summary>Original ordered SDK Compile items.</summary>
    public ITaskItem[] Sources { get; set; } = [];
    /// <summary>The complete ordered Compile items after validation.</summary>
    [Output] public ITaskItem[] FinalCompile { get; private set; } = [];
    /// <summary>Complete validated generation inventory for SDK FileWrites.</summary>
    [Output] public ITaskItem[] RetainedFileWrites { get; private set; } = [];

    /// <inheritdoc/>
    public override bool Execute()
    {
        if (!new BuildRootLease { ProjectFile = ProjectFile, IntermediateRoot = IntermediateRoot, InvocationId = InvocationId,
                BuildEngine = BuildEngine }.Execute()) return false;
        try
        {
            cancellation.Token.ThrowIfCancellationRequested();
            var store = new GenerationInventory(ProjectFile, IntermediateRoot);
            var request = CompilerProtocol.ReadRequest(RequestPath);
            if (request.Project.DesignTimeBuild || request.Output.InputHash != ExpectedInputHash ||
                request.Output.InvocationId != InvocationId || request.Output.IntermediateRoot != store.Root ||
                Path.GetDirectoryName(Path.GetFullPath(ProjectFile)) != request.Project.Directory)
                throw new ProtocolException("ORMPC018", "The compiler request belongs to a different project, output root or invocation.");
            ProtocolPaths.Validate(request, RequestPath, request.Output.ResultManifestPath);
            var result = CompilerProtocol.ReadResult(request.Output.ResultManifestPath);
            CompilerProtocol.ValidateResult(request, result, 0);
            var generation = store.Inspect(result);
            var final = Prepare(store, request, result);
            ProtocolInputs.Verify(request);
            RetainedFileWrites = store.Commit(generation, cancellation.Token);
            FinalCompile = final;
            return true;
        }
        catch (OperationCanceledException)
        {
            Log.LogError(null, "ORMPC019", null, ProjectFile, 0, 0, 0, 0, "Compiler output application was cancelled.");
            return false;
        }
        catch (Exception e) when (GenerationInventory.IsInventoryError(e))
        {
            Log.LogError(null, e is ProtocolException p ? p.Code : "ORMPC018", null, ProjectFile, 0, 0, 0, 0,
                "Cannot apply this invocation's compiler output: " + e.Message);
            return false;
        }
    }

    private ITaskItem[] Prepare(GenerationInventory store, CompilerRequest request, CompilerResult result)
    {
        if (Sources.Length != request.Sources.Length || result.SourceCoverage.Length != Sources.Length)
            throw GenerationInventory.Invalid("Source or coverage inventory is incomplete.");
        var originals = new Dictionary<string, SourceInput>(StringComparer.Ordinal);
        var physical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Sources.Length; i++)
        {
            var source = request.Sources[i];
            var item = Sources[i];
            var metadata = item.CloneCustomMetadata();
            if (!originals.TryAdd(source.File.LogicalPath, source) || !physical.Add(source.File.FullPath) ||
                item.GetMetadata("FullPath") != source.File.FullPath || !EqualMetadata(source.Metadata,
                    metadata.Keys.Cast<string>().Select(key => KeyValuePair.Create(key, (string)metadata[key]!))))
                throw GenerationInventory.Invalid("Original Compile identity, ordering or metadata changed.");
        }
        var covered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in result.SourceCoverage)
            if (!covered.Add(row.LogicalPath) || !originals.TryGetValue(row.LogicalPath, out var source) ||
                row.SourceChecksum != source.File.Sha256 || !CompilerProtocol.IsDigest(row.CoverageHash))
                throw GenerationInventory.Invalid("Source coverage differs from the captured Compile inventory.");

        var files = result.GeneratedFiles.ToDictionary(g => g.OwnedRelativePath, StringComparer.Ordinal);
        var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var replace in result.Replacements)
            if (!originals.TryGetValue(replace.OriginalLogicalPath, out var source) ||
                !EqualMetadata(source.Metadata, replace.ItemMetadata) || !replacements.TryAdd(source.File.FullPath, replace.ReplacementRelativePath) ||
                !files.TryGetValue(replace.ReplacementRelativePath, out var generated) || generated.Kind != "Replacement" ||
                generated.OriginalLogicalPath != source.File.LogicalPath)
                throw GenerationInventory.Invalid("A replacement does not belong to its original source.");
        var final = new List<ITaskItem>(Sources.Length + files.Count);
        for (int i = 0; i < Sources.Length; i++)
        {
            var item = Sources[i];
            final.Add(replacements.TryGetValue(request.Sources[i].File.FullPath, out var relative)
                ? new TaskItem(item) { ItemSpec = store.Resolve(relative) } : item);
        }
        foreach (var file in result.GeneratedFiles)
        {
            string path = store.Resolve(file.OwnedRelativePath);
            if (!physical.Add(path)) throw GenerationInventory.Invalid("Generated source collides with an original Compile item.");
            if (file.Kind == "Replacement")
            {
                if (file.OriginalLogicalPath is not { } logical || !originals.TryGetValue(logical, out var source) ||
                    replacements.GetValueOrDefault(source.File.FullPath) != file.OwnedRelativePath)
                    throw GenerationInventory.Invalid("Unclaimed generated replacement.");
            }
            else if (file.Kind is "Plan" or "Schema" && file.OriginalLogicalPath is null)
                final.Add(new TaskItem(path));
            else throw GenerationInventory.Invalid("Unrecognized generated source kind or owner.");
        }
        return [.. final];
    }

    private static bool EqualMetadata(IReadOnlyDictionary<string, string> expected, IEnumerable<KeyValuePair<string, string>> other)
    {
        var actual = other.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        return expected.Count == actual.Count && expected.All(p => actual.TryGetValue(p.Key, out var value) && value == p.Value);
    }
}
