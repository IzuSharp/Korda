using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Korda.Orm.Sqlite;

internal static class ServerProfile
{
    internal static SqlProfile Verify(SqliteConnection connection, SqliteTransaction? transaction, bool configure, CancellationToken token)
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
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            if (reader.GetString(0) == "OMIT_JSON") throw OrmSession.Incompatible();
        }
        int limit = raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, -1);
        if (limit < 1) throw OrmSession.Incompatible();
        return SqliteProfile.Create(limit);
    }
}
