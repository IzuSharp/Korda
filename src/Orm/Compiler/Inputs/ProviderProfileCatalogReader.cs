using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;

namespace Korda.Orm.Compiler.Inputs;

internal static class ProviderProfileCatalogReader
{
    internal static ImmutableArray<ProfileCandidate> Read(string catalogDirectory, CompilerRequest request)
    {
        var candidates = ImmutableArray.CreateBuilder<ProfileCandidate>();
        var families = new HashSet<string>(StringComparer.Ordinal);
        foreach (var asset in request.Generators.AdditionalFiles)
        {
            if (!asset.Metadata.TryGetValue("KordaOrmProviderFamily", out var family)) continue;
            string fileName = family switch
            {
                nameof(DatabaseFamily.PostgreSql) => "postgresql-18",
                nameof(DatabaseFamily.Sqlite) => "sqlite-3.45",
                nameof(DatabaseFamily.MySql) => "mysql-8.4",
                nameof(DatabaseFamily.MariaDb) => "mariadb-11.8",
                _ => throw Invalid()
            };
            if (Path.GetFullPath(asset.File.FullPath) != Path.Combine(catalogDirectory, "profiles", fileName + ".json") ||
                asset.Metadata.GetValueOrDefault("KordaOrmCatalogSha256") != asset.File.Sha256 ||
                asset.Metadata.GetValueOrDefault("KordaOrmCohort") != request.ContractVersion ||
                !families.Add(family)) throw Invalid();
            using var json = JsonDocument.Parse(CompilationInputLoader.Read(asset.File));
            var domain = json.RootElement.GetProperty("ProfileDomain");
            if (domain.GetProperty("Family").GetString() != family) throw Invalid();
            var settings = domain.GetProperty("RequiredSettings");
            var profiles = family switch
            {
                nameof(DatabaseFamily.PostgreSql) => [PostgreSqlProfile.Create()],
                nameof(DatabaseFamily.Sqlite) => [SqliteProfile.Create()],
                _ => settings.GetProperty("lower_case_table_names").EnumerateArray().Select(setting =>
                {
                    var number = int.Parse(setting.GetString()!, CultureInfo.InvariantCulture);
                    return family == nameof(DatabaseFamily.MySql) ? MySqlProfile.Create(number) : MariaDbProfile.Create(number);
                }).ToArray()
            };
            foreach (var profile in profiles)
            {
                if (profile.Placeholders.ToString() != domain.GetProperty("Placeholders").GetString() ||
                    !VersionMatches(profile.MinimumVersion, domain.GetProperty("MinimumVersion").GetString()!) ||
                    !VersionMatches(profile.MaximumExclusive, domain.GetProperty("MaximumExclusive").GetString()!))
                    throw Invalid();
                foreach (var (key, actual) in profile.Settings)
                {
                    var expected = settings.GetProperty(key);
                    if (expected.ValueKind == JsonValueKind.Array
                        ? !expected.EnumerateArray().Any(e => e.GetString() == actual)
                        : expected.GetString() != actual) throw Invalid();
                }
                if (settings.EnumerateObject().Count() != profile.Settings.Count) throw Invalid();
                string name = profiles.Length > 1 ? fileName + "-" + profile.Settings["lower_case_table_names"] : fileName;
                candidates.Add(new(name, profile, "catalog:" + asset.File.Sha256, Opportunistic: true));
            }
        }
        return candidates.ToImmutable();
    }

    private static bool VersionMatches(Version actual, string text)
    {
        var expected = Version.Parse(text);
        return actual.Major == expected.Major && actual.Minor == expected.Minor &&
            Math.Max(0, actual.Build) == Math.Max(0, expected.Build) && Math.Max(0, actual.Revision) == Math.Max(0, expected.Revision);
    }

    private static InvalidDataException Invalid() => new("ORMPC001: incompatible private profile catalogue declaration.");
}
