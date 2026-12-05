using Korda.Orm.Schema;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using Affinity = Korda.Orm.Sqlite.TypeDecoder.Affinity;

internal static partial class Program
{
    private static void VerifyDeclaredAffinities(SqliteConnection connection)
    {
        // A numeric string and an integer distinguish TEXT, BLOB and REAL storage.
        // Casting a fractional value distinguishes INTEGER from NUMERIC affinity.
        foreach (var (name, affinity, textStorage, integerStorage, castStorage, mapped) in new[]
        {
            ("INT", Affinity.Integer, "integer", "integer", "integer", true),
            ("FLOATING POINT", Affinity.Integer, "integer", "integer", "integer", false),
            ("intCHAR", Affinity.Integer, "integer", "integer", "integer", false),
            ("blobTEXT", Affinity.Text, "text", "text", "text", false),
            ("CLOB", Affinity.Text, "text", "text", "text", false),
            ("DOUBLE BLOB", Affinity.Blob, "text", "integer", "blob", false),
            ("", Affinity.Blob, "text", "integer", "", false),
            ("FLOA", Affinity.Real, "real", "real", "real", false),
            ("DOUBLE", Affinity.Real, "real", "real", "real", true),
            ("DECIMAL(8,2)", Affinity.Numeric, "integer", "integer", "real", false),
        })
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"CREATE TEMP TABLE affinity_control(v {name}); INSERT INTO affinity_control VALUES ('0042'),(42)";
            cmd.ExecuteNonQuery();
            try
            {
                cmd.CommandText = "SELECT typeof(v) FROM affinity_control ORDER BY rowid";
                using (var rows = cmd.ExecuteReader())
                    Check(rows.Read() && rows.GetString(0) == textStorage && rows.Read() &&
                        rows.GetString(0) == integerStorage && !rows.Read());
                if (name.Length != 0)
                {
                    cmd.CommandText = $"SELECT typeof(CAST(4.25 AS {name}))";
                    Check(Equals(cmd.ExecuteScalar(), castStorage));
                }
                cmd.CommandText = "SELECT type FROM pragma_table_xinfo('affinity_control','temp')";
                string declaration = (string)cmd.ExecuteScalar()!;
                var type = TypeDecoder.Decode(declaration);
                Check(TypeDecoder.StorageAffinity(declaration) == affinity && (type.Binding is not null) == mapped);
                Check(type.StoreName.Name == (name.Length == 0 ? "<undeclared>" : declaration));
                Check(type.Kind == (mapped ? SchemaTypeKind.Scalar : SchemaTypeKind.Unresolved));
            }
            finally
            {
                cmd.CommandText = "DROP TABLE temp.affinity_control";
                cmd.ExecuteNonQuery();
            }
        }
    }
}
