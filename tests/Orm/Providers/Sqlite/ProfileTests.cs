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
        var handle = borrowed.Handle!;
        var profile = SqliteProfile.Create(raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, -1));
        var text = ResultShape.Flat([new(0, "value", SqlTypes.Text.Descriptor)]);
        string ReadText(string sql) => SqlTemplates.Declare<string>(sql, profile, [], text).Bind(ParameterValues.Empty).Single(owned);
        string version = ReadText("SELECT sqlite_version() AS value");
        string source = ReadText("SELECT sqlite_source_id() AS value");
        Check(version == raw.sqlite3_libversion().utf8_to_string());
        Check(source == raw.sqlite3_sourceid().utf8_to_string());
        Check(Version.Parse(version) >= new Version(3, 45) && Version.Parse(version) < new Version(4, 0));
        Check(source.Length >= 60 && DateTime.TryParseExact(source[..19], "yyyy-MM-dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
        try { ReadText("SELECT \"missing_column\" AS value"); throw new Exception("Unexpected DQS string literal."); }
        catch (SqliteException error) when (error.SqliteErrorCode == 1 && error.Message.Contains("missing_column", StringComparison.Ordinal)) { }
        try
        {
            SqlTemplates.DeclareMutation("CREATE TABLE bad_check (amount INTEGER CHECK (amount <> \"missing_column\"))", profile, [])
                .Bind(ParameterValues.Empty).Execute(owned);
            throw new Exception("A missing quoted identifier was treated as a string inside a DDL expression.");
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 1 && error.Message.Contains("missing_column", StringComparison.Ordinal)) { }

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

        bool hasMath = raw.sqlite3_compileoption_used("ENABLE_MATH_FUNCTIONS") == 1;
        var enabled = profile with { Settings = profile.Settings.SetItem("sqlite.enable_math_functions", "1") };
        var mathServices = new SqliteServices(enabled, SqliteServices.DefaultCodecs);
        Throws("KORM-DIALECT-001", () => Sql.Select(Sql.Cosh(0D)).Single(owned));
        if (hasMath)
        {
            await using var explicitOwned = await SqliteSession.OpenAsync(borrowed.ConnectionString, null, default, true);
            await using var explicitBorrowed = await SqliteSession.BorrowAsync(borrowed, null, null, default, true);
            Check(Sql.Select(Sql.Cosh(0D)).Single(explicitOwned) == 1D);
            Check(Sql.Select(Sql.CoshNullable((double?)null)).Single(explicitBorrowed) is null);
            mathServices.ValidateConnection(borrowed, null);
        }
        else
        {
            try { await using var invalid = await SqliteSession.OpenAsync(borrowed.ConnectionString, null, default, true); throw new Exception("Missing math functions were admitted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }
            try { await using var invalid = await SqliteSession.BorrowAsync(borrowed, null, null, default, true); throw new Exception("Missing math functions were admitted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }
            Throws("KORM-EXEC-001", () => mathServices.ValidateConnection(borrowed, null));
        }

        int previous = raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, 3);
        try
        {
            await using var limited = await SqliteSession.BorrowAsync(borrowed);
            var term = Sql.Value(1L);
            var allowed = term.Add(term).Add(term);
            Check(await Sql.Select(allowed.As("value")).SingleAsync(limited) == 3L);
            Throws("KORM-DIALECT-002", () => Sql.Select(allowed.Add(term).As("value")).Single(limited));
            Check(raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, -1) == 3);
        }
        finally { raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_VARIABLE_NUMBER, previous); }
    }
}
