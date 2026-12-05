using System.Data;
using System.Globalization;
using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

internal sealed record ServerProfile(SqlProfile Profile, Version ServerVersion, ulong GroupConcatLimit)
{
    internal static void RequireFamily(DatabaseFamily family)
    {
        if (family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb))
            throw Diagnostics.Argument("KORM-EXEC-001", nameof(family), "Choose the MySQL or MariaDB server family.");
    }

    internal static void ValidateClient(MySqlConnection connection)
    {
        var settings = new MySqlConnectionStringBuilder(connection.ConnectionString);
        if (settings.TreatTinyAsBoolean || settings.GuidFormat != MySqlGuidFormat.None ||
            settings.DateTimeKind != MySqlDateTimeKind.Unspecified || settings.AllowZeroDateTime ||
            settings.ConvertZeroDateTime || settings.IgnoreCommandTransaction || !settings.NoBackslashEscapes)
            throw OrmSession.Incompatible();
    }

    internal static void ValidateProfile(SqlProfile profile)
    {
        RequireFamily(profile.Family);
        if (profile.Settings.Any(p => p.Key.StartsWith(RoutineProfileSettings.Prefix, StringComparison.Ordinal) &&
            !RoutineProfileSettings.IsSetting(p.Key, p.Value))) throw OrmSession.Incompatible();
        if (!int.TryParse(profile.Settings.GetValueOrDefault("lower_case_table_names"),
                NumberStyles.None, CultureInfo.InvariantCulture, out var casing) || casing is < 0 or > 2)
            throw OrmSession.Incompatible();
        var expected = Create(profile.Family, casing);
        if (profile.MinimumVersion != expected.MinimumVersion || profile.MaximumExclusive != expected.MaximumExclusive ||
            profile.Placeholders != expected.Placeholders ||
            expected.Settings.Any(pair => profile.Settings.GetValueOrDefault(pair.Key) != pair.Value))
            throw OrmSession.Incompatible();
    }

    internal static async Task<ServerProfile> ReadAsync(MySqlConnection connection, DatabaseFamily family,
        MySqlTransaction? transaction, CommandOptions? options, CancellationToken cancellationToken, bool requireIdle = false)
    {
        RequireFamily(family);
        cancellationToken.ThrowIfCancellationRequested();
        if (connection.State != ConnectionState.Open || transaction is not null && transaction.Connection != connection)
            throw OrmSession.Incompatible();
        ValidateClient(connection);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (options?.TimeoutSeconds is int timeout) command.CommandTimeout = timeout;
        command.CommandText = """
            SELECT VERSION(), @@version_comment, @@session.sql_mode, @@session.character_set_connection,
                   @@lower_case_table_names, @@session.time_zone, @@session.group_concat_max_len,
                   @@have_compress, @@session.block_encryption_mode /*M! , @@session.old_passwords, @@session.in_transaction */
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) throw OrmSession.Incompatible();
        var versionText = reader.GetString(0);
        var comment = reader.GetString(1);
        bool maria = family == DatabaseFamily.MariaDb;
        if (maria != (versionText.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) ||
            comment.Contains("MariaDB", StringComparison.OrdinalIgnoreCase)) ||
            !maria && !comment.Contains("MySQL", StringComparison.OrdinalIgnoreCase))
            throw OrmSession.Incompatible();
        if (maria && requireIdle && reader.GetInt32(10) != 0) throw OrmSession.Incompatible();
        if (maria && versionText.StartsWith("5.5.5-", StringComparison.Ordinal)) versionText = versionText[6..];
        var version = versionText.AsSpan();
        int suffix = version.IndexOf('-');
        if (!Version.TryParse(suffix < 0 ? version : version[..suffix], out var parsed)) throw OrmSession.Incompatible();
        int casing = reader.GetInt32(4);
        if (casing is < 0 or > 2) throw OrmSession.Incompatible();
        var profile = Create(family, casing);
        var modes = reader.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (parsed < profile.MinimumVersion || parsed >= profile.MaximumExclusive ||
            !modes.IsSupersetOf(["NO_BACKSLASH_ESCAPES", "ONLY_FULL_GROUP_BY", "STRICT_TRANS_TABLES"]) ||
            modes.Contains("HIGH_NOT_PRECEDENCE") || maria && modes.Overlaps(["ORACLE", "SIMULTANEOUS_ASSIGNMENT", "EMPTY_STRING_IS_NULL"]) ||
            !reader.GetString(3).Equals("utf8mb4", StringComparison.OrdinalIgnoreCase) || reader.GetString(5) != "+00:00")
            throw OrmSession.Incompatible();
        ulong limit = reader.GetUInt64(6);
        var observed = profile.Settings.Add("have_compress",reader.GetString(7))
            .Add("block_encryption_mode",reader.GetString(8));
        if (maria) observed = observed.Add("group_concat_max_len",limit.ToString(CultureInfo.InvariantCulture))
            .Add("old_passwords",reader.GetInt32(9).ToString(CultureInfo.InvariantCulture));
        profile = profile with { Settings = observed };
        return new(profile, parsed, limit);
    }

    private static SqlProfile Create(DatabaseFamily family, int casing) =>
        family == DatabaseFamily.MySql ? MySqlProfile.Create(casing) : MariaDbProfile.Create(casing);
}
