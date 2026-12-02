using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Korda.Orm.Sqlite;

internal static class ServerProfile
{
    internal static SqlProfile Verify(SqliteConnection connection, SqliteTransaction? transaction, bool configure, string? mathSetting, CancellationToken token)
    {
        var handle = connection.Handle ?? throw OrmSession.Incompatible();
        foreach (int flag in new[] { raw.SQLITE_DBCONFIG_DQS_DML, raw.SQLITE_DBCONFIG_DQS_DDL })
            if (raw.sqlite3_db_config(handle, flag, configure ? 0 : -1, out int current) != raw.SQLITE_OK || current != 0)
                throw OrmSession.Incompatible();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT sqlite_version(),sqlite_source_id(),json_valid('null'),json_array(); PRAGMA compile_options;";
        using var reader = command.ExecuteReader();
        if (!reader.Read() || !Version.TryParse(reader.GetString(0), out var version) ||
            version < new Version(3,45) || version >= new Version(4,0) || reader.GetString(1).Length == 0 ||
            reader.GetInt32(2) != 1 || reader.GetString(3) != "[]" || !reader.NextResult())
            throw OrmSession.Incompatible();
        bool mathFunctions = false;
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            var option = reader.GetString(0);
            if (option == "OMIT_JSON") throw OrmSession.Incompatible();
            if (option == "ENABLE_MATH_FUNCTIONS") mathFunctions = true;
        }
        int limit = raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, -1);
        if (limit < 1) throw OrmSession.Incompatible();
        var profile = SqliteProfile.Create(limit);
        if (mathSetting is null) return profile;
        if (mathSetting != "0" && !(mathSetting == "1" && mathFunctions)) throw OrmSession.Incompatible();
        return profile with { Settings = profile.Settings.Add(SqlProfile.SqliteMathFunctions, mathSetting) };
    }
}
