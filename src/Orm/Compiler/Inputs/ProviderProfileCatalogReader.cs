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
                string provenance = "catalog:" + asset.File.Sha256;
                candidates.Add(new(name, profile, provenance, Opportunistic: true));
                if (domain.TryGetProperty("DefaultSessionSettings", out var sessionSettings))
                    candidates.Add(new(name + "-default-session", WithSessionSettings(profile, sessionSettings),
                        provenance, Opportunistic: true));
            }
        }
        return candidates.ToImmutable();
    }

    private static SqlProfile WithSessionSettings(SqlProfile profile, JsonElement settings)
    {
        string[] expected = profile.Family switch
        {
            DatabaseFamily.MySql => ["block_encryption_mode", "have_compress"],
            DatabaseFamily.MariaDb => ["block_encryption_mode", "group_concat_max_len", "have_compress", "old_passwords"],
            _ => throw Invalid()
        };
        if (settings.ValueKind != JsonValueKind.Object || settings.EnumerateObject().Count() != expected.Length)
            throw Invalid();
        var measured = profile.Settings.ToBuilder();
        foreach (var name in expected)
        {
            if (!settings.TryGetProperty(name, out var entry) || entry.ValueKind != JsonValueKind.String ||
                entry.GetString() is not { } value || !profile.AcceptsAdditionalSetting(name, value))
                throw Invalid();
            measured.Add(name, value);
        }
        return profile with { Settings = measured.ToImmutable() };
    }

    private static bool VersionMatches(Version actual, string text)
    {
        var expected = Version.Parse(text);
        return actual.Major == expected.Major && actual.Minor == expected.Minor &&
            Math.Max(0, actual.Build) == Math.Max(0, expected.Build) && Math.Max(0, actual.Revision) == Math.Max(0, expected.Revision);
    }

    private static InvalidDataException Invalid() => new("ORMPC001: incompatible private profile catalogue declaration.");
}
