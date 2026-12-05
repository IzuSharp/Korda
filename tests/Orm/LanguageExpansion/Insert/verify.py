"""Verify typed INSERT construction and emitted commands on the selected database fixtures."""
import argparse
from contextlib import contextmanager
from pathlib import Path
import platform
import sqlite3
import subprocess
import sys
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
PROJECT = HERE / "Insert.csproj"
sys.path.insert(0, str(HERE.parent))
from native_fixture import published
SCHEMA = """
CREATE TEMPORARY TABLE books(id bigint primary key, sku bigint unique, price bigint);
CREATE TEMPORARY TABLE sparse_table(id bigint primary key, optional_value bigint default 42);
CREATE TEMPORARY TABLE incoming(id bigint, sku bigint, price bigint);
CREATE TEMPORARY TABLE defaults_table(id bigint default 7);
INSERT INTO incoming VALUES(1,10,21),(3,30,300);
"""


def degrees(file):
    rows = []
    for n in range(1, 23):
        fields = ", ".join(f"fields[{i}]" for i in range(n))
        values = ", ".join(f"{i + 1}L" for i in range(n))
        exprs = ", ".join(f"Lit({i + 1})" for i in range(n))
        types = ", ".join(["long"] * n)
        record = f"new Row<{types}>({values})"
        rows.extend([f"var d{n} = Sql.InsertInto(Books).Columns({fields});",
                     f"Verify(d{n}.Values({values}), {n}, true);",
                     f"Verify(d{n}.Values({exprs}), {n}, false);",
                     f"Verify(Sql.InsertInto(Books, {fields}).Values({exprs}), {n}, false);",
                     f"Verify(Sql.InsertInto(Books, {fields}).Values(new IField[] {{ {exprs} }}), {n}, false);",
                     f"Verify(Sql.InsertInto(Books, Sql.Row({fields})).Values(Sql.Row({exprs})), {n}, false);",
                     f"Verify(d{n}.ValuesOfRecords({record}).ValuesOfRecords(new[] {{ {record} }}.AsEnumerable()), {n}, true, 2);",
                     f"Verify(d{n}.ValuesOfRows(Sql.Row({exprs})).ValuesOfRows(new[] {{ Sql.Row({exprs}) }}.AsEnumerable()), {n}, false, 2);",
                     f"Check(((InsertNode)d{n}.Select(Sql.Select({fields}).From(Books)).Node).Source is QuerySource);"])
    file.write_text("""
using Korda.Orm;
internal static partial class Program
{
    static partial void Degrees(Field<long>[] fields, ref bool ran)
    {
        void Verify(Mutation stmt, int degree, bool captured, int count=1)
        {
            var source = (ValuesSource)((InsertNode)stmt.Node).Source!;
            Check(source.Rows.Length == count && source.Rows.All(row => row.Length == degree));
            foreach (var row in source.Rows)
                for (int i = 0; i < degree; i++)
                    if (captured)
                    {
                        var slot = new Param<long>(((ParameterNode)row[i]).Slot, "v", SqlTypes.Int64);
                        Check(stmt.Captured.GetCaptured(slot).Value == i + 1);
                    }
                    else Check(row[i] is LiteralNode { Value: TypedLiteral.IntegerValue n } && n.Value == i + 1);
        }
""" + "\n".join(rows) + "\nran = true;\n}\n}\n")


def verify_mysql_keys(sql, family, run):
    for label, expected in [("conflict-key", "ALICE"), ("unique-key", "Alice"),
                            ("primary-key", "Alice"), ("previous", "Reserved")]:
        statement = (sql / family / (label + ".sql")).read_text()
        rows = run(f"""CREATE TEMPORARY TABLE scores(name varchar(30) CHARACTER SET utf8mb4
                           COLLATE utf8mb4_unicode_ci PRIMARY KEY, score bigint);
                       INSERT INTO scores VALUES('Alice',1);
                       SET @p0='ALICE',@p1='Reserved';
                       {statement};
                       SELECT concat(name,':',score) FROM scores;""")
        assert rows == [expected + ":7"], (family, label, rows)


