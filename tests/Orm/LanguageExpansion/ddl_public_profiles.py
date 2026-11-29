"""Exercise public Korda DDL adapters without adding Java declarations to the census."""

import sqlite3


def verify_public_adapters(family, directory, execute=None, prefix=None, namespace=None):
    if family not in {"Sqlite", "PostgreSql"}:
        return
    deferred = (directory / (family + ".deferred.sql")).read_text().strip()
    create_parent = "CREATE TABLE ddl_owner_table(id integer primary key)"
    if family == "Sqlite":
        with sqlite3.connect(":memory:") as db:
            db.execute("PRAGMA foreign_keys=ON")
            db.execute(create_parent)
            db.execute(deferred)
            db.execute("INSERT INTO ddl_deferred VALUES (3)")
            db.execute("INSERT INTO ddl_owner_table VALUES (3)")
            db.commit()
            assert db.execute("SELECT id FROM ddl_deferred").fetchone() == (3,)
        return

    owned_schema, seq, with_data, no_data, database, schema, *objects = (directory / (family + ".public.sql")).read_text().splitlines()
    # Commenting on the server's existing database would alter shared fixtures.
    # Use a freshly created standalone database alongside the transaction-local schema.
    temporary_database = "dda_" + namespace[-20:]
    execute("CREATE DATABASE " + temporary_database + ";")
    try:
        sql = [prefix, create_parent + ";", owned_schema.replace("ddl_owner_schema", namespace + "_owner") + ";",
               f"SELECT pg_get_userbyid(nspowner) FROM pg_namespace WHERE nspname='{namespace}_owner';",
               seq + ";", "SELECT pg_get_serial_sequence('ddl_owner_table', 'id')::regclass::text;",
               with_data + ";", no_data + ";", "SELECT string_agg(matviewname || '/' || ispopulated::int, ',' ORDER BY matviewname) "
                                               "FROM pg_matviews WHERE schemaname=current_schema();",
               deferred + ";", "INSERT INTO ddl_deferred VALUES(3);", "INSERT INTO ddl_owner_table VALUES(3);",
               "SET CONSTRAINTS ALL IMMEDIATE;", "SELECT id FROM ddl_deferred;",
               database.replace("ddl_database_token", temporary_database) + ";",
               f"SELECT shobj_description(oid, 'pg_database') FROM pg_database WHERE datname='{temporary_database}';",
               schema.replace("ddl_namespace_token", namespace) + ";",
               "SELECT obj_description(current_schema()::regnamespace, 'pg_namespace');",
               "CREATE DOMAIN ddl_cd AS integer;", "CREATE TYPE ddl_ct AS ENUM ('x');",
               "CREATE INDEX ddl_ci ON ddl_owner_table(id);",
               "CREATE FUNCTION ddl_cf(integer) RETURNS integer LANGUAGE SQL AS 'SELECT $1';",
               "CREATE PROCEDURE ddl_cp(integer) LANGUAGE sql AS 'SELECT 1';", *(item + ";" for item in objects),
               "SELECT obj_description('ddl_cd'::regtype, 'pg_type');", "SELECT obj_description('ddl_ct'::regtype, 'pg_type');",
               "SELECT obj_description('ddl_ci'::regclass, 'pg_class');",
               "SELECT obj_description('ddl_owned_sequence'::regclass, 'pg_class');",
               "SELECT obj_description('ddl_cf(integer)'::regprocedure, 'pg_proc');",
               "SELECT obj_description('ddl_cp(integer)'::regprocedure, 'pg_proc');", "ROLLBACK;"]
        rows = execute("\n".join(sql))
        assert rows == ["postgres", "ddl_owned_sequence", "ddl_no_data/0,ddl_with_data/1", "3", "database",
                        "schema", "domain", "type", "index", "sequence", "function", "procedure"], rows
    finally:
        execute("DROP DATABASE " + temporary_database + ";")
