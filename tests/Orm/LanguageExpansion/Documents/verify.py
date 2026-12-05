"""Execute the Native AOT document fixtures on SQLite and, with a psql argv, PostgreSQL 18."""

from pathlib import Path
import json
import maria_json
import ordered_json_arrays
import mysql_json_query_numbers
import mysql_json_value
import sqlite_json_doc_choice
import sqlite_json_paths
import sqlite_json_regex
import sql_json_intervals
import sqlite_json_temporal_items
import sqlite_json_column_paths
import postgres_json_value_defaults
import mysql_document_paths
import mysql_stored_paths
import mysql_temporal_precision
import mysql_json_query_temporals
import os
import platform
import shlex
import sqlite3
import sqlite_json_absolute_date
import sqlite_json_stored_float
import sqlite_json_scalar_wire
import sqlite_json_query_wire
import sqlite_json_decimal
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent


def json_model_sql(directory, profile):
    return ("WITH json_rows(n) AS (SELECT 3 UNION ALL SELECT NULL UNION ALL SELECT 2 UNION ALL SELECT 3) " +
            (directory / (profile + "-json-model.sql")).read_text())


def document_profiles(family, row):
    expected = [[], {}, ["a"], [], True, False, "2", [1, 2], 1, [1, 2]]
    if family == "postgres":
        expected += [["a"], [], 2, True, False, 2, "kept", "k", [1, 2], 1, {}, "[null]", "<r>text</r><r>text</r>",
                     "free<r/>", "<t>2</t>", False, True, "text"]
    else:
        expected += [{"a": [1, 2]}, {"a": [1, 2], "b": 2}, {"a": 2}, {"a": [1, 2]}, {"a": [1]}, {}]
    values = list(row)
    for i, e in enumerate(expected):
        if isinstance(e, list) or isinstance(e, dict) or type(e) is int:
            values[i] = json.loads(str(values[i])) if isinstance(values[i], str) else values[i]
        elif type(e) is bool:
            assert values[i] in (True, False, "0", "1", "t", "f")
            values[i] = values[i] in (True, "1", "t")
    assert values == expected, (family, values, expected)


def aggregate_profiles(family, row):
    expected = [[1, 1], {"k": 2}]
    if family in ("postgres", "sqlite"):
        expected += [[1]]
    if family == "postgres":
        expected += [[1, 1], [1], {"k": 2}, [], "<r>text</r><r>text</r>"]
    values = [json.loads(v) if isinstance(e, (list, dict)) else v for v, e in zip(row, expected, strict=True)]
    assert values == expected, (family, values, expected)


def verify_sqlite(directory):
    sqlite_json_regex.verify_local(directory)
    sqlite_json_decimal.verify_local(directory)
    sqlite_json_temporal_items.verify(directory)
    sql_json_intervals.verify_sqlite(directory)
    sqlite_json_column_paths.verify(directory)
    with sqlite3.connect(":memory:") as db:
        assert db.execute((directory / "Sqlite-inspection.sql").read_text()).fetchone() == (17, 23, "<r/>", 29)
        result = db.execute((directory / "sqlite.sql").read_text()).fetchone()
        assert result[:10] == ("null", None, None, "A", "B", 1, 3, "null", 0, None), result
        assert json.loads(result[10]) == {"id": 2, "n": None, "a.b": "A", 'a"b': "B"}, result
        assert json.loads(result[11]) == [1, None], result
        assert db.execute((directory / "sqlite-aggregate.sql").read_text()).fetchone() == (None, None)
        db.execute("CREATE TABLE json_source(doc TEXT)")
        number = 12345678901234567890123456789
        db.execute("INSERT INTO json_source VALUES (?)", (json.dumps({'a."b': number}),))
        assert db.execute((directory / "sqlite-exact.sql").read_text()).fetchone() == (str(number), str(number), "2")
        assert db.execute("WITH matrix_rows(n) AS (VALUES (1), (2)) " + (directory / "sqlite-routines.sql").read_text()).fetchone() == (2, 2, 1)
        document_profiles("sqlite", db.execute((directory / "sqlite-document-profiles.sql").read_text()).fetchone())
        aggregate_profiles("sqlite", db.execute("WITH matrix_rows(n) AS (VALUES (1), (2)) " +
                                               (directory / "sqlite-aggregate-profiles.sql").read_text()).fetchone())
        sqlite_json_paths.verify(db, directory)
        model = [json.loads(v) for v in db.execute(json_model_sql(directory, "sqlite")).fetchone()]
        assert model == [[3, 3, 2, None], [3, 3, 2], []], model
    print(f"SQLite {sqlite3.sqlite_version} verified JSON null, missing and quoted keys, nesting, mutation and empty aggregates.")


