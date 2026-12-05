using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Creates the disconnected PostgreSQL 18 SQL rendering profile.</summary>
public static class PostgreSqlProfile
{
    internal static readonly ImmutableDictionary<string, string> RequiredSettings =
        ImmutableDictionary<string, string>.Empty
            .Add("rules_version", ExpansionCatalog.RulesVersion)
            .Add("max_parameters", "65535")
            .Add("standard_conforming_strings", "on");

    /// <summary>Uses PostgreSQL 18.x grammar, standard-conforming strings and positional parameters.</summary>
    public static SqlProfile Create() => new(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0),
        PlaceholderStyle.Numbered, RequiredSettings) { Rules = PostgreSqlWriter.Instance };
}
