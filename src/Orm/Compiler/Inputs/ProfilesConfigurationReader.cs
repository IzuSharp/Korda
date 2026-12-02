using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;

namespace Korda.Orm.Compiler.Inputs;

internal sealed record ConfiguredProfiles(ImmutableArray<ProfileCandidate> Profiles, ImmutableArray<string> DefaultProfiles);

internal static class ProfilesConfigurationReader
{
    private sealed record Configuration(int FormatVersion, string[] DefaultProfiles, Entry[] Profiles);
    private sealed record Entry(string Name, string Family, string MinimumVersion, string MaximumExclusive,
        string Placeholders, ImmutableDictionary<string, string> Settings);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, AllowDuplicateProperties = false,
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static ConfiguredProfiles? Read(ProfileFileInput input)
    {
        if (!File.Exists(input.FullPath))
        {
            if (input.Exists) throw new InvalidDataException("ORMPC018: profile file changed after capture.");
            if (input.ExplicitlyConfigured) throw Invalid();
            return null;
        }
        var bytes = File.ReadAllBytes(input.FullPath);
        if (!input.Exists || Convert.ToHexStringLower(SHA256.HashData(bytes)) != input.Sha256)
            throw new InvalidDataException("ORMPC018: profile file changed after capture.");
        try
        {
            var json = new UTF8Encoding(false, true).GetString(bytes);
            var declaration = JsonSerializer.Deserialize<Configuration>(json, Options);
            if (declaration?.FormatVersion != 1) throw Invalid();
            var candidates = ImmutableArray.CreateBuilder<ProfileCandidate>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in declaration.Profiles)
            {
                if (entry is null || !names.Add(entry.Name)) throw Invalid();
                candidates.Add(Bind(new ProfileInput(entry.Name, entry.Family, entry.MinimumVersion, entry.MaximumExclusive,
                    entry.Placeholders, entry.Settings, input.LogicalPath)));
            }
            var defaults = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in declaration.DefaultProfiles)
                if (!names.Contains(name) || !defaults.Add(name)) throw Invalid();
            return new(candidates.ToImmutable(), [.. declaration.DefaultProfiles]);
        }
        catch (Exception e) when (e is JsonException or DecoderFallbackException or KordaOrmException)
        {
            throw Invalid();
        }
    }

    internal static ProfileCandidate Bind(ProfileInput entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.Provenance) ||
            !Version.TryParse(entry.MinimumVersion, out var minimum) ||
            !Version.TryParse(entry.MaximumExclusive, out var maximum) || minimum >= maximum)
            throw Invalid();
        var baseline = entry.Family switch
        {
            nameof(DatabaseFamily.PostgreSql) => PostgreSqlProfile.Create(),
            nameof(DatabaseFamily.Sqlite) => SqliteProfile.Create(),
            nameof(DatabaseFamily.MySql) => MySqlProfile.Create(0),
            nameof(DatabaseFamily.MariaDb) => MariaDbProfile.Create(0),
            _ => throw Invalid()
        };
        if (entry.Placeholders != baseline.Placeholders.ToString() ||
            baseline.Settings.Keys.Any(key => !entry.Settings.ContainsKey(key)) ||
            entry.Settings.Any(pair => !baseline.Settings.ContainsKey(pair.Key) && !baseline.AcceptsAdditionalSetting(pair.Key, pair.Value)) ||
            entry.Settings.Values.Any(string.IsNullOrEmpty))
            throw Invalid();
        var profile = baseline with { MinimumVersion = minimum, MaximumExclusive = maximum, Settings = entry.Settings };
        try { profile.Rules!.DescribeCapabilities(profile); }
        catch (KordaOrmException) { throw Invalid(); }
        return new(entry.Name, profile, entry.Provenance);
    }

    private static InvalidDataException Invalid() => new("ORMPC006: Invalid version-1 profile configuration.");
}
