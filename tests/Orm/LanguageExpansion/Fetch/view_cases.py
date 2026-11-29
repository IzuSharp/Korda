"""Check opt-in view writes against the actual generated DDL."""
import sqlite3
import subprocess
import uuid


def sqlite_views(out):
    with sqlite3.connect(":memory:") as db:
        db.executescript("CREATE TABLE pages(v INTEGER); INSERT INTO pages VALUES (1),(2),(2);")
        for name in ("readonly_view", "readonly_distinct"):
            db.execute((out / (name + ".sql")).read_text())
            rows = [r[0] for r in db.execute("SELECT v FROM " + name + " ORDER BY v")]
            assert rows == ([1, 2, 2] if name == "readonly_view" else [1, 2])
            try:
                db.execute("UPDATE " + name + " SET v=3")
            except sqlite3.OperationalError as error:
                assert "view" in str(error), str(error)
            else:
                raise AssertionError("SQLite allowed writes through the newly declared read-only view.")


def server_views(family, client, out):
    ns = "korda_view_" + uuid.uuid4().hex
    postgres = family == "PostgreSql"
    commands = [(out / (name + ".sql")).read_text() for name in ("readonly_view", "readonly_distinct", "check_view")]

    def call(sql, failure=None):
        p = subprocess.run(client, input=sql, capture_output=True, text=True)
        if failure:
            assert p.returncode and any(msg in p.stderr for msg in failure), (family, p.returncode, p.stderr)
        else:
            assert p.returncode == 0, (family, sql, p.stderr)
        return p.stdout.splitlines()

    if postgres:
        # One rollback-only transaction, with negative statements in savepoint-protected PL/pgSQL blocks.
        program = [f"BEGIN; CREATE SCHEMA {ns}; SET search_path TO {ns}", "CREATE TABLE pages(v INTEGER)",
                   "INSERT INTO pages VALUES (1),(2),(2)", *commands, "SELECT v FROM readonly_view ORDER BY v",
                   "SELECT v FROM readonly_distinct ORDER BY v", "INSERT INTO check_view VALUES (5)"]
        for stmt, state in [("UPDATE readonly_view SET v=0", "55000"), ("INSERT INTO readonly_distinct VALUES(4)", "55000"),
                            ("UPDATE check_view SET v=-1", "44000")]:
            program.append(f"DO $$ BEGIN {stmt}; RAISE EXCEPTION 'unexpected successful write'; EXCEPTION WHEN SQLSTATE '{state}' THEN NULL; END $$")
        assert call(";\n".join([*program, "SELECT v FROM pages ORDER BY v", "ROLLBACK;"])) == ["1","2","2","1","2","1","2","2","5"]
        return

    prefix = f"USE {ns}; "
    call(f"CREATE DATABASE {ns};")
    try:
        call(prefix + "CREATE TABLE pages(v INTEGER); INSERT INTO pages VALUES (1),(2),(2); " + ";\n".join(commands) + ";")
        assert call(prefix + "SELECT v FROM readonly_view ORDER BY v; SELECT v FROM readonly_distinct ORDER BY v;") == ["1","2","2","1","2"]
        call(prefix + "UPDATE readonly_view SET v=0;", ["1288"])
        call(prefix + "INSERT INTO readonly_distinct VALUES (4);", ["1471", "1288"])
        call(prefix + "INSERT INTO check_view VALUES (5);")
        call(prefix + "UPDATE check_view SET v=-1;", ["1369"])
        assert call(prefix + "SELECT v FROM pages ORDER BY v;") == ["1","2","2","5"]
    finally:
        call(f"DROP DATABASE {ns};")
