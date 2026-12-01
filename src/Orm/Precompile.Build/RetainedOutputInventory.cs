using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Korda.Orm.Precompile.Build;

/// <summary>Tracks complete immutable generations through incremental builds and removes owned files on explicit Clean.</summary>
public sealed class RetainedOutputInventory : Microsoft.Build.Utilities.Task
{
    /// <summary>The project owning this invocation.</summary>
    [Required] public string ProjectFile { get; set; } = "";
    /// <summary>Intermediate root leased for the complete build.</summary>
    [Required] public string IntermediateRoot { get; set; } = "";
    /// <summary>Complete build-lifetime invocation identity.</summary>
    [Required] public string InvocationId { get; set; } = "";
    /// <summary>Remove verified owned generations under the exclusive lease.</summary>
    public bool Clean { get; set; }
    /// <summary>All retained files for the SDK IncrementalClean inventory.</summary>
    [Output] public ITaskItem[] RetainedFileWrites { get; private set; } = [];

    /// <summary>Known prior generated sources with protocol-relative identities and digests.</summary>
    [Output] public ITaskItem[] PreviousOwnedFiles { get; private set; } = [];
    /// <summary>Absolute identities of retained generated sources, for filtering prior Compile items.</summary>
    [Output] public ITaskItem[] OwnedGeneratedSources { get; private set; } = [];

    /// <inheritdoc/>
    public override bool Execute()
    {
        if (!new BuildRootLease { ProjectFile = ProjectFile, IntermediateRoot = IntermediateRoot, InvocationId = InvocationId,
                BuildEngine = BuildEngine }.Execute()) return false;
        try
        {
            var store = new GenerationInventory(ProjectFile, IntermediateRoot);
            (RetainedFileWrites, PreviousOwnedFiles) = store.Track(Clean);
            OwnedGeneratedSources = [.. PreviousOwnedFiles.Select(i => new TaskItem(store.Resolve(i.ItemSpec)))];
            return true;
        }
        catch (Exception e) when (GenerationInventory.IsInventoryError(e))
        {
            Log.LogError(null, "ORMPC018", null, ProjectFile, 0, 0, 0, 0, "Invalid retained compiler outputs: " + e.Message);
            return false;
        }
    }
}

internal sealed record GenerationPointer(string InputHash, string ManifestSha256);
internal sealed record RetainedGeneration(string InputHash, string ManifestSha256, string ManifestPath, string[] Files);
internal sealed record RetainedGenerations(RetainedGeneration[] Generations);

