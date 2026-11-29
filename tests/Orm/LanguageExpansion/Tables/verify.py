"""Publish the table-expression fixture and check the emitted sampling SQL on PostgreSQL."""
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile

here = Path(__file__).resolve().parent
root = here.parents[3]
with tempfile.TemporaryDirectory(prefix="korda-tables-") as output:
    out = Path(output)
    subprocess.run(["dotnet", "publish", here / "Tables.csproj", "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-p:RestoreLockedMode=true", "-o", out], check=True)
    subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", out, root / "src/Orm/Language/Catalog/profiles"], check=True)
    client = os.getenv("KORDA_COMPOUND_POSTGRESQL")
    if client:
        setup = "CREATE TEMPORARY TABLE korda_sample_cases AS SELECT v FROM generate_series(1,2000) v;\n"
        for method in ("system", "bernoulli"):
            sample = (out / (method + ".sql")).read_text()
            sql = setup + f"PREPARE read_sample(numeric,bigint) AS SELECT count(*) FROM {sample};\n"
            sql += "EXECUTE read_sample(100,37); EXECUTE read_sample(0,37);\n"
            sql += f"PREPARE replay(numeric,bigint) AS SELECT coalesce(array_agg(s.v ORDER BY s.v)::text,'empty') FROM {sample};\n"
            sql += "EXECUTE replay(50,37); EXECUTE replay(50,37);\n"
            result = subprocess.run(json.loads(client), input=sql, text=True, capture_output=True, check=True)
            rows = result.stdout.splitlines()
            if len(rows) != 4 or rows[:2] != ["2000", "0"] or rows[2] != rows[3]:
                raise RuntimeError((method, rows))
        print("PostgreSQL verified both sampling methods, 0/100 percent and repeatable frozen seeds.")
        zipped = (out / "zipped.sql").read_text()
        unnest = (out / "unnest.sql").read_text()
        query = f"SELECT coalesce(a::text,'null'), b, n FROM {zipped} ORDER BY n;\n"
        query += f"PREPARE fields(int,int) AS SELECT * FROM {unnest}; EXECUTE fields(4,8);\n"
        result = subprocess.run(json.loads(client), input=query, check=True, capture_output=True, text=True)
        assert result.stdout.splitlines() == ["1|4|1", "null|5|2", "null|6|3", "4", "8"], result.stdout
        print("PostgreSQL verified ROWS FROM NULL-padding, ordinality and prepared UNNEST values.")

        scan = (out / "only.sql").read_text()
        lateral = (out / "lateral-PostgreSql.sql").read_text()
        queries = ("CREATE TEMP TABLE korda_sample_cases(v integer); "
                   "CREATE TEMP TABLE descendant() INHERITS (korda_sample_cases); "
                   "INSERT INTO korda_sample_cases VALUES(12); INSERT INTO descendant VALUES(31); "
                   f"SELECT count(*) FROM {scan}; SELECT count(*) FROM korda_sample_cases; "
                   f"SELECT d.v FROM {scan} CROSS JOIN {lateral};")
        output_rows = subprocess.run(json.loads(client), input=queries, check=True, capture_output=True, text=True).stdout.splitlines()
        assert output_rows == ["1", "2", "12"], output_rows
        print("PostgreSQL verified inherited-table exclusion and a correlated LATERAL relation.")
    mysql = os.getenv("KORDA_COMPOUND_MYSQL")
    if mysql:
        lateral = (out / "lateral-MySql.sql").read_text()
        queries = ("SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ANSI_QUOTES'); "
                   f"SELECT d.v FROM (SELECT 12 AS v UNION ALL SELECT 31) AS s CROSS JOIN {lateral} ORDER BY d.v;")
        output_rows = subprocess.run(json.loads(mysql), input=queries, check=True, capture_output=True, text=True).stdout.splitlines()
        assert output_rows == ["12", "31"], output_rows
        print("MySQL verified a correlated LATERAL relation.")
    with sqlite3.connect(":memory:") as db:
        qualified = (out / "rowid-qualified.sql").read_text()
        unqualified = (out / "rowid-unqualified.sql").read_text()
        db.executescript("CREATE TABLE heap(v INTEGER PRIMARY KEY); INSERT INTO heap VALUES (41);"
                         "CREATE TABLE shadow(_rowid_ TEXT); INSERT INTO shadow VALUES ('shadow');"
                         "CREATE TABLE keyed(v TEXT PRIMARY KEY) WITHOUT ROWID;")
        assert db.execute(f"SELECT {qualified}, {unqualified} FROM heap AS s").fetchall() == [(41,41)]
        assert db.execute(f"SELECT {qualified}, {unqualified} FROM heap AS s CROSS JOIN shadow").fetchall() == [(41,"shadow")]
        try:
            db.execute("SELECT s.rowid FROM keyed AS s")
        except sqlite3.OperationalError:
            pass
        else:
            raise AssertionError("WITHOUT ROWID exposed a hidden rowid")
        print(f"SQLite {sqlite3.sqlite_version} verified physical rowids, WITHOUT ROWID and competing hidden-column names.")
    if client:
        ctid = (out / "ctid.sql").read_text()
        mapped = (out / "mapped-ctid.sql").read_text()
        oid = (out / "oid.sql").read_text()
        query = ("CREATE TEMP TABLE heap(oid oid); INSERT INTO heap VALUES('4294967295'::oid); "
                 f"SELECT pg_typeof({ctid}), encode(tidsend({ctid}), 'hex'), {oid}, {ctid}={mapped} FROM heap AS s; "
                 f"SELECT {ctid} IS NULL FROM (SELECT 1) AS d LEFT JOIN heap AS s ON FALSE; "
                 f"SELECT {oid}='pg_catalog.pg_class'::regclass::oid::bigint FROM pg_catalog.pg_class AS s "
                 "WHERE s.oid='pg_catalog.pg_class'::regclass;")
        physical = subprocess.run(json.loads(client), input=query, check=True, capture_output=True, text=True).stdout.splitlines()
        assert physical == ["tid|000000000001|4294967295|t","t","t"], physical
        print("PostgreSQL verified physical ctid bytes, outer-join NULL, widened OID and explicit catalog column.")
