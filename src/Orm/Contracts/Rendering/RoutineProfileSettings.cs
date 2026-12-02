namespace Korda.Orm;

internal static class RoutineProfileSettings
{
    internal const string Prefix = "korda.routine.v1.";

    private static bool HasDigest(string key) =>
        key.StartsWith(Prefix, StringComparison.Ordinal) && key.Length == Prefix.Length + 64 &&
        !key.AsSpan(Prefix.Length).ContainsAnyExcept("0123456789abcdef");

    internal static bool IsSetting(string key, string value) => HasDigest(key) && value is "scalar" or "aggregate" or "aggregate-distinct";

    internal static bool IsTableSetting(string key, string value) => HasDigest(key) && value == "table";

    // Preserve the canonical dialect rules and validate each optional setting against its family.
    internal static SqlProfile? ForProvider(SqlProfile baseline, SqlProfile? requested)
    {
        if (requested is null || baseline.Family != requested.Family || baseline.Placeholders != requested.Placeholders ||
            baseline.MinimumVersion != requested.MinimumVersion || baseline.MaximumExclusive != requested.MaximumExclusive ||
            baseline.Settings.Any(p => !requested.Settings.TryGetValue(p.Key, out var value) || value != p.Value) ||
            requested.Settings.Any(p => !baseline.Settings.ContainsKey(p.Key) && !baseline.AcceptsAdditionalSetting(p.Key, p.Value)))
            return null;
        return baseline with { Settings = requested.Settings };
    }
}
