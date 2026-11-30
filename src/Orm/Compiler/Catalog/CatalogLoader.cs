using System.Security.Cryptography;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class CatalogLoader
{
    internal static byte[] Resource(string name)
    {
        using var stream = typeof(CatalogLoader).Assembly.GetManifestResourceStream("Korda.Orm.Compiler." + name)
            ?? throw CatalogValidator.Invalid($"Missing compiled-in metadata '{name}'.");
        using var output = new MemoryStream();
        stream.CopyTo(output);
        return output.ToArray();
    }

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    // The embedded source manifest is the independently bound identity of this compiler cohort.
    // A changed profile cannot be authorized by editing both its bytes and the package manifest.
    internal static MethodBindingCatalog Load(string directory)
    {
        try
        {
            return ValidatePackage(directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or
            InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw CatalogValidator.Invalid("Cannot validate the package catalogue: " + e.Message);
        }
    }

    private static MethodBindingCatalog ValidatePackage(string directory)
    {
        var sourceBytes = Resource("SourceCatalog");
        var sourceHash = Hash(sourceBytes);
        if (sourceHash != ExpansionCatalog.Hash)
            throw CatalogValidator.Invalid("The closed dialect dispatch table belongs to a different source catalogue.");
        using var source = JsonDocument.Parse(sourceBytes);
        var manifestBytes = File.ReadAllBytes(Path.Combine(directory, "catalog.json"));
        using var manifest = JsonDocument.Parse(manifestBytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var sourceRoot = source.RootElement;
        var root = manifest.RootElement;
        CatalogValidator.Keys(root, "FormatVersion", "Kind", "ContractVersion", "RulesVersion", "Upstream", "SourceCatalogHash", "Files");
        if (root.GetProperty("Kind").GetString() != "package" ||
            root.GetProperty("SourceCatalogHash").GetString() != sourceHash ||
            new[] { "FormatVersion", "ContractVersion", "RulesVersion", "Upstream" }
                .Any(k => root.GetProperty(k).GetRawText() != sourceRoot.GetProperty(k).GetRawText()))
            throw CatalogValidator.Invalid("Wrong package or source catalogue cohort.");
        var expected = sourceRoot.GetProperty("Files").EnumerateArray().ToDictionary(
            f => f.GetProperty("Path").GetString()!, f => f.GetProperty("Sha256").GetString()!, StringComparer.Ordinal);
        var bindingBytes = Resource("MethodBindings");
        expected.Add("method-bindings.json", Hash(bindingBytes));
        var families = new List<(string Family, byte[] Bytes)>();
        foreach (var path in expected.Keys.Order(StringComparer.Ordinal))
        {
            var bytes = File.ReadAllBytes(Path.Combine(directory, path));
            if (Hash(bytes) != expected[path])
                throw CatalogValidator.Invalid($"Content differs from the compiled-in catalogue: '{path}'.");
            if (path.StartsWith("operations/", StringComparison.Ordinal))
                families.Add((Path.GetFileNameWithoutExtension(path), bytes));
        }
        var coverage = CoverageManifest.Write(families);
        expected.Add("coverage-manifest.json", Hash(coverage));
        if (!coverage.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(directory, "coverage-manifest.json"))))
            throw CatalogValidator.Invalid("Coverage manifest differs from the source signature ledger.");

        var files = expected.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new { Path = p.Key, Sha256 = p.Value }).ToArray();
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            FormatVersion = 1, Kind = "package", ContractVersion = "0.4.0", RulesVersion = "0.3.0",
            Upstream = sourceRoot.GetProperty("Upstream"), SourceCatalogHash = sourceHash, Files = files
        }, new JsonSerializerOptions { WriteIndented = true, NewLine = "\n" });
        if (manifestBytes.Length != canonical.Length + 1 || manifestBytes[^1] != '\n' ||
            !canonical.AsSpan().SequenceEqual(manifestBytes.AsSpan(0, canonical.Length)))
            throw CatalogValidator.Invalid("The package manifest is incomplete, unrecognized, or noncanonical.");

        var actual = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(directory, p).Replace(Path.DirectorySeparatorChar, '/'));
        if (!actual.ToHashSet(StringComparer.Ordinal).SetEquals(expected.Keys.Append("catalog.json")))
            throw CatalogValidator.Invalid("Unexpected package catalogue files.");
        return MethodBindingCatalog.Core;
    }
}
