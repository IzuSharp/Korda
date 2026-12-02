"""Execute ordered composite references, referential actions and enforcement."""

import sqlite3


def verify_constraints(family, directory, execute=None, prefix=None):
    def read(suffix):
        return (directory / (family + suffix)).read_text().splitlines()

    pg = family == "PostgreSql"
    lite = family == "Sqlite"
    sql = []
    expected = []

    def modify(statement):
        """A failed restricted change must preserve the original row."""
        if pg:
            return "DO $$ BEGIN " + statement + "; EXCEPTION WHEN integrity_constraint_violation THEN NULL; END $$"
        if lite:
            return statement
        op, rest = statement.split(" ", 1)
        return op + " IGNORE " + rest

    def expect(query, value):
        sql.append(query)
        expected.append(str(value))

    widths = list(range(1, 24)) + [32, 33]
    widths = [w for w in widths if w <= (16 if family == "MySql" else 2000 if lite else 32)]
    keys = read(".key-width.sql")
    assert len(keys) == 2 * len(widths)
    for degree, parent, child in zip(widths, keys[::2], keys[1::2], strict=True):
        sql += [parent, child]
        values = ",".join(str(i) for i in range(1, degree + 1))
        sql += ["INSERT INTO ddl_wide_parent VALUES (" + values + ")",
                "INSERT INTO ddl_wide_child VALUES (" + values + ")"]
        expect("SELECT c" + str(degree) + " FROM ddl_wide_child", degree)
        sql += ["DROP TABLE ddl_wide_child", "DROP TABLE ddl_wide_parent"]

    sql += ["CREATE TABLE ddl_fk_p(id INTEGER PRIMARY KEY)", "INSERT INTO ddl_fk_p VALUES (1),(2)"]
    if family not in {"MySql", "MariaDb"}:
        sql += [read(".implicit-fk.sql")[0], "INSERT INTO ddl_implicit_fk VALUES(2)",
                modify("INSERT INTO ddl_implicit_fk VALUES (999)")]
        expect("SELECT count(*) FROM ddl_implicit_fk", 1)
        sql.append("DROP TABLE ddl_implicit_fk")

    actions = ["NoAction", "Restrict", "Cascade", "SetNull", "SetDefault"]
    if family in {"MySql", "MariaDb"}: actions.remove("SetDefault")
    for action, command in zip(actions, read(".key-actions.sql"), strict=True):
        sql += [command, "INSERT INTO ddl_fk_c VALUES (2)", modify("UPDATE ddl_fk_p SET id=3 WHERE id=2")]
        expect("SELECT coalesce(max(id),-1) FROM ddl_fk_c", {"Cascade": 3, "SetNull": -1, "SetDefault": 1}.get(action, 2))
        sql += ["DELETE FROM ddl_fk_c", "DELETE FROM ddl_fk_p WHERE id <> 1", "INSERT INTO ddl_fk_p VALUES(2)",
                "INSERT INTO ddl_fk_c VALUES(2)", modify("DELETE FROM ddl_fk_p WHERE id=2")]
        expect("SELECT count(*) FROM ddl_fk_c", 0 if action == "Cascade" else 1)
        expect("SELECT coalesce(max(id),-1) FROM ddl_fk_c", {"Cascade": -1, "SetNull": -1, "SetDefault": 1}.get(action, 2))
        sql += ["DROP TABLE ddl_fk_c", "DELETE FROM ddl_fk_p WHERE id <> 1", "INSERT INTO ddl_fk_p VALUES(2)"]

    unique, enforced, *disabled = read(".enforcement.sql")
    for ddl, count in [(unique, 1), (enforced, 0)]:
        sql += [ddl, modify("INSERT INTO ddl_check VALUES (1)"), modify("INSERT INTO ddl_check VALUES (1)")]
        expect("SELECT count(*) FROM ddl_check", count)
        sql.append("DROP TABLE ddl_check")
    if disabled:
        sql += [disabled[0], "INSERT INTO ddl_check VALUES(1)"]
        expect("SELECT count(*) FROM ddl_check", 1)
        sql.append("DROP TABLE ddl_check")
    if pg:
        sql += [disabled[1], "INSERT INTO ddl_fk_c VALUES(999)"]
        expect("SELECT id FROM ddl_fk_c", 999)
    if lite:
        with sqlite3.connect(":memory:") as db:
            db.execute("PRAGMA foreign_keys=ON")
            rows = []
            for query in sql:
                try:
                    result = db.execute(query)
                except sqlite3.IntegrityError:
                    if query not in {"INSERT INTO ddl_implicit_fk VALUES (999)", "INSERT INTO ddl_check VALUES (1)",
                                     "UPDATE ddl_fk_p SET id=3 WHERE id=2", "DELETE FROM ddl_fk_p WHERE id=2"}:
                        raise
                    continue
                if result.description:
                    rows.extend(str(row[0]) for row in result)
    else:
        rows = execute("\n".join([prefix, *(s + ";" for s in sql), "ROLLBACK;" if pg else ""]))
    assert rows == expected, (family, rows, expected)
