#!/usr/bin/env python3
"""Verify row assignment carriers and native grammar in a Linux x64 AOT consumer."""
import argparse
from pathlib import Path
import platform
import sqlite3
import subprocess
import tempfile
import sys

ROOT = Path(__file__).resolve().parents[3]
PROJECT = ROOT / "tests/Orm/LanguageExpansion/UpdateRows/UpdateRows.csproj"


sys.path.insert(0, str(PROJECT.parent))
from tail_servers import mysql_tail, postgres_tail, sqlite_tail


def degrees(file):
    cases = []
    for n in range(1, 23):
        fields = ", ".join(f"columns[{i}]" for i in range(n))
        cases.extend([f"Verify(update.Set(Sql.Row({fields}), Sql.Row({fields})), {n}, false);",
                      f"Verify(update.Set(Sql.Row({fields}), Sql.Select({fields})), {n}, true);"])
    file.write_text("""
using Korda.Orm;
internal static partial class Program
{
    static partial void Degrees(Field<long>[] columns, ref bool ran)
    {
        var update = Sql.Update(Books);
        void Verify(UpdateBuilder stmt, int degree, bool query)
        {
            var assignment = (RowAssignmentNode)((UpdateNode)stmt.Node).Assignments.Single();
            Check(assignment.Target.Items.Length == degree && (assignment.Value is QueryNode) == query);
            DmlValidator.Validate(stmt.AllRows().Node, [], "Degrees");
        }
""" + "\n".join(cases) + "\nran = true;\n}\n}\n")


def sqlite(sql):
    def read(name):
        return (sql / "Sqlite" / (name + ".sql")).read_text()
    with sqlite3.connect(":memory:") as db:
        db.executescript("""
        CREATE TABLE books(id INTEGER, a INTEGER, b INTEGER, c INTEGER);
        CREATE TABLE incoming(id INTEGER, x INTEGER, y INTEGER);
        INSERT INTO books VALUES (1, 4, 9, 0), (2, 3, 2, 0);
        INSERT INTO incoming VALUES (1, 41, 42);
        """)
        db.execute(read("swap"), {"p0": 8, "p1": 1})
        assert db.execute("SELECT a,b,c FROM books WHERE id=1").fetchone() == (9, 4, 8)
        db.execute(read("bound"), {"p0": 3, "p1": 4})
        assert db.execute("SELECT a,b FROM books ORDER BY id").fetchall() == [(3, 4), (3, 4)]
        db.execute(read("correlated"))
        assert db.execute("SELECT a,b FROM books ORDER BY id").fetchall() == [(41, 42), (None, None)]
        db.execute("INSERT INTO incoming VALUES (1,101,102)")
        db.execute(read("multi"))
        assert db.execute("SELECT a,b FROM books ORDER BY id").fetchall() == [(41, 42), (41, 42)]
        db.execute(read("filter-update"))
        assert db.execute("SELECT id,c FROM books ORDER BY id").fetchall() == [(1, 89), (2, 0)]
        db.execute(read("filter-delete"))
        assert db.execute("SELECT id FROM books").fetchall() == [(1,)]
        db.execute(read("source-update"))
        assert db.execute("SELECT c FROM books").fetchall() == [(99,)]
    print("SQLite", sqlite3.sqlite_version, "verified old-row swap, positional binds, empty and multi-row subqueries.")


def postgres(sql, psql):
    def read(name):
        return (sql / "PostgreSql" / (name + ".sql")).read_text()
    sqltext = f"""
    CREATE TEMP TABLE books(id integer, a bigint, b bigint, c bigint);
    CREATE TEMP TABLE incoming(id integer, x bigint, y bigint);
    INSERT INTO books VALUES (1,4,9,0),(2,3,2,0);
    INSERT INTO incoming VALUES (1,41,42);
    PREPARE swap(bigint,integer) AS {read("swap")};
    EXECUTE swap(8,1);
    DO $$ BEGIN IF (SELECT (a,b,c) IS DISTINCT FROM (9::bigint,4::bigint,8::bigint) FROM books WHERE id=1)
        THEN RAISE EXCEPTION 'old row'; END IF; END $$;
    PREPARE bound(bigint,bigint) AS {read("bound")};
    EXECUTE bound(3,4);
    DO $$ BEGIN IF EXISTS(SELECT FROM books WHERE (a,b) IS DISTINCT FROM (3::bigint,4::bigint))
        THEN RAISE EXCEPTION 'bind layout'; END IF; END $$;
    {read("correlated")};
    DO $$ BEGIN IF (SELECT (a,b) IS DISTINCT FROM (41::bigint,42::bigint) FROM books WHERE id=1)
        OR EXISTS(SELECT FROM books WHERE id=2 AND (a IS NOT NULL OR b IS NOT NULL))
        THEN RAISE EXCEPTION 'correlation and empty'; END IF; END $$;
    INSERT INTO incoming VALUES (1,101,102);
    DO $$ BEGIN {read("multi")}; RAISE EXCEPTION 'missing SQLSTATE 21000';
        EXCEPTION WHEN cardinality_violation THEN NULL; END $$;
    DO $$ BEGIN IF EXISTS(SELECT FROM books WHERE id=2 AND (a IS NOT NULL OR b IS NOT NULL))
        THEN RAISE EXCEPTION 'non-atomic cardinality failure'; END IF; END $$;
    {read("filter-update")};
    DO $$ BEGIN IF (SELECT c FROM books WHERE id=1) <> 89 OR (SELECT c FROM books WHERE id=2) <> 0
        THEN RAISE EXCEPTION 'mutation predicate scope'; END IF; END $$;
    {read("filter-delete")};
    DO $$ BEGIN IF (SELECT array_agg(id ORDER BY id) FROM books) IS DISTINCT FROM ARRAY[1]
        THEN RAISE EXCEPTION 'mutation delete rows'; END IF; END $$;
    {read("source-update")};
    DO $$ BEGIN IF (SELECT c FROM books) IS DISTINCT FROM 99 THEN RAISE EXCEPTION 'declared source update'; END IF; END $$;
    {read("source-delete")};
    DO $$ BEGIN IF EXISTS(SELECT FROM books) THEN RAISE EXCEPTION 'declared source delete'; END IF; END $$;
    """
    subprocess.run([*psql, "-Xq", "-v", "ON_ERROR_STOP=1"], input=sqltext, text=True, check=True)
    print("PostgreSQL verified old-row and empty-row semantics, ordered bind slots, and SQLSTATE 21000.")


