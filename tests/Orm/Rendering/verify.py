"""Publish and execute the independent Linux x64 rendering consumer."""
from pathlib import Path
import platform
import sqlite3
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE.parent / "LanguageExpansion"))
from native_fixture import published


def main():
    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise SystemExit("Rendering verification requires Linux x64.")
    with published(HERE / "Korda.Orm.Rendering.Tests.csproj", "Korda.Orm.Rendering.Tests") as (_, binary):
        subprocess.run([binary], cwd=ROOT, check=True)
        with tempfile.TemporaryDirectory() as destination, sqlite3.connect(":memory:") as db:
            subprocess.run([binary, "--declared-ddl", "Sqlite", destination, ""], cwd=ROOT, check=True)
            def sql(name):
                return (Path(destination) / (name + ".sql")).read_text()
            db.execute(sql("view"))
            assert db.execute("SELECT n FROM x01_rows ORDER BY n").fetchall() == [(7,), (7,)]
            db.execute(sql("table"))
            assert db.execute("SELECT wr FROM pragma_table_list WHERE name='x01_storage'").fetchone() == (1,)
            db.execute("INSERT INTO x01_storage VALUES (1,9), (2,7)")
            assert db.execute(sql("update"), {"p0": 11, "p1": 11}).rowcount == 1
            assert db.execute("SELECT id,n FROM x01_storage ORDER BY id").fetchall() == [(1,9), (2,22)]
            print("SQLite executed the declared two-row view, storage clause and restricted UPDATE.")


if __name__ == "__main__":
    main()
