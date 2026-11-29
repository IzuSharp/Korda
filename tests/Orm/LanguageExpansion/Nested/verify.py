"""Execute the Native AOT nested language fixtures and optional prepared database CLIs."""

import json
import os
import sqlite3
from pathlib import Path
import platform
import re
import shlex
import subprocess
import tempfile

from reference_servers import check_references

HERE = Path(__file__).resolve().parent


TABLES = """CREATE TEMPORARY TABLE authors(id integer); CREATE TEMPORARY TABLE books(id integer,author_id integer,seq integer);
INSERT INTO authors VALUES(1),(2),(3); INSERT INTO books VALUES(11,1,1),(12,1,2),(11,1,3),(20,2,4);"""


def check_collections(run, directory, family):
    prefix = "USE mysql; " if family in {"MySql","MariaDb"} else ""
    raw = run(prefix+(directory/("optional-"+family+".sql")).read_text())
    optional = [[json.loads(cell) for cell in r.split("\t")] for r in raw]
    assert optional == [[[1,[None]],[0,None]],[[1,["seen"]],[1,["seen"]]],[[0,None],[0,None]]], (family,optional)
    actual = run((directory / ("rows-" + family + ".sql")).read_text())
    assert actual == ["u\tf\tt\tf\tf\tt\tu\tt\tt\tt\tt\tt\tt\tf\tt\tf\tu"], (family, actual)
    setup = ("USE mysql; " if family in {"MySql", "MariaDb"} else "") + TABLES
    declared = run((directory / ("declared-set-" + family + ".sql")).read_text())[0]
    assert sorted(json.loads(declared)) == [[17], [18]], (family, declared)
    queries = (directory / ("collection-" + family + ".sql")).read_text()
    rows = run(setup + queries)
    parents = [(int(key),json.loads(cells)) for key,cells in (row.split("\t",1) for row in rows[:3])]
    assert parents == [(1, [[11],[11],[12]]), (2, [[20]]), (3, [])], (family, parents)
    assert list(map(json.loads,rows[3:])) == [[[20],[11]], [], [[9],[9]], [[[1,2],[[9],[9]]]]], (family, rows[3:])
    if family in {"PostgreSql", "Sqlite"}:
        data = run(setup + (directory / ("distinct-" + family + ".sql")).read_text())[0]
        assert sorted(json.loads(data)) == [[11],[12],[20]]
    if family in {"MySql", "MariaDb"}:
        from server_cases import check_distinct
        check_distinct(lambda sql: run(prefix + sql), directory, family)
    if family == "MariaDb":
        assert json.loads(run(setup + (directory / "budget.sql").read_text())[0]) == {"$korda_error":"nested-budget"}


def run_sqlite(script):
    with sqlite3.connect(":memory:") as db:
        results = []
        for statement in script.split(";"):
            if statement.strip():
                results.extend("\t".join(map(str, row)) for row in db.execute(statement))
        return results


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Nested language checks require Linux x64.")
    with tempfile.TemporaryDirectory(prefix="orm-nested-language-") as tmp:
        out, sql = Path(tmp) / "publish", Path(tmp) / "sql"
        subprocess.run(["dotnet", "publish", HERE / "Nested.csproj", "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", out], check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql, HERE / "decfloat-vectors.tsv",
                        HERE.parents[3] / "src/Orm/Language/Catalog/profiles"], check=True)
        sqlite_version = sqlite3.sqlite_version
        assert sqlite3.sqlite_version_info >= (3,45,0), "Collection aggregate sorting requires the SQLite 3.45 profile."
        check_collections(run_sqlite, sql, "Sqlite")
        check_references(run_sqlite, sql, "Sqlite")
        print(f"SQLite {sqlite_version} verified correlated, recursive and optional rows, ordering, bags and row predicates.")
        profiles = (("PostgreSql", "KORDA_NESTED_POSTGRES_CLIENT", ["-X", "-qAt", "-F", "\t", "-v", "ON_ERROR_STOP=1"], "SHOW server_version;", "18."),
                    ("MySql", "KORDA_NESTED_MYSQL_CLIENT", ["--batch", "--raw", "--skip-column-names"], "SELECT VERSION();", "8.4."),
                    ("MariaDb", "KORDA_NESTED_MARIADB_CLIENT", ["--batch", "--raw", "--skip-column-names"], "SELECT VERSION();", "11.8."))
        for family, var, flags, ver, prefix in profiles:
            if not os.environ.get(var):
                continue
            command = shlex.split(os.environ[var]) + flags
            def run(query):
                return subprocess.run(command, text=True, check=True, input=query, stdout=subprocess.PIPE).stdout.splitlines()
            version = run(ver)[0]
            assert version.startswith(prefix), version
            check_collections(run, sql, family)
            check_references(run, sql, family)
            actual = run((sql / (family + ".sql")).read_text())
            assert actual == ["1\t1", "2\t2", "-1\t3"], actual
            if family == "PostgreSql":
                assert run((sql / "extension-types.sql").read_text()) == ["f\tf\tf\tt\tt\tf\tt"]
                assert run((sql / "range.sql").read_text()) == ["f","t","f","","t"]
                assert run((sql / "xml.sql").read_text()) == ["1\t1","2\t2"]
                assert run((sql / "wide-pg.sql").read_text()) == [
                    "-9007199254740993", "bigint\t-9007199254740993", "9223372036854775806", "9223372036854775807"]
                assert run((sql / "udt-sequence.sql").read_text()) == ["kept", "11", "11", "12", "13", "14"]
            if family == "MariaDb":
                assert run((sql / "wide-maria.sql").read_text()) == [
                    "NULL", "-9007199254740993", "-9007199254740993", "NULL", "9223372036854775810", "9223372036854775810"]
                # Protocol column flags distinguish signed from unsigned LONGLONG, even above Int64.MaxValue.
                wire = subprocess.run(shlex.split(os.environ[var]) + ["--column-type-info", "--table"],
                                      input=(sql / "wide-maria.sql").read_text(), text=True, check=True,
                                      stdout=subprocess.PIPE).stdout
                flags = re.findall(r"Type:\s+LONGLONG\b.*?Flags:\s*([^\n]*)", wire, re.S)
                assert len(flags) == 6 and ["UNSIGNED" in f for f in flags] == [False] * 3 + [True] * 3, flags
                assert run((sql / "maria-sequence.sql").read_text()) == ["NULL","11","11","12"]
                assert run((sql / "maria-sequence-rows.sql").read_text()) == ["NULL","11","12","13","13"]
                assert run((sql / "wide-maria-rows.sql").read_text()) == ["9223372036854775810","9223372036854775811","9223372036854775811"]
                capped = subprocess.run([*command, "--force"], text=True,
                                        input=(sql / "maria-sequence-overflow.sql").read_text(), capture_output=True)
                assert "ERROR 1242 (21000)" in capped.stderr and capped.stdout.strip() == "NULL", (capped.stdout, capped.stderr)
            print(f"{family} {version} verified correlated collections, row predicates, optional presence and document-table values.")


if __name__ == "__main__":
    main()