def database_clients(args):
    clients = {}
    if args.psql:
        clients["postgres"] = (args.psql, None)
    for family, container, client in (("mysql", args.mysql_container, "mysql"), ("mariadb", args.maria_container, "mariadb")):
        if container:
            clients[family] = (["docker", "exec", "-i", container, client, "-uroot", "--database=mysql"], None)
    if args.server:
        from server_fixture import connection
        for family in args.server:
            if family in clients:
                raise ValueError(f"Multiple physical endpoints for {family}")
            clients[family] = connection(family)
    return clients


def result_rows(endpoint, options, statement):
    client, env = endpoint
    return subprocess.check_output([*client, *options], env=env, input=statement, text=True).splitlines()


def verify_sqlite(read, values):
    with sqlite3.connect(":memory:") as db:
        db.executescript(SCHEMA)
        db.execute(read("Sqlite","multi"), {f"p{i}": n for i,n in enumerate(values)})
        db.execute(read("Sqlite","sparse"))
        assert db.execute("SELECT * FROM sparse_table ORDER BY id").fetchall() == [(1,None),(2,5)]
        db.execute(read("Sqlite","upsert"))
        db.execute(read("Sqlite","guarded"))
        db.execute(read("Sqlite","targeted-ignore"))
        assert db.execute(read("Sqlite","returning")).fetchall() == [(9,)]
        db.execute(read("Sqlite","defaults"))
        assert db.execute("SELECT * FROM defaults_table").fetchall() == [(7,)]
        assert db.execute("SELECT id,price FROM books ORDER BY id").fetchall() == [(1,7),(2,200),(3,300),(9,900)]
        db.executescript("""CREATE TABLE scores(name TEXT COLLATE NOCASE UNIQUE, score INTEGER);
                            CREATE TABLE key_updates(name TEXT);
                            CREATE TRIGGER wrote_key AFTER UPDATE OF name ON scores
                            BEGIN INSERT INTO key_updates VALUES(new.name); END;""")
        for label in ("conflict-key", "unique-key", "primary-key", "previous"):
            db.execute("DELETE FROM scores")
            db.execute("INSERT INTO scores VALUES('Alice',1)")
            bindings = {"p0": "ALICE"}
            if label == "previous":
                bindings["p1"] = "Reserved"
            db.execute(read("Sqlite",label), bindings)
            expected = "Reserved" if label == "previous" else "Alice"
            assert db.execute("SELECT name,score FROM scores").fetchone() == (expected,7),label
            assert db.execute("SELECT name FROM key_updates").fetchall() == ([("Reserved",)] if label == "previous" else []),label
    print("SQLite verified physical insert, targeted upsert, SELECT ambiguity, RETURNING and defaults.")


