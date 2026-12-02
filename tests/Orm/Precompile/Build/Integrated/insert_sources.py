"""Stage fixed-degree INSERT controls in the installed SQLite command consumer."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def prepare(app, root):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    cases = root / "insert-degree-sources"
    subprocess.run([sys.executable, corpus / "insert_degrees.py", cases], check=True)
    shutil.copyfile(corpus / "InsertDegreeConsumer.cs.txt", app / "InsertDegreeConsumer.cs")
    rows = json.loads((cases / "insert-degrees.json").read_bytes())
    sources = {}
    groups = ("InsertDegree01", "InsertDegree02", "InsertDegree22")
    for group in groups:
        source = f"{group}.cs"
        sources[source] = sum(r["group"] == group for r in rows)
        assert sources[source] > 0
        shutil.copyfile(cases / source, app / source)
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    record_batch, = (r["method"] for r in rows if r["group"] == "InsertDegree22" and
                     ".ValuesOfRecords(Korda.Orm.Row" in r["symbol"])
    (app / "InsertDegreeDriver.cs").write_text('''using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
internal static class InsertDegreeDriver
{
    internal static void Verify(DbConnection connection, OrmSession session, DatabaseFamily family)
    {
        InsertDegreeConsumer.Prepare(connection, family);
        void Check(string id, int width, int count, Func<OrmSession, int> compiled, Func<OrmSession, int> ordinary) =>
            InsertDegreeConsumer.Verify(connection, session, id, width, count, compiled, ordinary);
''' + calls + '''
        var limited = SqliteProfile.Create(41);
        var limitedSession = OrmSession.Borrow(connection, limited, new SqliteServices(limited, SqliteServices.DefaultCodecs));
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM insert_degree";
            command.ExecuteNonQuery();
            foreach (var insert in new Func<OrmSession, int>[] { InsertDegree22.METHOD, OrdinaryInsertDegree22.METHOD })
            {
                try { insert(limitedSession); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-002" &&
                    error.Message.Contains("Parameter count 44 exceeds profile limit 41.", StringComparison.Ordinal))
                {
                    command.CommandText = "SELECT COUNT(*) FROM insert_degree";
                    if (Convert.ToInt64(command.ExecuteScalar()) == 0) continue;
                }
                throw new InvalidDataException("A 44-parameter INSERT must fail before writing on a 41-parameter profile.");
            }
        }
        finally { limitedSession.DisposeAsync().GetAwaiter().GetResult(); }
    }
}
'''.replace("METHOD", record_batch))
    return sources
