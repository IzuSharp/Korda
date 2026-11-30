using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Korda.Orm.Generation.Emission;

namespace Korda.Orm.SchemaTool;

internal static class GeneratedFileManifest
{
    private const string Filename = "korda-generated.manifest.json";
    private sealed record Entry(string Path, string Sha256);
    private sealed record Manifest(int FormatVersion, string InputFingerprint, Entry[] Files);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static void Write(string output, string fingerprint, ImmutableArray<GeneratedSource> sources,
        string input, string? response, CancellationToken token)
    {
        var root = Path.GetFullPath(output);
        // Serialize cooperating tool processes through publication and any rollback.
        using var mutex = new Mutex(false, "Korda.Orm.SchemaTool." + Digest(Encoding.UTF8.GetBytes(root)));
        try
        {
            while (!mutex.WaitOne(100)) token.ThrowIfCancellationRequested();
        }
        catch (AbandonedMutexException) { } // The current thread now owns the mutex.
        try { Publish(root, fingerprint, sources, input, response, token); }
        finally { mutex.ReleaseMutex(); }
    }

    private static void Publish(string root, string fingerprint, ImmutableArray<GeneratedSource> sources,
        string input, string? response, CancellationToken token)
    {
        var manifestPath = Path.Combine(root, Filename);
        var protectedPaths = new HashSet<string>(StringComparer.Ordinal) { Path.GetFullPath(input) };
        if (response != null) protectedPaths.Add(Path.GetFullPath(response));
        Directory.CreateDirectory(root);
        if (new FileInfo(manifestPath).LinkTarget != null || protectedPaths.Contains(manifestPath)) throw new IOException();
        var old = File.Exists(manifestPath) ? JsonSerializer.Deserialize<Manifest>(File.ReadAllBytes(manifestPath), Json) : new Manifest(1, fingerprint, []);
        if (old is not { FormatVersion: 1, Files: not null } || !IsDigest(old.InputFingerprint)) throw new IOException();
        var owned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in old.Files)
        {
            if (file == null || !IsDigest(file.Sha256) || !owned.Add(file.Path)) throw new IOException();
            string destination = Resolve(file.Path);
            if (File.Exists(destination) && Digest(File.ReadAllBytes(destination)) != file.Sha256) throw new IOException("Modified generated file.");
        }

        var staged = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var entries = new List<Entry>();
        foreach (var source in sources.OrderBy(s => s.HintName, StringComparer.Ordinal))
        {
            string destination = Resolve(source.HintName);
            if (File.Exists(destination) && !owned.Contains(source.HintName)) throw new IOException("Unowned output file.");
            var bytes = Encoding.UTF8.GetBytes(source.Text);
            entries.Add(new(source.HintName, Digest(bytes)));
            staged.Add(destination, bytes);
        }
        staged.Add(manifestPath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Manifest(1, fingerprint, [.. entries]), Json) + "\n"));
        var touched = owned.Select(Resolve).Concat(staged.Keys).Distinct(StringComparer.Ordinal).ToArray();
        var previous = touched.ToDictionary(p => p, p => File.Exists(p) ? File.ReadAllBytes(p) : null);
        var changed = new List<string>();
        try
        {
            foreach (string path in touched.Where(p => p != manifestPath).Append(manifestPath))
            {
                token.ThrowIfCancellationRequested();
                if (staged.TryGetValue(path, out var bytes)) AtomicOutput.Write(path, bytes);
                else File.Delete(path);
                changed.Add(path);
            }
        }
        catch
        {
            foreach (var path in changed.AsEnumerable().Reverse())
                if (previous[path] is { } bytes) AtomicOutput.Write(path, bytes); else File.Delete(path);
            throw;
        }

        string Resolve(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.EndsWith(".g.cs", StringComparison.Ordinal)) throw new IOException();
            int separator = name.LastIndexOf('_');
            if (separator < 1 || name[..separator] is not ("table" or "tables" or "row" or "Row" or "enum" or "schema" or "schema_roots") ||
                !IsDigest(name[(separator + 1)..^5])) throw new IOException();
            string path = Path.Combine(root, name);
            if (new FileInfo(path).LinkTarget != null || protectedPaths.Contains(path) || Directory.Exists(path)) throw new IOException();
            return path;
        }
    }

    private static bool IsDigest(string? value) => value is { Length: 64 } && value.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f');
}

internal static class AtomicOutput
{
    internal static void Write(string path, byte[] data, CancellationToken token = default) =>
        Write(path, data, token, File.Move);

    internal static void Write(string path, byte[] data, CancellationToken token, Action<string, string, bool> move)
    {
        var temp = Path.Combine(Path.GetDirectoryName(path)!, ".korda-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(data);
                stream.Flush(true);
            }
            token.ThrowIfCancellationRequested();
            move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
