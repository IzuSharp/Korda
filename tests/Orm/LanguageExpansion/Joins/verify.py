"""Execute the SQL emitted by the Native AOT joined-table consumer."""
import json
import os
import sqlite3
import subprocess
import tempfile
from pathlib import Path

here = Path(__file__).resolve().parent
with_rows = """WITH ja(id) AS (SELECT 1 UNION ALL SELECT 2),
jb(id) AS (SELECT 1 UNION ALL SELECT 2), jc(id) AS (SELECT 2),
skills(worker,skill) AS (SELECT 1,1 UNION ALL SELECT 1,2 UNION ALL SELECT 1,2 UNION ALL SELECT 2,1
    UNION ALL SELECT 3,NULL UNION ALL SELECT NULL,1 UNION ALL SELECT NULL,2),
needed(skill) AS (SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 2) """
expected = {
    "grouped": ["1|NULL|NULL", "2|2|2"], "flat": ["2|2|2"], "grouped-using": ["2"], "aliased": ["1", "2"],
    "before-extension": ["1", "2"], "after-extension": ["1"], "using": ["1", "2"],
    "division": ["1"], "division-empty": ["1", "2", "3", "NULL"], "division-impossible": [],
    "root-semi": ["2"], "right-semi": ["1|NULL", "2|2"], "right-anti": ["1|1", "2|NULL"], "natural-semi": ["2"],
    "natural": ["1", "2"], "filtered": ["1", "2"]
}

with tempfile.TemporaryDirectory(prefix="korda-joins-") as directory:
    output = Path(directory)
    subprocess.run(["dotnet", "publish", here / "Joins.csproj", "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", output], check=True)
    subprocess.run([output / "Korda.Orm.LanguageExpansion.Tests", output], check=True)
    with sqlite3.connect(":memory:") as db:
        for name, wanted in expected.items():
            query = (output / "Sqlite" / (name + ".sql")).read_text()
            actual = sorted("|".join("NULL" if v is None else str(v) for v in row)
                            for row in db.execute(with_rows + query))
            assert actual == sorted(wanted), (name, query, actual, wanted)
        print("SQLite", sqlite3.sqlite_version, len(expected), "joined-table cases")
    for family in ("PostgreSql", "MySql", "MariaDb"):
        client = os.environ.get("KORDA_JOIN_" + family.upper())
        if not client:
            continue
        for name, wanted in expected.items():
            query = (output / family / (name + ".sql")).read_text()
            proc = subprocess.run(json.loads(client), input=with_rows + query + ";\n", text=True,
                                  capture_output=True)
            if proc.returncode:
                raise RuntimeError((family, name, query, proc.stderr))
            actual = sorted(row.replace("\t", "|") for row in proc.stdout.splitlines())
            assert actual == sorted(wanted), (family, name, query, actual, wanted)
        print(family, len(expected), "joined-table cases")
