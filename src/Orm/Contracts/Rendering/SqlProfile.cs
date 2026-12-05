using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The database family that interprets a SQL statement.</summary>
public enum DatabaseFamily
{
    /// <summary>PostgreSQL.</summary>
    PostgreSql,
    /// <summary>SQLite.</summary>
    Sqlite,
    /// <summary>MySQL.</summary>
    MySql,
    /// <summary>MariaDB.</summary>
    MariaDb
}

/// <summary>Identifies the form of parameter placeholders in emitted SQL.</summary>
public enum PlaceholderStyle
{
    /// <summary>Parameters are identified by position.</summary>
    Numbered,
    /// <summary>Parameters are identified by name.</summary>
    Named
}

/// <summary>Describes the supported server interval and all settings used to render SQL.</summary>
public sealed record SqlProfile(DatabaseFamily Family, Version MinimumVersion,
    Version MaximumExclusive, PlaceholderStyle Placeholders, ImmutableDictionary<string, string> Settings)
{
    /// <summary>Ordinal, case-sensitive pairs that participate in profile identity.</summary>
    public ImmutableDictionary<string, string> Settings
    {
        get;
        init => field = value.WithComparers(StringComparer.Ordinal, StringComparer.Ordinal);
    } = Settings.WithComparers(StringComparer.Ordinal, StringComparer.Ordinal);

    internal IDialectRules? Rules { get; init; }

    internal const string PostgreSqlTimeZone = "TimeZone";
    internal const string SqliteMathFunctions = "sqlite.enable_math_functions";

    internal bool AcceptsAdditionalSetting(string key, string value) =>
        Family == DatabaseFamily.PostgreSql && key switch
        {
            PostgreSqlTimeZone => value == "UTC",
            PostgreSqlIdentifierSettings.Length => PostgreSqlIdentifierSettings.ValidLength(value),
            PostgreSqlIdentifierSettings.Encoding => PostgreSqlIdentifierSettings.ValidEncoding(value),
            _ => false
        } ||
        Family == DatabaseFamily.Sqlite && key == SqliteMathFunctions && value is "0" or "1" ||
        (Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb) && key switch
        {
            "block_encryption_mode" => value == "aes-128-ecb",
            "have_compress" => value is "YES" or "NO",
            "old_passwords" => Family == DatabaseFamily.MariaDb && value is "0" or "1",
            "group_concat_max_len" => Family == DatabaseFamily.MariaDb &&
                ulong.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var length) &&
                length >= 4 && value == length.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => false
        } || RoutineProfileSettings.IsSetting(key, value) ||
        Family == DatabaseFamily.PostgreSql && RoutineProfileSettings.IsTableSetting(key, value);

    /// <summary>Compares the complete immutable metadata, including every setting.</summary>
    public bool Equals(SqlProfile? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null || Family != other.Family || MinimumVersion != other.MinimumVersion ||
            MaximumExclusive != other.MaximumExclusive || Placeholders != other.Placeholders ||
            Settings.Count != other.Settings.Count) return false;
        foreach (var (key, value) in Settings)
        {
            if (!other.Settings.TryGetValue(key, out var found) || value != found) return false;
        }
        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Family);
        hash.Add(MinimumVersion);
        hash.Add(MaximumExclusive);
        hash.Add(Placeholders);
        foreach (var key in Settings.Keys.Order(StringComparer.Ordinal))
        {
            hash.Add(key, StringComparer.Ordinal);
            hash.Add(Settings[key], StringComparer.Ordinal);
        }
        return hash.ToHashCode();
    }
}