def verify_postgres(psql, directory, env=None):
    def run(sql):
        return subprocess.run([*psql, "-X", "-qAt", "-v", "ON_ERROR_STOP=1"], text=True, check=True,
                              stdout=subprocess.PIPE, input=sql, env=env).stdout.strip()

    assert run((directory / "PostgreSql-inspection.sql").read_text()) == "17|23|<r/>|29"
    sqlite_json_scalar_wire.verify(directory, run)
    sqlite_json_query_wire.verify(directory, run)
    sqlite_json_paths.verify_utc_oracle(run)
    sqlite_json_paths.verify_narrow_oracle(directory, run)
    sqlite_json_paths.verify_floating_query_paths(directory, run)
    sqlite_json_doc_choice.verify(directory, run)
    sqlite_json_temporal_items.verify(directory, run)
    sqlite_json_decimal.verify(directory, run)
    sqlite_json_stored_float.verify(directory, run)
    sqlite_json_absolute_date.verify(directory, run)
    sqlite_json_absolute_date.verify_explicit_offsets(directory, run)
    sqlite_json_absolute_date.verify_local_clocks(directory, run)
    assert int(run("SHOW server_version_num")) // 10000 == 18
    mysql_json_query_temporals.verify_oracle(run)
    sql_json_intervals.verify_oracle(run)
    postgres_json_value_defaults.verify(directory, run)
    mysql_json_query_numbers.verify_postgres(run)
    mysql_stored_paths.verify_postgres(psql, env)
    sqlite_json_regex.verify_oracle(directory, run)
    sqlite_json_column_paths.verify_oracle(directory, run)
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
    assert run("WITH matrix_rows(n) AS (VALUES (1), (2)) " + (directory / "postgres-routines.sql").read_text()) == "2|2|1"
    document_profiles("postgres", run((directory / "postgres-document-profiles.sql").read_text()).split("|"))
    aggregate_profiles("postgres", run("WITH matrix_rows(n) AS (VALUES (1), (2)) " +
                                       (directory / "postgres-aggregate-profiles.sql").read_text()).split("|"))
    array_ops = json.loads(run((directory / "postgres-array-profiles.sql").read_text()))
    assert array_ops == [[2, 1, 2, 2], [1, 2, 1, 2], [2, 1, 2], [1], [1, 1, 1], [2, 1], None, 0,
                         False, True, "2|1|2", [2, 1, 2], [2, 2], False, True, False], array_ops
    model = [json.loads(v) for v in run(json_model_sql(directory, "postgres")).split("|")]
    assert model == [[None, 3, 3, 2], [3, 3, 2], [], [3, 3, 2], 2, {}, []], model
    print("PostgreSQL 18 verified document null policies, wrapping, XML escaping/passing, ordered aggregates and arrays.")


