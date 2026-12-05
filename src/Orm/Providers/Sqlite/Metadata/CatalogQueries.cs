using Korda.Orm.Schema;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

// jOOQ-meta 3.21.10, SQLiteTableDefinition and SQLiteDatabase (Apache-2.0).
// SQLite table-valued pragmas take object and schema names as data.
internal sealed class CatalogQueries(SqliteConnection connection, CancellationToken token)
{
    internal const string Tables = """
        SELECT schema,name,type,wr,strict,ncol FROM pragma_table_list ORDER BY schema,name
        """;
    internal const string Columns = """
        SELECT cid,name,type,"notnull",dflt_value,pk,hidden FROM pragma_table_xinfo(@name,@schema) ORDER BY cid
        """;
    internal const string Indexes = """
        SELECT name,"unique",origin,partial FROM pragma_index_list(@name,@schema) ORDER BY seq
        """;
    internal const string IndexColumns = """
        SELECT cid,name FROM pragma_index_xinfo(@name,@schema) WHERE "key"=1 ORDER BY seqno
        """;
    internal const string ForeignKeys = """
        SELECT id,"table","from","to",on_update,on_delete FROM pragma_foreign_key_list(@name,@schema) ORDER BY id,seq
        """;
    internal static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    internal List<T> Query<T>(string sql, Func<SqliteDataReader,T> read, string? schema = null, string? name = null)
    {
        token.ThrowIfCancellationRequested();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        if (schema != null) cmd.Parameters.AddWithValue("@schema", schema);
        if (name != null) cmd.Parameters.AddWithValue("@name", name);
        try
        {
            using var reader = cmd.ExecuteReader();
            var values = new List<T>();
            while (reader.Read()) { token.ThrowIfCancellationRequested(); values.Add(read(reader)); }
            return values;
        }
        catch (SqliteException error) when (name is not null)
        {
            error.Data[typeof(SchemaQualifiedName)] = new SchemaQualifiedName(null, schema, name);
            throw;
        }
    }
}
