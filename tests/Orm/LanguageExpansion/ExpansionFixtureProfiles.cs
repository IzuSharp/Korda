using System.Collections.Immutable;
using Korda.Orm;

internal static class ExpansionFixtureProfiles
{
    internal static SqlProfile For(DatabaseFamily family)
    {
        var settings = new Dictionary<string, string> { ["rules_version"] = "0.3.0", ["max_parameters"] = "65535" };
        if (family == DatabaseFamily.PostgreSql) settings["standard_conforming_strings"] = "on";
        if (family == DatabaseFamily.Sqlite)
        {
            settings["max_parameters"] = "32766";
            settings["json"] = "required";
            settings["returning"] = "required";
            settings["double_quoted_string_literals"] = "disallowed";
        }
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            settings["command_transport"] = "mysqlconnector.text";
            settings["character_set_connection"] = "utf8mb4";
            settings["time_zone"] = "+00:00";
            settings["lower_case_table_names"] = "0";
            foreach (var name in new[] {"NO_BACKSLASH_ESCAPES", "ONLY_FULL_GROUP_BY", "STRICT_TRANS_TABLES"}) settings[name] = "on";
            settings["HIGH_NOT_PRECEDENCE"] = "off";
            if (family == DatabaseFamily.MariaDb)
                foreach (var name in new[] {"EMPTY_STRING_IS_NULL", "SIMULTANEOUS_ASSIGNMENT", "ORACLE"}) settings[name] = "off";
        }
        var (min,max) = family switch
        {
            DatabaseFamily.Sqlite => (new Version(3,45), new Version(4,0)),
            DatabaseFamily.MariaDb => (new Version(11,8), new Version(11,9)),
            DatabaseFamily.MySql => (new Version(8,4), new Version(8,5)),
            DatabaseFamily.PostgreSql => (new Version(18,0), new Version(19,0)),
            _ => throw new ArgumentOutOfRangeException(nameof(family))
        };
        return new(family, min, max, family == DatabaseFamily.PostgreSql ? PlaceholderStyle.Numbered : PlaceholderStyle.Named,
            settings.ToImmutableDictionary());
    }
}
