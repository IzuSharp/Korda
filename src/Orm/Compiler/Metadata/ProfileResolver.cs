using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Schema;

namespace Korda.Orm.Compiler.Metadata;

internal static partial class ProfileResolver
{
    // Each row has passed schema decoding, metadata identity and member-map verification.
    // With no site-specific selection, inference requires one content-equal profile across the inputs.
    internal static ImmutableArray<ProfileCandidate> FromSchemas(ImmutableArray<CompiledSchemaModel> schemas)
    {
        SqlProfile? common = null;
        foreach (var schema in schemas)
        {
            var candidate = Infer(schema.Snapshot.Profile);
            if (candidate is null || common is not null && candidate != common) return [];
            common = candidate;
        }
        if (common is null) return [];
        var origins = schemas.Select(s => s.Evidence.CanonicalHash).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        return [new(schemas[0].Snapshot.Profile.Id, common, "schema:" + string.Join(",", origins))];
    }

    internal static SqlProfile? Infer(SchemaProfile facts)
    {
        var version = ServerVersion().Match(facts.ServerVersion);
        if (!version.Success || !Version.TryParse(version.Groups["token"].Value, out var parsed)) return null;
        var observed = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
        var settings = facts.Settings.ToImmutableDictionary(s => s.Name, s => s.Value, StringComparer.Ordinal);
        SqlProfile? profile = facts.Family switch
        {
            nameof(DatabaseFamily.PostgreSql) => PostgreSqlProfile.Create(),
            nameof(DatabaseFamily.Sqlite) when Integer("max_parameters") is > 0 and var maximum => SqliteProfile.Create(maximum),
            nameof(DatabaseFamily.MySql) when Integer("lower_case_table_names") is >= 0 and <= 2 and var casing => MySqlProfile.Create(casing),
            nameof(DatabaseFamily.MariaDb) when Integer("lower_case_table_names") is >= 0 and <= 2 and var casing => MariaDbProfile.Create(casing),
            _ => null
        };
        if (profile is null || observed < profile.MinimumVersion || observed >= profile.MaximumExclusive ||
            profile.Settings.Any(p => settings.GetValueOrDefault(p.Key) != p.Value) ||
            settings.Any(pair => !profile.Settings.ContainsKey(pair.Key) && !DeclaredRoutineProfiles.IsSetting(pair.Key, pair.Value)))
            return null;
        return profile with { Settings = settings };

        int Integer(string key) => int.TryParse(settings.GetValueOrDefault(key), NumberStyles.None,
            CultureInfo.InvariantCulture, out var value) ? value : -1;
    }

    [GeneratedRegex(@"\A(?<token>[0-9]+\.[0-9]+(?:\.[0-9]+)?)(?:(?:[ \t]+|[-+])\S[^\r\n]*)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex ServerVersion();
}
