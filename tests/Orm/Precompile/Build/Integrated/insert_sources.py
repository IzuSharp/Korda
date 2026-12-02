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
    (app / "InsertDegreeDriver.cs").write_text('''using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
internal static class InsertDegreeDriver
{
    internal static void Verify(DbConnection connection, OrmSession session, DatabaseFamily family)
    {
        InsertDegreeConsumer.Prepare(connection, family);
        void Check(string id, int width, int count, Func<OrmSession, int> compiled, Func<OrmSession, int> ordinary) =>
            InsertDegreeConsumer.Verify(connection, session, id, width, count, compiled, ordinary);
''' + calls + "\n    }\n}\n")
    return sources
