"""Run native FETCH validation and execute the emitted paging SQL on the configured profiles."""
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile

from view_cases import sqlite_views, server_views

here = Path(__file__).resolve().parent
root = here.parents[3]
expected = {
    "ties": [1, 2, 2, 2], "ties-offset": [2, 2], "zero": [], "percent": [1, 2, 2],
    "offset-percent": [2, 3, 4], "ties-percent": [1, 2, 2, 2], "all": [1, 2, 2, 2, 3, 4],
    "distinct": [1, 2], "compound": [1, 1], "model-order": [3, 2, 2], "model-compound": [1, 2],
}


def execute(out):
    setup = "CREATE TEMPORARY TABLE pages(v INTEGER); INSERT INTO pages VALUES (1),(2),(2),(2),(3),(4);\n"
    with sqlite3.connect(":memory:") as db:
        db.executescript(setup)
        for name, rows in expected.items():
            assert [r[0] for r in db.execute((out / "Sqlite" / (name + ".sql")).read_text())] == rows, name
    sqlite_views(out / "Sqlite")
    print(f"SQLite {sqlite3.sqlite_version} executed {len(expected)} FETCH cases and verified view write policies.")
    for family in ["PostgreSql", "MySql", "MariaDb"]:
        client = os.getenv("KORDA_COMPOUND_" + family.upper())
        if client:
            for name, rows in expected.items():
                sql = (out / family / (name + ".sql")).read_text()
                result = subprocess.run(json.loads(client), input=setup + sql + ";\n", text=True, capture_output=True)
                if result.returncode or [int(v) for v in result.stdout.splitlines()] != rows:
                    raise RuntimeError((family, name, sql, result.stdout, result.stderr))
            server_views(family, json.loads(client), out / family)
            print(f"{family} executed {len(expected)} FETCH cases and verified view write policies.")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="korda-fetch-") as directory:
        out = Path(directory)
        subprocess.run(["dotnet", "publish", here / "Fetch.csproj", "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:RestoreLockedMode=true", "-o", out], check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", out, root / "src/Orm/Language/Catalog/profiles"], check=True)
        execute(out)
