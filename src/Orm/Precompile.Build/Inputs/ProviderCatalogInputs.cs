using System.Collections.Immutable;
using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

internal static class ProviderCatalogInputs
{
    internal static ImmutableArray<AdditionalFileInput> Capture(RequestFiles files, ITaskItem[] additional, ITaskItem[] catalogs)
    {
        var result = ImmutableArray.CreateBuilder<AdditionalFileInput>();
        foreach (var item in additional)
        {
            var metadata = RequestFiles.Metadata(item);
            if (metadata.ContainsKey("KordaOrmProviderFamily"))
                throw Invalid("A provider catalogue must come from a KordaOrmProviderCatalog item.");
            result.Add(new(files.Item(item), metadata));
        }

        var byFamily = new Dictionary<string, ContentFile>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in catalogs)
        {
            var family = item.GetMetadata("KordaOrmProviderFamily");
            var cohort = item.GetMetadata("KordaOrmCohort");
            var expected = item.GetMetadata("KordaOrmCatalogSha256");
            if (cohort != "0.4.0" || family is not ("PostgreSql" or "Sqlite" or "MySql" or "MariaDb") ||
                !CompilerProtocol.IsDigest(expected))
                throw Invalid("The provider catalogue metadata does not identify an exact supported cohort.");
            var file = files.File(item.GetMetadata("FullPath"));
            if (!string.Equals(file.Sha256, expected, StringComparison.Ordinal))
                throw Invalid("The provider catalogue hash differs from its declared package asset.");
            if (byFamily.TryGetValue(family, out var previous))
            {
                if (previous != file) throw Invalid("Multiple provider catalogue assets claim " + family + ".");
                continue;
            }
            if (!paths.Add(file.FullPath)) throw Invalid("A provider catalogue has conflicting family declarations.");
            byFamily.Add(family, file);
        }

        foreach (var (family, file) in byFamily.OrderBy(p => p.Key, StringComparer.Ordinal))
            result.Add(new(file, ImmutableDictionary<string, string>.Empty.Add("KordaOrmProviderFamily", family)
                .Add("KordaOrmCohort", "0.4.0").Add("KordaOrmCatalogSha256", file.Sha256)));
        return result.ToImmutable();
    }

    private static ProtocolException Invalid(string message) => new("ORMPC001", message);
}