def run_servers(sql, clients, *, include_sqlite=True):
    def read(family, name):
        return (sql / family / (name + ".sql")).read_text()
    values = [1, 10, 100, 2, 20, 200]
    if include_sqlite:
        verify_sqlite(read, values)
    if "postgres" in clients:
        pg = clients["postgres"]
        options = ["-XqAt", "-v", "ON_ERROR_STOP=1"]
        script = SCHEMA + f"""
        PREPARE ins(bigint,bigint,bigint,bigint,bigint,bigint) AS {read("PostgreSql","multi")};
        EXECUTE ins(1,10,100,2,20,200);
        {read("PostgreSql","sparse")};
        SELECT id,coalesce(optional_value,-1) FROM sparse_table ORDER BY id;
        {read("PostgreSql","upsert")};
        {read("PostgreSql","guarded")};
        {read("PostgreSql","targeted-ignore")};
        {read("PostgreSql","returning")};
        {read("PostgreSql","defaults")};
        SELECT id FROM defaults_table;
        SELECT id,price FROM books ORDER BY id;
        """
        rows = result_rows(pg, options, script)
        assert rows == ["1|-1", "2|5", "9", "7", "1|7", "2|200", "3|300", "9|900"], rows
        for label in ("conflict-key", "unique-key", "primary-key", "previous"):
            statement = read("PostgreSql", label)
            script = f"""CREATE TEMP TABLE scores("NAME" text PRIMARY KEY DEFAULT 'seed',name text,score bigint);
                         INSERT INTO scores VALUES('seed','Alice',1);
                         PREPARE protected(text) AS {statement};
                         EXECUTE protected('ALICE');
                         SELECT "NAME",name,score FROM scores;"""
            rows = result_rows(pg, options, script)
            assert rows == ["seed|ALICE|7"], (label, rows)
        print("PostgreSQL verified captured rows, targeted upsert, SELECT, RETURNING and defaults.")
    for family in ("MySql", "MariaDb"):
        endpoint = clients.get(family.lower())
        if endpoint is None:
            continue
        script = SCHEMA + "SET " + ",".join(f"@p{i}={n}" for i,n in enumerate(values)) + ";\n"
        script += read(family, "sparse") + "; SELECT id,coalesce(optional_value,-1) FROM sparse_table ORDER BY id;\n"
        script += read(family, "multi") + ";\n" + read(family, "upsert") + ";\n" + read(family, "defaults") + ";\n"
        if family == "MariaDb":
            script += read(family,"returning") + ";\n"
        script += "SELECT id FROM defaults_table; SELECT id,price FROM books ORDER BY id;"
        def run_sql(statement):
            return result_rows(endpoint, ["-BN"], statement)
        rows = run_sql(script)
        expected = ["7","1\t7","2\t200"]
        if family == "MariaDb":
            expected = ["9",*expected,"9\t900"]
        assert rows == ["1\t-1","2\t5",*expected], rows
        verify_mysql_keys(sql, family, run_sql)
        if family == "MariaDb":
            for option, expected in [("all","11\t110\t1100"), ("fields","1100\t110"), ("identity","11")]:
                statements = (SCHEMA + read(family,"store-insert-"+option) + "; " +
                              read(family,"store-delete-"+option) + "; SELECT COUNT(*) FROM books;")
                rows = run_sql(statements)
                assert rows == [expected,expected,"0"],(option,rows)
            print("MariaDB verified INSERT and DELETE RETURNING all columns, ordered fields and declared identity.")
        print(f"{family} verified VALUES, its native incoming-row reference, defaults and returning policy.")


@contextmanager
def emitted():
    with tempfile.TemporaryDirectory(prefix="korda-insert-degree-") as generated:
        cases = Path(generated) / "degrees.cs"
        degrees(cases)
        with published(PROJECT, properties=[f"-p:InsertDegreeCases={cases}"]) as (work, binary):
            sql = work / "sql"
            ready = work / "emitted"
            if not ready.exists():
                subprocess.run([binary, sql], cwd=ROOT, check=True)
                ready.touch()
            yield sql


def run():
    parser = argparse.ArgumentParser()
    parser.add_argument("--server", choices=("postgres", "mysql", "mariadb"), action="append",
                        help="Run against the selected KORDA_TEST_<FAMILY> database endpoint")
    parser.add_argument("--mysql-container")
    parser.add_argument("--maria-container")
    parser.add_argument("--psql", nargs=argparse.REMAINDER)
    args = parser.parse_args()
    clients = database_clients(args)
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("INSERT requires a Linux x64 Native AOT consumer.")
    with emitted() as sql:
        run_servers(sql, clients)
    bad = subprocess.run(["dotnet","build",PROJECT,"-c","Release","-p:CheckRejectedInsert=true"],
                         cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    errors = [line for line in bad.stdout.splitlines() if ": error " in line]
    if bad.returncode == 0 or not errors or any("Rejected.cs" not in line for line in errors) or any(
            f"Rejected.cs({line}," not in bad.stdout for line in (6,8,10)):
        raise SystemExit(bad.stdout)
    print("Compiler rejected mismatched INSERT values, row expressions and SELECT carriers.")


if __name__ == "__main__":
    run()
