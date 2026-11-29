"""Exercise the bounded selection emitted for each database against actual affected rows."""
import sqlite3
import subprocess
import uuid


SCHEMA = """
CREATE TABLE tail_books(category bigint NOT NULL, id bigint NOT NULL, score bigint, mark bigint,
    PRIMARY KEY(category,id));
CREATE TABLE tail_batch(category bigint NOT NULL);
INSERT INTO tail_books VALUES(1,11,NULL,0),(1,12,15,0),(2,11,1,0),(2,13,3,0);
INSERT INTO tail_batch VALUES(1),(1);
"""


def sqlite_tail(sql):
    root = sql / "Sqlite"
    with sqlite3.connect(":memory:") as db:
        db.executescript(SCHEMA)
        db.execute((root / "tail-update.sql").read_text(), {"p0": 0})
        assert db.execute("SELECT COUNT(*) FROM tail_books WHERE mark=70").fetchone()[0] == 0
        db.execute((root / "tail-update.sql").read_text(), {"p0": 2})
        assert db.execute("SELECT category,id FROM tail_books WHERE mark=70 ORDER BY 1,2").fetchall() == [(2,11),(2,13)]
        db.execute((root / "tail-delete.sql").read_text())
        assert db.execute("SELECT category,id FROM tail_books ORDER BY 1,2").fetchall() == [(1,11),(1,12),(2,13)]
    print("SQLite bounded composite identities retained duplicate local IDs, explicit NULL order and LIMIT 0.")


def postgres_tail(sql, psql):
    root = sql / "PostgreSql"
    schema = SCHEMA.replace("CREATE TABLE", "CREATE TEMP TABLE")
    script = schema + f"""
    PREPARE u(integer) AS {(root / "tail-update.sql").read_text()};
    EXECUTE u(0);
    SELECT COUNT(*) FROM tail_books WHERE mark=70;
    EXECUTE u(2);
    SELECT string_agg(category || ':' || id, ',' ORDER BY category,id) FROM tail_books WHERE mark=70;
    {(root / "tail-delete.sql").read_text()};
    SELECT string_agg(category || ':' || id, ',' ORDER BY category,id) FROM tail_books;
    {(root / "tail-joined.sql").read_text()};
    SELECT string_agg(category || ':' || id, ',' ORDER BY category,id) FROM tail_books;
    PREPARE sys(integer) AS {(root / "tail-system.sql").read_text()};
    EXECUTE sys(1);
    SELECT COUNT(*) FROM tail_books;
    """
    result = subprocess.check_output([*psql, "-XqAt", "-v", "ON_ERROR_STOP=1"], input=script, text=True).splitlines()
    assert result == ["0","2:11,2:13","1:11,1:12,2:13","1:12,2:13","1"], result
    print("PostgreSQL verified bounded joined duplicates, composite identities and physical (tableoid,ctid) fallback.")


def mysql_tail(sql, family, container):
    root = sql / family
    client = "mysql" if family == "MySql" else "mariadb"
    cmd = ["docker", "exec", "-i", container, client, "-uroot", "-BN"]
    schema = "korda_tail_" + uuid.uuid4().hex
    subprocess.run(cmd, input="CREATE DATABASE " + schema, text=True, check=True)
    try:
        update = (root / "tail-update.sql").read_text().replace("@p0","?")
        marker = update.replace("'", "''")
        script = SCHEMA + f"""
        PREPARE u FROM '{marker}';
        SET @n=0; EXECUTE u USING @n;
        SELECT COUNT(*) FROM tail_books WHERE mark=70;
        SET @n=2; EXECUTE u USING @n;
        SELECT GROUP_CONCAT(CONCAT(category,':',id) ORDER BY category,id) FROM tail_books WHERE mark=70;
        {(root / "tail-delete.sql").read_text()};
        SELECT GROUP_CONCAT(CONCAT(category,':',id) ORDER BY category,id) FROM tail_books;
        {(root / "tail-joined.sql").read_text()};
        SELECT GROUP_CONCAT(CONCAT(category,':',id) ORDER BY category,id) FROM tail_books;
        """
        rows = subprocess.check_output([*cmd, schema], input=script, text=True).splitlines()
        assert rows == ["0","2:11,2:13","1:11,1:12,2:13","1:12,2:13"], rows
    finally:
        subprocess.run(cmd, input="DROP DATABASE " + schema, text=True, check=True)
    print(f"{family} verified native ordered mutations and bounded joined DELETE via one materialized keyset.")