def verify_mysql(client, family, version, directory):
    def run(sql):
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], text=True, check=True,
                              stdout=subprocess.PIPE, input=sql).stdout.rstrip("\n")

    prepared_client = client
    if run("SELECT DATABASE()") == "NULL":
        databases = set(run("SHOW DATABASES").splitlines()) - {"information_schema", "mysql", "performance_schema", "sys"}
        if not databases:
            raise RuntimeError(f"{family} document fixture requires an accessible test database")
        prepared_client = [*client, "--database=" + sorted(databases)[0]]
    mysql_json_query_numbers.verify(prepared_client, family, directory)
    if family == "mysql":
        mysql_json_value.verify(prepared_client, directory)
    ordered_json_arrays.verify(prepared_client, family, directory)
    mysql_temporal_precision.verify(prepared_client, family, directory)
    mysql_document_paths.verify(prepared_client, family, directory)
    label = "MySql" if family == "mysql" else "MariaDb"
    assert run((directory / (label + "-inspection.sql")).read_text()).split("\t") == ["17", "23", "<r/>", "29"]
    assert run("SELECT VERSION();").startswith(version)
    row = run((directory / (family + ".sql")).read_text()).split("\t")
    assert row[:10] == ["null", "NULL", "NULL", "A", "B", "1", "3", "null", "0", "NULL"], row
    assert json.loads(row[10]) == {"id": 2, "n": None, "a.b": "A", 'a"b': "B"}, row
    assert json.loads(row[11]) == [1, None], row
    declaration = ("CREATE DATABASE IF NOT EXISTS korda_e15_fixture; " +
                   "CREATE FUNCTION IF NOT EXISTS korda_e15_fixture.add_one(n INT) RETURNS INT DETERMINISTIC NO SQL RETURN n+1; ")
    assert run(declaration + "WITH matrix_rows(n) AS (SELECT 1) " +
               (directory / (family + "-routines.sql")).read_text()) == "3"
    document_profiles(family, run((directory / (family + "-document-profiles.sql")).read_text()).split("\t"))
    if family == "mariadb":
        maria_json.verify(client, run, directory)
        model = [json.loads(v) for v in run(json_model_sql(directory, family)).split("\t")]
        assert model == [[3, 3, 2, None], [3, 3, 2], []], model
        aggregate_profiles(family, run("WITH matrix_rows(n) AS (SELECT 1 UNION ALL SELECT 2) " +
                                       (directory / "mariadb-aggregate-profiles.sql").read_text()).split("\t"))
        safe = run("SET SESSION group_concat_max_len=4; WITH matrix_text(k,v) AS " +
                   "(SELECT 'k1', REPEAT('a',4000) UNION ALL SELECT 'k2', REPEAT('b',4000)) " +
                   (directory / "mariadb-safe-json.sql").read_text())
        assert [json.loads(x) for x in safe.split("\t")] == [
            ["a"*4000], [], [None], []]
        table = ("SET SESSION group_concat_max_len=4; WITH v(k,x) AS " +
                 "(SELECT 'k1', REPEAT('a',4000) UNION ALL SELECT 'k2',REPEAT('b',4000))")
        direct = json.loads(run(table + " SELECT JSON_OBJECTAGG(k,x) FROM v;"))
        assert direct == {"k1":"a"*4000, "k2":"b"*4000}
        for placement in ["SELECT LENGTH(j),JSON_VALID(j) FROM d",
                          "SELECT LENGTH(nested),JSON_VALID(nested) FROM (SELECT DISTINCT j AS nested FROM d) AS projected",
                          "SELECT LENGTH(z),JSON_VALID(z) FROM (SELECT JSON_OBJECTAGG('sub',JSON_EXTRACT(j,'$')) AS z FROM d) AS outer_rows"]:
            broken = run(table + ", d AS (SELECT JSON_OBJECTAGG(k,x) AS j FROM v) " + placement + ";")
            assert broken == "4\t0", (placement, broken)
        dup = run("SET SESSION group_concat_max_len=1024; " +
                  "WITH v(k,x) AS (SELECT 'k', 'first' UNION ALL SELECT NULL, 'skip' UNION ALL SELECT 'k', 'second' UNION ALL SELECT 'n', NULL) " +
                  "SELECT JSON_OBJECTAGG(k,x), JSON_VALUE(JSON_OBJECTAGG(k,x),'$.k') FROM v;").split("\t")
        assert json.loads(dup[0], object_pairs_hook=list) == [("k","first"),("k","second"),("n",None)] and dup[1] == "first", dup
        distinct = run("WITH v(x) AS (SELECT _utf8mb4'A' COLLATE utf8mb4_general_ci UNION ALL SELECT _utf8mb4'a') " +
                       "SELECT COUNT(DISTINCT x),COUNT(DISTINCT BINARY(x)),JSON_ARRAYAGG(DISTINCT x ORDER BY x) FROM v;")
        assert distinct == '1\t2\t["A"]', distinct
        raw = ("WITH inputs(x) AS (SELECT REPEAT('a',18) UNION ALL SELECT REPEAT('b',18)) " +
               "SELECT JSON_ARRAYAGG(x), SUM(OCTET_LENGTH(JSON_ARRAY(x))-2)+COUNT(*)-1 FROM inputs;")
        for limit, final_size in [(32, 9), (40, 17), (41, 18)]:
            result, budget = run(f"SET SESSION group_concat_max_len={limit}; " + raw).split("\t")
            assert budget == "41" and json.loads(result) == ["a"*18, "b"*final_size], (limit, result)
    if family == "mysql":
        aggregate_profiles(family, run("WITH matrix_rows(n) AS (SELECT 1 UNION ALL SELECT 2) " +
                                       (directory / "mysql-aggregate-profiles.sql").read_text()).split("\t"))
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
        if not sys.argv[1:]:
            sqlite_json_scalar_wire.verify(sql)
            sqlite_json_query_wire.verify(sql)
        if low_packet := os.environ.get("KORDA_DOCUMENT_MYSQL_LOW_PACKET_CLIENT"):
            ordered_json_arrays.verify_low_packet(shlex.split(low_packet),sql)
        if sys.argv[1:]:
            verify_postgres(sys.argv[1:], sql)
        for name, variable, version in [("mysql", "KORDA_DOCUMENT_MYSQL_CLIENT", "8.4."),
                                        ("mariadb", "KORDA_DOCUMENT_MARIADB_CLIENT", "11.8.")]:
            if os.getenv(variable):
                verify_mysql(shlex.split(os.environ[variable]), name, version, sql)


if __name__ == "__main__":
    main()
