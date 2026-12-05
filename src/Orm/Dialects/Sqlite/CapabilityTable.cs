using System.Globalization;

namespace Korda.Orm;

internal static class SqliteCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.Sqlite) throw Setting(profile, "family", "Sqlite", "Profile.Family");
        try { return ExpansionCatalog.Describe(profile); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "profile.settings")
        {
            if (MismatchedSetting(profile) is { } mismatch) throw mismatch;
            throw;
        }
    }

    private static KordaOrmException? MismatchedSetting(SqlProfile profile)
    {
        if (profile.Placeholders != PlaceholderStyle.Named) return Setting(profile, "placeholders", "Named", "Profile.Placeholders");
        Version min = Normalize(profile.MinimumVersion), max = Normalize(profile.MaximumExclusive);
        if (min < new Version(3, 45, 0, 0) || min.Major >= 4)
            return Setting(profile, "version", "[3.45,4.0)", "Profile.MinimumVersion");
        if (max > new Version(4, 0, 0, 0) || min >= max)
            return Setting(profile, "version", "[3.45,4.0)", "Profile.MaximumExclusive");
        foreach (var (key, expected) in SqliteProfile.RequiredSettings)
            if (profile.Settings.GetValueOrDefault(key) != expected)
                return Setting(profile, key, expected);
        if (!int.TryParse(profile.Settings.GetValueOrDefault("max_parameters"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int maximum) || maximum is < 1 or > SqliteProfile.ParameterLimit)
            return Setting(profile, "max_parameters", "1..32766");
        return null;
    }

    internal static KordaOrmException Setting(SqlProfile? profile, string name, string required, string? path = null) =>
        new("KORM-DIALECT-003", name, $"Profile setting '{name}' must be '{required}'.") { Profile = profile, ExpressionPath = path ?? "Profile.Settings." + name };

    internal static KordaOrmException Unsupported(SqlProfile profile, string operation, string feature, string path) =>
        new("KORM-DIALECT-001", operation, $"Feature '{feature}' is not supported by profile '{profile.Family}'.")
            { Profile = profile, ExpressionPath = path };

    private static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
}
