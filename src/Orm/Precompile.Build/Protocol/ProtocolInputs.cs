using System.Security.Cryptography;

namespace Korda.Orm.Precompile.Protocol;

internal static class ProtocolInputs
{
    internal static void Verify(CompilerRequest request)
    {
        foreach (var implementation in request.Implementations)
            if (implementation.ContractVersion != request.ContractVersion ||
                implementation.HostImplementation.Sha256 != implementation.ApplicationImplementation.Sha256)
                throw new ProtocolException("ORMPC001", "Incompatible pure implementation cohort.");

        VerifySourceProvenance(request.Sources);
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Files(request))
        {
            if (!Path.IsPathFullyQualified(file.FullPath) || !CompilerProtocol.IsDigest(file.Sha256) ||
                string.IsNullOrWhiteSpace(file.LogicalPath)) throw Stale();
            if (!seen.TryGetValue(file.FullPath, out var digest))
            {
                try
                {
                    using var stream = File.OpenRead(file.FullPath);
                    digest = Convert.ToHexStringLower(SHA256.HashData(stream));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw Stale();
                }
                seen.Add(file.FullPath, digest);
            }
            if (digest != file.Sha256) throw Stale();
        }

        var profiles = request.ProfilesFile;
        if (profiles.Exists != File.Exists(profiles.FullPath) || !profiles.Exists && profiles.Sha256 is not null)
            throw Stale();
        if (!profiles.Exists && profiles.ExplicitlyConfigured)
            throw new ProtocolException("ORMPC006", "The configured profiles file is missing.");
    }

    internal static void VerifySourceProvenance(IEnumerable<SourceInput> sources)
    {
        var logical = new Dictionary<string, string>(StringComparer.Ordinal);
        var physical = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            var file = source.File;
            if (logical.TryGetValue(file.LogicalPath, out var previous) && previous == file.FullPath)
                throw Stale();
            if (!logical.TryAdd(file.LogicalPath, file.FullPath) || !physical.Add(file.FullPath))
                throw new ProtocolException("ORMPC023", $"Conflicting source-map identity for '{file.LogicalPath}'.");
        }
    }

    private static ProtocolException Stale() => new("ORMPC018", "A compiler input is missing, changed or incorrectly identified.");

    internal static IEnumerable<ContentFile> Files(CompilerRequest request)
    {
        foreach (var source in request.Sources) yield return source.File;
        if (request.CSharp.SourceLink is { } link) yield return link;
        foreach (var reference in request.References)
        {
            yield return reference.File;
            if (reference.Implementation is { } implementation) yield return implementation;
        }
        foreach (var item in request.Implementations)
        {
            yield return item.HostImplementation;
            yield return item.ApplicationImplementation;
        }
        foreach (var config in request.Generators.AnalyzerConfigs) yield return config;
        foreach (var additional in request.Generators.AdditionalFiles) yield return additional.File;
        foreach (var schema in request.Generators.Schemas) yield return schema.Original.File;
        if (request.ProfilesFile is { Exists: true } profile)
            yield return new ContentFile(profile.FullPath, profile.LogicalPath, profile.Sha256 ?? throw Stale());
    }
}
