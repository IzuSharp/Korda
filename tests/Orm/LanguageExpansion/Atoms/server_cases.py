"""Replay the emitted FIELD and COLLATE declarations with the selected database client."""

from contextlib import contextmanager
from pathlib import Path
import sqlite3
import subprocess

from native_fixture import published


@contextmanager
def fixtures():
    with published(Path(__file__).with_name("Atoms.csproj")) as (work, binary):
        directory = work / "sql"
        marker = work / "emitted"
        if not marker.exists():
            directory.mkdir(exist_ok=True)
            subprocess.run([binary, directory], check=True)
            marker.touch()
        yield directory, work / "artifacts"


def verify_declarations(directory, family, client=None, env=None):
    parts = (directory / (family + ".declaration-profiles.sql")).read_text().splitlines()
    fields = "SELECT " + ", ".join(parts) + ";"
    missing = "SELECT " + (directory / (family + ".unknown-collation.sql")).read_text() + ";"
    if family == "Sqlite":
        with sqlite3.connect(":memory:") as db:
            assert db.execute(fields).fetchone() == (2, 1, 0, 1, 2, "ok", 1)
            try:
                db.execute(missing).fetchone()
            except sqlite3.OperationalError as error:
                assert "no such collation sequence" in str(error).lower()
            else:
                raise AssertionError("SQLite accepted a missing collation")
    else:
        expected = "2\t1\t0\t1\t2\tok\tt" if family == "PostgreSql" else "2\t1\t0\t1\t0\tok\t1"
        actual = subprocess.run(client, input=fields, text=True, capture_output=True, check=True, env=env)
        assert actual.stdout.splitlines() == [expected], (family, actual.stdout)
        bad = subprocess.run(client, input=missing, text=True, capture_output=True, env=env)
        assert bad.returncode and "collation" in bad.stderr.lower() and "korda_missing_collation" in bad.stderr, (family, bad.stderr)
        if family in ("MySql", "MariaDb"):
            latin = [arg.replace("=utf8mb4", "=latin1") for arg in client]
            mismatch = subprocess.run(latin, input=fields, text=True, capture_output=True, env=env)
            assert mismatch.returncode and "1253" in mismatch.stderr, (family, mismatch.stderr)
    print(f"{family} checked FIELD positions, nullable lookups, Boolean fields and collation resolution.", flush=True)


def verify_server(family, client, env):
    engine = {"postgres": "PostgreSql", "mysql": "MySql", "mariadb": "MariaDb"}[family]
    flags = (["-XqAt", "-F", "\t", "-v", "ON_ERROR_STOP=1"] if family == "postgres" else
             ["--batch", "--raw", "--skip-column-names", "--default-character-set=utf8mb4"])
    with fixtures() as (directory, _):
        verify_declarations(directory, engine, [*client, *flags], env)