internal sealed class GenerationInventory
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true, AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    internal string Root { get; }
    private string Inventory => Resolve("KordaOrm/retained-generations.json");
    private string Current => Resolve("KordaOrm/current.json");
    internal GenerationInventory(string projectFile, string intermediateRoot)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(intermediateRoot, Path.GetDirectoryName(Path.GetFullPath(projectFile))!));
        if (new DirectoryInfo(Root).LinkTarget is not null) throw Invalid("Linked intermediate root.");
    }

    internal static bool IsInventoryError(Exception e) => e is ProtocolException or IOException or UnauthorizedAccessException
        or ArgumentException or JsonException or NotSupportedException or InvalidDataException;
    internal static InvalidDataException Invalid(string message) => new(message);

    internal string Resolve(string relative)
    {
        string current = Root;
        if (relative.Contains('\\') || relative.Contains(':') || Path.IsPathRooted(relative))
            throw Invalid("Unexpected output path.");
        foreach (string part in relative.Split('/'))
        {
            if (part is "" or "." or "..") throw Invalid("Noncanonical output path.");
            current = Path.Combine(current, part);
            if (new FileInfo(current).LinkTarget is not null) throw Invalid("Symbolic link in an owned output path.");
        }
        return current;
    }

    private static string Prefix(string hash)
    {
        if (hash is null || !CompilerProtocol.IsDigest(hash)) throw Invalid("Invalid generation identity.");
        return "KordaOrm/generations/" + hash + "/";
    }

    private static void CheckName(string relative, string prefix)
    {
        if (relative is null || !relative.StartsWith(prefix, StringComparison.Ordinal) || relative.Length <= prefix.Length + 3 ||
            relative[prefix.Length..].Contains('/') || !relative.EndsWith(".cs", StringComparison.Ordinal) ||
            relative.Any(char.IsControl))
            throw Invalid("Unexpected generated C# location.");
    }

    internal RetainedGeneration Inspect(CompilerResult result)
    {
        string prefix = Prefix(result.InputHash);
        string manifest = prefix + "manifest.json";
        var cached = CompilerProtocol.ReadResult(Resolve(manifest));
        // Only the invocation identity can change when reusing a successful immutable generation.
        if (!Guid.TryParseExact(cached.InvocationId, "N", out _) ||
            !JsonElement.DeepEquals(JsonSerializer.SerializeToElement(result with { InvocationId = cached.InvocationId }),
                JsonSerializer.SerializeToElement(cached)))
            throw Invalid("The immutable manifest differs from this invocation's result.");
        var paths = result.GeneratedFiles.Select(f => f.OwnedRelativePath).Order(StringComparer.Ordinal).ToArray();
        var retained = new RetainedGeneration(result.InputHash, Digest(Resolve(manifest)), manifest, paths);
        Validate(retained, cleaning: false);
        return retained;
    }

    private void Validate(RetainedGeneration entry, bool cleaning)
    {
        string prefix = Prefix(entry.InputHash);
        if (entry.ManifestPath != prefix + "manifest.json" || !CompilerProtocol.IsDigest(entry.ManifestSha256) ||
            entry.Files.Distinct(StringComparer.OrdinalIgnoreCase).Count() != entry.Files.Length)
            throw Invalid("Invalid retained generation inventory.");
        foreach (var relative in entry.Files)
        {
            CheckName(relative, prefix);
            Resolve(relative);
        }
        string manifest = Resolve(entry.ManifestPath);
        string directory = Path.GetDirectoryName(manifest)!;
        if (cleaning && !Directory.Exists(directory)) return;
        if (cleaning && !File.Exists(manifest) && !Directory.EnumerateFileSystemEntries(directory).Any()) return;
        if (Digest(manifest) != entry.ManifestSha256) throw Invalid("Generation manifest checksum mismatch.");
        var result = CompilerProtocol.ReadResult(manifest);
        if (result.Outcome != CompilerOutcome.Completed || result.InputHash != entry.InputHash ||
            result.ContractVersion != "0.4.0" || result.SchemaVersion != 1 ||
            !entry.Files.SequenceEqual(result.GeneratedFiles.Select(f => f.OwnedRelativePath).Order(StringComparer.Ordinal)))
            throw Invalid("Retained inventory does not match its generation.");
        var expected = entry.Files.Select(Resolve).Append(manifest).ToHashSet(StringComparer.Ordinal);
        if (Directory.EnumerateFileSystemEntries(directory).Any(path => !expected.Contains(path)))
            throw Invalid("Unexpected entry in an immutable generation.");
        foreach (var file in result.GeneratedFiles)
        {
            string path = Resolve(file.OwnedRelativePath);
            if (cleaning && !File.Exists(path)) continue;
            if (Digest(path) != file.Sha256) throw Invalid("Generated file checksum mismatch.");
        }
    }

    private static string Digest(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static T Read<T>(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, Json) ?? throw Invalid("Empty retained output inventory.");
    }

    private List<RetainedGeneration> Load(bool clean)
    {
        var entries = File.Exists(Inventory) ? Read<RetainedGenerations>(Inventory).Generations.ToList() : [];
        if (entries.Any(e => e is null) || entries.Select(e => e.InputHash).Distinct().Count() != entries.Count)
            throw Invalid("Duplicate or empty retained generation.");
        foreach (var entry in entries) Validate(entry, clean);
        if (File.Exists(Current))
        {
            var pointer = Read<GenerationPointer>(Current);
            if (!entries.Any(e => e.InputHash == pointer.InputHash && e.ManifestSha256 == pointer.ManifestSha256))
                throw Invalid("The current generation has no matching retained inventory.");
        }
        return entries;
    }

    internal ITaskItem[] Commit(RetainedGeneration next, CancellationToken token)
    {
        var entries = Load(false);
        if (entries.FirstOrDefault(e => e.InputHash == next.InputHash) is { } existing)
        {
            if (existing.ManifestSha256 != next.ManifestSha256) throw Invalid("An immutable generation changed.");
        }
        else entries.Add(next);
        // Cancellation wins until publication starts. Finish the pointer update once ownership is recorded.
        token.ThrowIfCancellationRequested();
        // A crash after recording ownership leaves the previous current pointer valid.
        Write(Inventory, new RetainedGenerations([.. entries.OrderBy(e => e.InputHash, StringComparer.Ordinal)]));
        Write(Current, new GenerationPointer(next.InputHash, next.ManifestSha256));
        return FileWrites(entries);
    }

    private static void Write<T>(string path, T value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(pending, FileMode.CreateNew)) file.Write(bytes);
            File.Move(pending, path, overwrite: true);
        }
        finally { File.Delete(pending); }
    }

    private ITaskItem[] FileWrites(IEnumerable<RetainedGeneration> entries) =>
        [.. entries.SelectMany(e => e.Files.Append(e.ManifestPath)).Select(Resolve).Concat(
            new[] { Inventory, Current, Resolve("KordaOrmCompileState.cache"),
                Resolve("KordaOrm/Korda.Orm.Precompile.GeneratedMSBuildEditorConfig.editorconfig") }.Where(File.Exists))
            .Select(path => new TaskItem(path))];

    internal (ITaskItem[] FileWrites, ITaskItem[] Owned) Track(bool clean)
    {
        var entries = Load(clean);
        if (!clean)
        {
            var owned = new List<ITaskItem>();
            foreach (var entry in entries)
            {
                var result = CompilerProtocol.ReadResult(Resolve(entry.ManifestPath));
                foreach (var file in result.GeneratedFiles)
                {
                    var item = new TaskItem(file.OwnedRelativePath);
                    item.SetMetadata("Kind", file.Kind);
                    item.SetMetadata("Sha256", file.Sha256);
                    if (file.OriginalLogicalPath is { } logical) item.SetMetadata("OriginalLogicalPath", logical);
                    owned.Add(item);
                }
            }
            return (FileWrites(entries), [.. owned]);
        }
        // Validate all generations before deleting the first leaf. Keep the inventory until last
        // so a cancelled Clean can resume after any individual file or directory removal.
        foreach (var entry in entries)
        {
            string manifest = Resolve(entry.ManifestPath);
            string directory = Path.GetDirectoryName(manifest)!;
            if (!Directory.Exists(directory)) continue;
            foreach (string path in entry.Files.Select(Resolve)) File.Delete(path);
            File.Delete(manifest);
            Directory.Delete(directory);
        }
        foreach (string file in new[] { Resolve("KordaOrmCompileState.cache"),
            Resolve("KordaOrm/Korda.Orm.Precompile.GeneratedMSBuildEditorConfig.editorconfig"), Current, Inventory })
            if (File.Exists(file)) File.Delete(file);
        return ([], []);
    }
}
