using System.Globalization;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using SQLitePCL;

internal static partial class Program
{
    private static async Task ProfileChecks(OrmSession owned, SqliteConnection borrowed)
    {
        string version = owned.QuerySingle<string>("SELECT sqlite_version()");
        string source = owned.QuerySingle<string>("SELECT sqlite_source_id()");
        Check(version == raw.sqlite3_libversion().utf8_to_string());
        Check(source == raw.sqlite3_sourceid().utf8_to_string());
        Check(Version.Parse(version) >= new Version(3, 45) && Version.Parse(version) < new Version(4, 0));
        Check(source.Length >= 60 && DateTime.TryParseExact(source[..19], "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
        try { owned.QuerySingle<string>("SELECT \"missing_column\""); throw new Exception("Unexpected DQS string literal."); }
        catch (SqliteException error) when (error.SqliteErrorCode == 1 && error.Message.Contains("missing_column", StringComparison.Ordinal)) { }
        try
        {
            owned.Execute("CREATE TABLE bad_check (amount INTEGER CHECK (amount <> \"missing_column\"))");
            throw new Exception("A missing quoted identifier was treated as a string inside a DDL expression.");
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 1 && error.Message.Contains("missing_column", StringComparison.Ordinal)) { }

        var handle = borrowed.Handle!;
        int[] flags = [raw.SQLITE_DBCONFIG_DQS_DDL, raw.SQLITE_DBCONFIG_DQS_DML];
        foreach (int flag in flags) Check(raw.sqlite3_db_config(handle, flag, 0, out _) == raw.SQLITE_OK);
        foreach (int flag in flags)
        {
            Check(raw.sqlite3_db_config(handle, flag, 1, out _) == raw.SQLITE_OK);
            try { await using var invalid = await SqliteSession.BorrowAsync(borrowed); throw new Exception("DQS was admitted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }
            foreach (int peer in flags)
            {
                Check(raw.sqlite3_db_config(handle, peer, -1, out int current) == raw.SQLITE_OK);
                Check(current == (peer == flag ? 1 : 0));
            }
            Check(raw.sqlite3_db_config(handle, flag, 0, out _) == raw.SQLITE_OK);
        }

        int previous = raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, 3);
        try
        {
            await using var limited = await SqliteSession.BorrowAsync(borrowed);
            Check(limited.Command("SELECT 1").Profile.Settings["max_parameters"] == "3");
            Check(raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, -1) == 3);
        }
        finally { raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, previous); }
    }
}