def mysql_family(sql, family, container):
    client = "mysql" if family == "MySql" else "mariadb"

    def read(name):
        return (sql / family / (name + ".sql")).read_text()

    statements = f"""
    CREATE TEMPORARY TABLE books(id integer, a bigint, b bigint, c bigint);
    CREATE TEMPORARY TABLE incoming(id integer, x bigint, y bigint);
    INSERT INTO books VALUES (1,4,9,0),(2,3,2,0);
    INSERT INTO incoming VALUES (1,41,42);
    {read("constant")};
    SELECT GROUP_CONCAT(CONCAT(a, ',', b) ORDER BY id) FROM books;
    SET @p0=3, @p1=4;
    {read("bound")};
    SELECT GROUP_CONCAT(CONCAT(a, ',', b) ORDER BY id) FROM books;
    {read("scalar")};
    SELECT id, IFNULL(a,-1), b FROM books ORDER BY id;
    {read("filter-update")};
    SELECT id,c FROM books ORDER BY id;
    {read("filter-delete")};
    SELECT id FROM books;
    {read("source-update")};
    SELECT c FROM books;
    {read("source-delete")};
    SELECT COUNT(*) FROM books;
    """
    result = subprocess.check_output(["docker", "exec", "-i", container, client, "-uroot", "-BN", "mysql"],
                                     input=statements, text=True)
    assert result.splitlines() == ["7,8,7,8", "3,4,3,4", "1\t41\t4", "2\t-1\t4", "1\t89", "2\t0", "1", "99", "0"], result
    print(f"{family} verified safe scalar lowering, source cardinality, zero rows and named slots.")


def run():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mysql-container", help="disposable MySQL 8.4 container with local root access")
    parser.add_argument("--maria-container", help="disposable MariaDB 11.8 container with local root access")
    parser.add_argument("--psql", nargs=argparse.REMAINDER, help="psql command including any docker arguments")
    args = parser.parse_args()
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("UPDATE row verification requires Linux x64.")
    with tempfile.TemporaryDirectory(prefix="korda-update-rows-") as temp:
        folder = Path(temp)
        source, sql, out = folder / "degrees.cs", folder / "sql", folder / "publish"
        degrees(source)
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true",
                        "-p:UpdateDegreeCases=" + str(source), "-o", out], cwd=ROOT, check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql], cwd=ROOT, check=True)
        sqlite(sql)
        sqlite_tail(sql)
        if args.mysql_container:
            mysql_family(sql, "MySql", args.mysql_container)
            mysql_tail(sql, "MySql", args.mysql_container)
        if args.maria_container:
            mysql_family(sql, "MariaDb", args.maria_container)
            mysql_tail(sql, "MariaDb", args.maria_container)
        if args.psql:
            postgres(sql, args.psql)
            postgres_tail(sql, args.psql)
    bad = subprocess.run(["dotnet", "build", PROJECT, "-c", "Release", "-p:CheckRejectedUpdate=true"],
                         cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    errors = [line for line in bad.stdout.splitlines() if ": error " in line]
    if bad.returncode == 0 or not errors or any("Rejected.cs" not in line for line in errors) or any(
            f"Rejected.cs({line}," not in bad.stdout for line in (6, 8)):
        raise SystemExit(bad.stdout)
    print("Compiler rejected mismatched value rows and SELECT result carriers.")


if __name__ == "__main__":
    run()
