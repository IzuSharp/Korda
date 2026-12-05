using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using Korda.Orm.Precompile.Protocol;

namespace Korda.Orm.Compiler.IO;

internal sealed record DocumentOutput(string Name, string Kind, SourceInput? Original, byte[] Bytes);

internal static class GenerationDirectory
{
    internal static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static CompilerResult? Reuse(CompilerRequest request, CancellationToken token)
    {
        var root = request.Output.IntermediateRoot;
        var inventory = Path.Combine(root, "KordaOrm", "retained-generations.json");
        if (request.Project.DesignTimeBuild || !File.Exists(inventory)) return null;
        if (new FileInfo(inventory).LinkTarget != null) throw Invalid();
        using var entries = JsonDocument.Parse(File.ReadAllBytes(inventory),
            new JsonDocumentOptions { AllowDuplicateProperties = false });
        var hash = request.Output.InputHash;
        foreach (var entry in entries.RootElement.GetProperty("generations").EnumerateArray())
        {
            if (entry.GetProperty("inputHash").GetString() != hash) continue;
            string prefix = "KordaOrm/generations/" + hash + "/";
            string final = Path.Combine(root, "KordaOrm/generations", hash);
            string manifest = Path.Combine(final, "manifest.json");
            foreach (var path in new[] { Path.GetDirectoryName(final)!, final, manifest })
                if (new FileInfo(path).LinkTarget != null) throw Invalid();
            if (entry.GetProperty("manifestPath").GetString() != prefix + "manifest.json" ||
                Digest(File.ReadAllBytes(manifest)) != entry.GetProperty("manifestSha256").GetString()) throw Invalid();
            var cached = CompilerProtocol.ReadResult(manifest) with { InvocationId = request.Output.InvocationId };
            CompilerProtocol.ValidateResult(request, cached, 0);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in cached.GeneratedFiles)
            {
                token.ThrowIfCancellationRequested();
                var name = Path.GetFileName(file.OwnedRelativePath);
                if (!name.EndsWith(".cs", StringComparison.Ordinal) || file.OwnedRelativePath != prefix + name ||
                    !paths.Add(file.OwnedRelativePath) || name.Contains('\\')) throw Invalid();
                string path = Path.Combine(final, name);
                if (new FileInfo(path).LinkTarget != null || Digest(File.ReadAllBytes(path)) != file.Sha256) throw Invalid();
            }
            if (!paths.SetEquals(entry.GetProperty("files").EnumerateArray().Select(f => f.GetString()!)) ||
                paths.Count + 1 != Directory.GetFileSystemEntries(final).Length) throw Invalid();
            return cached;
        }
        return null;
    }

    internal static CompilerResult Publish(CompilerRequest request, CompilerResult result, List<DocumentOutput> documents,
        CancellationToken token)
    {
        var root = request.Output.IntermediateRoot;
        var relative = "KordaOrm/generations/" + request.Output.InputHash + "/";
        string parent = Path.Combine(root, "KordaOrm/generations");
        string final = Path.Combine(parent, request.Output.InputHash);
        string temp = Path.Combine(parent, ".tmp-" + request.Output.InvocationId);
        foreach (var path in new[] { Path.Combine(root, "KordaOrm"), parent, final, temp })
            if (new DirectoryInfo(path).LinkTarget != null) throw Invalid();
        Directory.CreateDirectory(parent);
        if (Directory.Exists(temp)) throw Invalid();
        Directory.CreateDirectory(temp);
        try
        {
            var files = ImmutableArray.CreateBuilder<GeneratedFile>();
            var replacements = ImmutableArray.CreateBuilder<CompileReplacement>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var inputs = ProtocolInputs.Files(request).Select(f => Path.GetFullPath(f.FullPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var doc in documents.OrderBy(d => d.Name, StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                if (!doc.Name.EndsWith(".cs", StringComparison.Ordinal) || doc.Name.Contains('\\') ||
                    Path.GetFileName(doc.Name) != doc.Name || inputs.Contains(Path.Combine(final, doc.Name))) throw Invalid();
                if (!names.Add(doc.Name))
                    throw new ProtocolException("ORMPC023", "Two generated sources claim the same document identity.");
                string output = relative + doc.Name;
                File.WriteAllBytes(Path.Combine(temp, doc.Name), doc.Bytes);
                files.Add(new(output, doc.Kind, doc.Original?.File.LogicalPath, Digest(doc.Bytes)));
                if (doc.Original is { } source)
                    replacements.Add(new(source.File.LogicalPath, output, source.Metadata));
            }
            result = new(result.SchemaVersion, result.ContractVersion, result.Outcome, result.InvocationId,
                result.InputHash, files.ToImmutable(), replacements.ToImmutable(), result.SourceCoverage, result.Sites,
                result.Diagnostics, result.AnalyzedSchemas, result.Tools, result.ObsoleteOwnedFiles);
            ProtocolInputs.Verify(request);
            token.ThrowIfCancellationRequested();
            if (!Directory.Exists(final))
            {
                // The immutable generation has a content-derived identity. The host returns the caller's own invocation ID.
                var manifest = result with { InvocationId = result.InputHash[..32] };
                CompilerProtocol.WriteResult(Path.Combine(temp, "manifest.json"), manifest);
                Directory.Move(temp, final);
            }
            else
            {
                // Reuse only byte-identical immutable files. Never replace a corrupt generation in place.
                var manifest = Path.Combine(final, "manifest.json");
                if (new FileInfo(manifest).LinkTarget != null) throw Invalid();
                var cached = CompilerProtocol.ReadResult(manifest);
                if (cached.Outcome != CompilerOutcome.Completed || cached.InputHash != result.InputHash ||
                    !cached.GeneratedFiles.SequenceEqual(result.GeneratedFiles) ||
                    Directory.GetFileSystemEntries(final).Length != names.Count + 1) throw Invalid();
                foreach (var doc in documents)
                {
                    var path = Path.Combine(final, doc.Name);
                    if (new FileInfo(path).LinkTarget != null || !doc.Bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path))) throw Invalid();
                }
            }
            return result;
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); }
    }

    private static InvalidDataException Invalid() => new("ORMPC018: invalid or conflicting generation ownership.");
}
