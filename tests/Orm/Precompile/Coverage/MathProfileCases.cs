using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Compiler.Inputs;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Schema;

internal static class MathProfileCases
{
    private const string MathOption = "sqlite.enable_math_functions";

    internal static ImmutableArray<ProfileCandidate> Profiles(bool withMath)
    {
        var sqlite = SqliteProfile.Create();
        if (withMath) sqlite = sqlite with { Settings = sqlite.Settings.Add(MathOption, "1") };
        return [new("pg", PostgreSqlProfile.Create(), "corpus"), new("lite", sqlite, "corpus"),
            new("my", MySqlProfile.Create(0), "corpus"), new("ma", MariaDbProfile.Create(0), "corpus")];
    }

    internal static void WriteConfiguration(string path)
    {
        WriteConfiguration(path, Profiles(true), MathOption);
    }

    internal static void WriteConfiguration(string path, ImmutableArray<ProfileCandidate> profiles, string invalidSetting)
    {
        var file = new
        {
            formatVersion = 1,
            defaultProfiles = profiles.Select(p => p.Name),
            profiles = profiles.Select(p => new { name = p.Name, family = p.Profile.Family.ToString(),
                minimumVersion = p.Profile.MinimumVersion.ToString(), maximumExclusive = p.Profile.MaximumExclusive.ToString(),
                placeholders = p.Profile.Placeholders.ToString(), settings = p.Profile.Settings })
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(file);
        File.WriteAllBytes(path, bytes);
        var read = ProfilesConfigurationReader.Read(new(path, Path.GetFileName(path), true, true,
            Convert.ToHexStringLower(SHA256.HashData(bytes))))!;
        if (profiles.Any(p => read.Profiles.Single(row => row.Name == p.Name).Profile != p.Profile))
            throw new InvalidDataException("The consumer configuration lost a profile setting.");
        foreach (var candidate in profiles)
        {
            var profile = candidate.Profile;
            SchemaProfile Facts(SqlProfile p) => new(candidate.Name, p.Family.ToString(), p.MinimumVersion.ToString(),
                [.. p.Settings.Select(pair => new SchemaSetting(pair.Key, pair.Value))]);
            if (ProfileResolver.Infer(Facts(profile)) != profile)
                throw new InvalidDataException("The schema omitted the configured scalar profile.");
            var invalid = profile with { Settings = profile.Settings.SetItem(invalidSetting, "invalid") };
            if (ProfileResolver.Infer(Facts(invalid)) is not null)
                throw new InvalidDataException("An invalid capability was accepted during schema inference.");
            try
            {
                ProfilesConfigurationReader.Bind(new(candidate.Name, invalid.Family.ToString(), invalid.MinimumVersion.ToString(),
                    invalid.MaximumExclusive.ToString(), invalid.Placeholders.ToString(), invalid.Settings, path));
            }
            catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC006", StringComparison.Ordinal))
            {
                continue;
            }
            throw new InvalidDataException("The explicit profile accepted an invalid capability.");
        }
    }
}
