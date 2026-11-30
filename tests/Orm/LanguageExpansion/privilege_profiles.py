"""Inspect the installed table privileges and comments after typed DDL."""


def verify_comments_and_privileges(family, directory, namespace, execute, prefix):
    def fixture(suffix):
        return (directory / (family + suffix)).read_text().splitlines()

    postgres = family == "PostgreSql"
    comment, clear, *other_comments = fixture(".comments.sql")
    grant, revoke, grant_role, *additional = fixture(".privileges.sql")
    # Each fixture run owns unique principals. PostgreSQL rolls them back with
    # the schema. MySQL/MariaDB users and roles live outside its database.
    user = "du_" + namespace[-20:]
    role = "dr_" + namespace[-20:]
    replace = lambda sql: sql.replace("ddl_user_token", user).replace("ddl_role_token", role) + ";"
    read_comment = ("SELECT coalesce(obj_description('ddl_grant_table'::regclass,'pg_class'), '(empty)');"
                    if postgres else "SELECT if(table_comment='', '(empty)', table_comment) FROM information_schema.tables "
                                     "WHERE table_schema=DATABASE() AND table_name='ddl_grant_table';")
    sql = [prefix, "CREATE TABLE ddl_grant_table(id integer);", comment + ";", read_comment, clear + ";", read_comment]
    expected = ["reader's note", "(empty)"]
    if postgres:
        col, view, materialized = other_comments
        public_grant, public_revoke, option = additional
        sql += ["CREATE ROLE " + user + ";", "CREATE ROLE " + role + ";",
                col + ";", "SELECT col_description('ddl_grant_table'::regclass, 1);",
                "CREATE VIEW ddl_v AS SELECT id FROM ddl_grant_table;", view + ";",
                "SELECT obj_description('ddl_v'::regclass, 'pg_class');",
                "CREATE MATERIALIZED VIEW ddl_m AS SELECT id FROM ddl_grant_table;", materialized + ";",
                "SELECT obj_description('ddl_m'::regclass, 'pg_class');", replace(grant), replace(grant_role),
                f"SELECT has_table_privilege('{user}', 'ddl_grant_table', 'SELECT WITH GRANT OPTION');",
                replace(option), f"SELECT has_table_privilege('{user}', 'ddl_grant_table', 'SELECT WITH GRANT OPTION'),"
                                 f"has_table_privilege('{user}', 'ddl_grant_table', 'UPDATE WITH GRANT OPTION');",
                replace(revoke), f"SELECT has_table_privilege('{role}', 'ddl_grant_table', 'SELECT'),"
                                  f"has_table_privilege('{user}', 'ddl_grant_table', 'SELECT');",
                replace(public_grant), f"SELECT has_table_privilege('{user}', 'ddl_grant_table', 'INSERT');",
                replace(public_revoke), f"SELECT has_table_privilege('{user}', 'ddl_grant_table', 'INSERT');",
                "ROLLBACK;"]
        assert execute("\n".join(sql)) == expected + ["one id", "view", "materialized", "t", "f|t", "t|f", "t", "f"]
        return

    # Inspect TABLE_PRIVILEGES so a non-existent principal or a wrong scope
    # cannot pass by virtue of a successful SQL parse.
    try:
        execute("CREATE USER " + user + "; CREATE ROLE " + role + ";")
        inspect = ("SELECT group_concat(concat(privilege_type,'/',is_grantable) ORDER BY privilege_type) "
                   "FROM information_schema.table_privileges WHERE table_schema=DATABASE() AND table_name='ddl_grant_table' "
                   "AND privilege_type IN ('SELECT','UPDATE') AND grantee LIKE '%" + user + "%';")
        sql += [replace(grant), inspect, replace(grant_role),
                "SELECT count(*) FROM information_schema.table_privileges WHERE table_schema=DATABASE() AND "
                "table_name='ddl_grant_table' AND privilege_type='SELECT' AND grantee LIKE '%" + role + "%';",
                replace(revoke), inspect]
        if family == "MariaDb":
            public_grant, public_revoke = additional
            test_public = ("SELECT count(*) FROM information_schema.table_privileges WHERE table_schema=DATABASE() "
                           "AND table_name='ddl_grant_table' AND privilege_type='INSERT';")
            sql += [replace(public_grant), test_public, replace(public_revoke), test_public]
        rows = execute("\n".join(sql))
        assert rows == expected + ["SELECT/YES,UPDATE/YES", "1", "NULL"] + (["1", "0"] if additional else []), (family, rows)
    finally:
        execute("DROP USER IF EXISTS " + user + "; DROP ROLE IF EXISTS " + role + ";")
