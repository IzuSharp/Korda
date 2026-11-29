"""Publish the table-expression fixture and check the emitted sampling SQL on PostgreSQL."""
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile

from narrow_values import verify as verify_narrow_values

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
        equal = (out / "ctid-server-equal.sql").read_text()
        missing = (out / "ctid-server-null.sql").read_text()
        registered = [(out / name).read_text() for name in
                      ("ctid-registered-equal.sql", "mapped-ctid-null.sql", "mapped-ctid-equal.sql")]
        bound = (out / "ctid-bound.sql").read_text()
        oid = (out / "oid.sql").read_text()
        query = ("CREATE TEMP TABLE heap(oid oid); INSERT INTO heap VALUES('4294967295'::oid); "
                 f"SELECT pg_typeof({ctid}), encode(tidsend({ctid}), 'hex'), {oid}, {ctid}={mapped} FROM heap AS s; "
                 f"SELECT {equal}, {missing} FROM heap AS s; "
                 f"SELECT {', '.join(registered)} FROM heap AS s; "
                 f"PREPARE match_heap(tid) AS SELECT {bound} FROM heap AS s; "
                 "EXECUTE match_heap('(0,1)'::tid); EXECUTE match_heap('(1,1)'::tid); "
                 f"SELECT ({equal}) IS NULL, {missing} FROM (SELECT 1) AS d LEFT JOIN heap AS s ON FALSE; "
                 f"SELECT {oid}='pg_catalog.pg_class'::regclass::oid::bigint FROM pg_catalog.pg_class AS s "
                 "WHERE s.oid='pg_catalog.pg_class'::regclass;")
        physical = subprocess.run(json.loads(client), input=query, check=True, capture_output=True, text=True).stdout.splitlines()
        assert physical == ["tid|000000000001|4294967295|t","t|f","t|f|t","t","f","t|t","t"], physical
        print("PostgreSQL verified physical ctid bytes, outer-join NULL, widened OID and explicit catalog column.")
    for family, env in (("Sqlite", None), ("PostgreSql", "KORDA_COMPOUND_POSTGRESQL"),
                        ("MySql", "KORDA_COMPOUND_MYSQL"), ("MariaDb", "KORDA_COMPOUND_MARIADB")):
        size = (out / f"model-size-{family}.sql").read_text()
        source = (out / f"model-table-{family}.sql").read_text()
        setup = "CREATE TEMPORARY TABLE korda_model_replay(v INTEGER); INSERT INTO korda_model_replay VALUES (4), (11);"
        query = f"SELECT v+({size}) FROM {source} ORDER BY v;"
        if env is None:
            with sqlite3.connect(":memory:") as db:
                db.executescript(setup)
                assert db.execute(query).fetchall() == [(11,), (18,)]
        elif client := os.getenv(env):
            ansi = "SET SESSION sql_mode=CONCAT_WS(',', @@sql_mode, 'ANSI_QUOTES'); " if family in ("MySql", "MariaDb") else ""
            result = subprocess.run(json.loads(client), input=ansi + setup + query, text=True, check=True, capture_output=True)
            assert result.stdout.splitlines() == ["11", "18"], (family, result.stdout)
        else:
            continue
        print(f"{family} executed the extracted sample operand and the relation recovered from PostgreSQL rowid metadata.")
    # Reuse the same SQL with different frozen values, including non-divisible endpoints.
    samples = [((1, 6, 2), [(1,1),(3,2),(5,3)]), ((5, -2, -3), [(5,1),(2,2),(-1,3)]),
               ((7, 1, 2), []), ((1, 7, -2), []), ((0, 0, -2147483648), [(0,1)]),
               ((2147483647, 2147483647, 1), [(2147483647,1)]),
               ((2147483647, -2147483648, -2147483648), [(2147483647,1),(-1,2)])]
    verify_narrow_values(out, "Sqlite")
    values_data = (7, None, 7, None, 4, 5)
    def statements(family):
        series = (out / ("series-" + family + ".sql")).read_text()
        values = (out / ("values-" + family + ".sql")).read_text()
        return f"SELECT x,n FROM {series} ORDER BY n", f"SELECT c1, c2 FROM {values} ORDER BY c1"
    with sqlite3.connect(":memory:") as db:
        series, values = statements("Sqlite")
        for params, rows in samples:
            assert db.execute(series, params).fetchall() == rows, params
        try:
            db.execute(series, (1, 3, 0)).fetchall()
        except sqlite3.OperationalError as e:
            assert "overflow" in str(e), e
        else:
            raise AssertionError("A zero step was accepted.")
        assert db.execute(values, values_data).fetchall() == [(4,5),(7,None),(7,None)]
    for family, var in [("PostgreSql","POSTGRESQL"),("MySql","MYSQL"),("MariaDb","MARIADB")]:
        command = os.getenv("KORDA_COMPOUND_" + var)
        if not command:
            continue
        cmd = json.loads(command)
        verify_narrow_values(out, family, cmd)
        series, values = statements(family)
        postgres = family == "PostgreSql"
        def prepared(sql, arguments, extra=""):
            items = ",".join("NULL" if v is None else str(v) for v in arguments)
            if postgres:
                return "PREPARE q(" + ",".join(["integer"] * len(arguments)) + ") AS " + sql + "; EXECUTE q(" + items + ");"
            variables = ["@v" + str(i) for i in range(len(arguments))]
            bindings = ",".join(k+"="+v for k,v in zip(variables,items.split(",")))
            escaped = sql.replace("'", "''")
            return ("SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ANSI_QUOTES'); " + extra +
                    f"PREPARE q FROM '{escaped}'; SET {bindings}; EXECUTE q USING " + ",".join(variables) + ";")
        if not postgres:
            relation = (out / ("typed-values-" + family + ".sql")).read_text()
            # The same prepared plan is rebound with NULL, empty text/bytes and both decimal endpoints.
            projection = ("SELECT HEX(c1),CHARSET(c1),HEX(c2),CHARSET(c2),c3,c4,c5,c6 "
                          f"FROM {relation} ORDER BY c1 IS NOT NULL")
            null_row = "NULL\tutf8mb4\tNULL\tbinary\tNULL\tNULL\tNULL\tNULL"
            largest = "79228162514264337593543950335"
            smallest = "0." + "0" * 27 + "1"
            session = ("SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ANSI_QUOTES'); "
                       "PREPARE typed_rows FROM '" + projection.replace("'", "''") + "'; "
                       "SET @n=NULL,@t=CONVERT(X'F09F9880' USING utf8mb4),@b=X'00FF0000',"
                       "@d='2024-02-29',@c='23:59:59.123456',@ts='2024-02-29 23:59:59.999999',@x='" + largest + "'; ")
            bindings = "EXECUTE typed_rows USING @n,@n,@n,@n,@n,@n,@t,@b,@d,@c,@ts,@x;"
            session += bindings + "SET @t='',@b=X'',@x='" + smallest + "';" + bindings
            result = subprocess.run(cmd,input=session,text=True,capture_output=True,check=True).stdout.splitlines()
            temporal = "2024-02-29\t23:59:59.123456\t2024-02-29 23:59:59.999999\t"
            assert result == [null_row, "F09F9880\tutf8mb4\t00FF0000\tbinary\t" + temporal + largest + "." + "0" * 28,
                              null_row, "\tutf8mb4\t\tbinary\t" + temporal + smallest], (family,result)
            declaration = "CREATE TEMPORARY TABLE wire_types AS SELECT * FROM " + relation
            session += ("PREPARE wire_types_stmt FROM '" + declaration.replace("'", "''") + "'; "
                        "SET @t=CONVERT(X'F09F9880' USING utf8mb4),@b=X'00FF0000'; "
                        + bindings.replace("EXECUTE typed_rows", "EXECUTE wire_types_stmt") + "SHOW FULL COLUMNS FROM wire_types;")
            info = subprocess.run(cmd,input=session,text=True,capture_output=True,check=True).stdout.splitlines()[-6:]
            actual = [line.split("\t")[:4] for line in info]
            types = (["text","blob"] if family == "MySql" else ["varchar(1)","varbinary(4)"]) + ["date","time(6)","datetime(6)","decimal(57,28)"]
            assert [(row[0],row[1],row[3]) for row in actual] == [(f"c{i}",t,"YES") for i,t in enumerate(types,1)], (family,actual)
            assert actual[0][2].startswith("utf8mb4_") and actual[1][2]=="NULL", (family,actual)
            print(f"{family} preserved UTF-8, binary zeros, empty versus NULL, microseconds and 29-digit decimal range on rebind.")
        for params, rows in samples:
            p = subprocess.run(cmd,input=prepared(series,params),text=True,capture_output=True,check=True)
            actual = [tuple(map(int,r.replace("\t","|").split("|"))) for r in p.stdout.splitlines()]
            assert actual == rows,(family,params,actual,rows)
        p = subprocess.run(cmd,input=prepared(series,(1,3,0)),text=True,capture_output=True)
        assert p.returncode and ("step size cannot equal zero" in p.stderr if postgres else "1242" in p.stderr), (family,p.stderr)
        if not postgres:
            limit = "cte_max_recursion_depth" if family == "MySql" else "max_recursive_iterations"
            p = subprocess.run(cmd,input=prepared(series,(1,3,1),f"SET SESSION {limit}=1; "),text=True,capture_output=True)
            assert p.returncode and "1242" in p.stderr and not p.stdout.strip(),(family,p.stdout,p.stderr)
        p = subprocess.run(cmd,input=prepared(values,values_data),text=True,capture_output=True,check=True)
        assert [r.replace("\t","|").replace("NULL","") for r in p.stdout.splitlines()] == ["4|5","7|","7|"], (family,p.stdout)
        print(f"{family} checked ordered signed series, negative/zero/endpoint cases and duplicate nullable VALUES.")
