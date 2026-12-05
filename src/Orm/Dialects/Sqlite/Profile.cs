using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

/// <summary>The driver-free SQLite SQL profile for SQLite 3.45 through the 3.x series.</summary>
public static class SqliteProfile
{
    internal const int ParameterLimit = 32766;
    private static readonly SqliteWriter Rules = new();
    internal static readonly ImmutableDictionary<string, string> RequiredSettings =
        ImmutableDictionary<string, string>.Empty
            .Add("rules_version", ExpansionCatalog.RulesVersion)
            .Add("double_quoted_string_literals", "disallowed")
            .Add("json", "required").Add("returning", "required");

    /// <summary>Creates the baseline profile without optional engine extensions.</summary>
    public static SqlProfile Create() => Create(ParameterLimit);

    /// <summary>Creates a profile constrained by the connection's observed host-parameter limit.</summary>
    public static SqlProfile Create(int maximumParameters)
    {
        if (maximumParameters < 1)
            throw SqliteCapabilityTable.Setting(null, "max_parameters", "positive");
        var settings = RequiredSettings.Add("max_parameters",
            Math.Min(ParameterLimit, maximumParameters).ToString(CultureInfo.InvariantCulture));
        return new(DatabaseFamily.Sqlite, new(3, 45), new(4, 0), PlaceholderStyle.Named, settings) { Rules = Rules };
    }
}
