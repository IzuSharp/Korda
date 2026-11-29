"""Exercise session settings and anonymous blocks on each live profile."""


def verify_controls(family, directory, namespace, execute, prefix):
    def fixtures(suffix):
        return (directory / (family + suffix)).read_text().splitlines()

    postgres = family == "PostgreSql"
    select_namespace = "SELECT current_schema();" if postgres else "SELECT DATABASE();"
    schema, catalog, setting = fixtures(".settings.sql")
    sql = [prefix, schema.replace("ddl_namespace_token", namespace) + ";", select_namespace,
           catalog.replace("ddl_namespace_token", namespace) + ";", select_namespace, setting + ";"]
    if postgres:
        empty, block = fixtures(".block.sql")
        sql += ["SELECT current_setting('application_name');", empty + ";", block + ";",
                "SELECT current_setting('application_name');", "SELECT id FROM ddl_block_table;", fixtures(".generated-delimiter.sql")[0] + ";",
                "SELECT current_setting('application_name');", "ROLLBACK;"]
        assert execute("\n".join(sql)) == [namespace, namespace, "ddl session", "block $$ $korda1$ token", "it's $$ and $korda1$", "generated tag"]
        return
    sql.append("SELECT @@sql_safe_updates;")
    if family == "MariaDb":
        empty, block = fixtures(".block.sql")
        sql += ["DELIMITER //", empty + "//", block + "//", "DELIMITER ;", "SELECT count(*) FROM ddl_block_table;"]
    prepared, = fixtures(".prepared-setting.sql")
    sql += ["PREPARE s FROM '" + prepared.replace("'", "''") + "';", "SET @setting = 0;",
            "EXECUTE s USING @setting;", "SELECT @@sql_safe_updates;", "DEALLOCATE PREPARE s;"]
    expected = [namespace, namespace, "1"] + (["0"] if family == "MariaDb" else []) + ["0"]
    assert execute("\n".join(sql)) == expected
