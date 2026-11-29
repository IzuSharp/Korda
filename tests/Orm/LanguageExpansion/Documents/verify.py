"""Execute the Native AOT document fixtures on SQLite and, with a psql argv, PostgreSQL 18."""

from pathlib import Path
import json
import os
import platform
import shlex
import sqlite3
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent


def json_model_sql(directory, profile):
    return ("WITH json_rows(n) AS (SELECT 3 UNION ALL SELECT NULL UNION ALL SELECT 2 UNION ALL SELECT 3) " +
            (directory / (profile + "-json-model.sql")).read_text())


def verify_sqlite(directory):
    with sqlite3.connect(":memory:") as db:
        result = db.execute((directory / "sqlite.sql").read_text()).fetchone()
        assert result[:10] == ("null", None, None, "A", "B", 1, 3, "null", 0, None), result
        assert json.loads(result[10]) == {"id": 2, "n": None, "a.b": "A", 'a"b': "B"}, result
        assert json.loads(result[11]) == [1, None], result
        assert db.execute((directory / "sqlite-aggregate.sql").read_text()).fetchone() == (None, None)
        db.execute("CREATE TABLE json_source(doc TEXT)")
        number = 12345678901234567890123456789
        db.execute("INSERT INTO json_source VALUES (?)", (json.dumps({'a."b': number}),))
        assert db.execute((directory / "sqlite-exact.sql").read_text()).fetchone() == (str(number), str(number), "2")
        model = [json.loads(v) for v in db.execute(json_model_sql(directory, "sqlite")).fetchone()]
        assert model == [[3, 3, 2, None], [3, 3, 2], []], model
    print(f"SQLite {sqlite3.sqlite_version} verified JSON null, missing and quoted keys, nesting, mutation and empty aggregates.")


def verify_postgres(psql, directory):
    def run(sql):
        return subprocess.run([*psql, "-X", "-qAt", "-v", "ON_ERROR_STOP=1"], text=True, check=True,
                              stdout=subprocess.PIPE, input=sql).stdout.strip()

    assert int(run("SHOW server_version_num")) // 10000 == 18
    row = json.loads(run((directory / "postgres.sql").read_text()))
    assert row[:10] == [None, None, None, "A", "B", True, 3, None, False, None], row
    assert row[10:] == [[1], "[null, 1]", [1], '<r id="1">&lt;&amp;</r>', True, "&lt;&amp;", True,
                        "<!--safe-->", [2, 1, 1], 3, [2], None, 0, 2], row
    aggregated = json.loads(run((directory / "postgres-aggregate.sql").read_text()))
    assert aggregated == [[1], [], '<r id="1">&lt;&amp;</r><r id="1">&lt;&amp;</r>'], aggregated
    xml = json.loads(run((directory / "postgres-xml-model.sql").read_text()))
    assert xml == ['<r id="12">12</r>', '<?target 12?>', True, True, '12', '<text>new</text>'], xml
    arrays = json.loads(run((directory / "postgres-array-model.sql").read_text()))
    assert arrays == ['[-1:0]', 1, ['x', None, 'y'], [2, 1, 2], False], arrays
    model = [json.loads(v) for v in run(json_model_sql(directory, "postgres")).split("|")]
    assert model == [[None, 3, 3, 2], [3, 3, 2], [], [3, 3, 2], 2, {}], model
    print("PostgreSQL 18 verified document null policies, wrapping, XML escaping/passing, ordered aggregates and arrays.")


def verify_mysql(client, family, version, directory):
    def run(sql):
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], text=True, check=True,
                              stdout=subprocess.PIPE, input=sql).stdout.rstrip("\n")

    assert run("SELECT VERSION();").startswith(version)
    row = run((directory / (family + ".sql")).read_text()).split("\t")
    assert row[:10] == ["null", "NULL", "NULL", "A", "B", "1", "3", "null", "0", "NULL"], row
    assert json.loads(row[10]) == {"id": 2, "n": None, "a.b": "A", 'a"b': "B"}, row
    assert json.loads(row[11]) == [1, None], row
    if family == "mysql":
        model = [json.loads(v) for v in run(json_model_sql(directory, "mysql")).split("\t")]
        assert model == [[3, 3, 2, None], [3, 3, 2], []], model
    print(f"{family} {version} verified JSON null, missing and quoted keys, nesting, mutation and predicates.")


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Document expression verification requires Linux x64.")
    with tempfile.TemporaryDirectory(prefix="orm-document-sql-") as work:
        out, sql = Path(work) / "publish", Path(work) / "sql"
        subprocess.run(["dotnet", "publish", HERE / "Documents.csproj", "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", out], check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql], check=True)
        verify_sqlite(sql)
        if sys.argv[1:]:
            verify_postgres(sys.argv[1:], sql)
        for name, variable, version in [("mysql", "KORDA_DOCUMENT_MYSQL_CLIENT", "8.4."),
                                        ("mariadb", "KORDA_DOCUMENT_MARIADB_CLIENT", "11.8.")]:
            if os.getenv(variable):
                verify_mysql(shlex.split(os.environ[variable]), name, version, sql)


if __name__ == "__main__":
    main()
