"""Verify conditional, replacement and dependency semantics of view definitions."""

import sqlite3


def verify_view_options(family, directory, execute=None, prefix=None):
    cmds = (directory / (family + ".view-options.sql")).read_text().splitlines()
    if family == "Sqlite":
        create, same, drop = cmds
        with sqlite3.connect(":memory:") as db:
            db.execute(create)
            db.execute(same)
            assert db.execute("SELECT n FROM ddl_profile_v").fetchall() == [(1,)]
            db.execute(drop)
            db.execute(drop)
        return
    if family == "PostgreSql":
        create, if_new, as_two, replace, rename, restrict, recreate, cascade, materialized, rename_m, drop_m, drop = cmds
        sql = [prefix, create + ";", if_new + ";", "SELECT n FROM ddl_profile_v;", as_two + ";",
               "SELECT n FROM ddl_profile_v;", replace + ";", rename + ";",
               "SELECT n FROM ddl_profile_renamed;", restrict + ";", recreate + ";",
               "CREATE VIEW ddl_dep AS SELECT * FROM ddl_profile_v;", cascade + ";",
               "SELECT to_regclass('ddl_dep') IS NULL;", materialized + ";", materialized + ";", rename_m + ";",
               "SELECT n FROM ddl_profile_mv;", drop_m + ";", drop_m + ";", drop + ";", "ROLLBACK;"]
        expected = ["1", "2", "2", "t", "1"]
    elif family == "MariaDb":
        create, as_two, replace, same, rename, drop_renamed, drop = cmds
        sql = [prefix, create + ";", "DELIMITER //", as_two + "//", "DELIMITER ;",
               "SELECT n FROM ddl_profile_v;", replace + ";", same + ";", rename + ";", rename + ";",
               "SELECT n FROM ddl_profile_renamed;", drop_renamed + ";", drop + ";"]
        expected = ["2", "2"]
    else:
        *creates, drop = cmds
        sql = [prefix, *(x + ";" for x in creates), "SELECT n FROM ddl_profile_v;", drop + ";", drop + ";"]
        expected = ["2"]
    assert execute("\n".join(sql)) == expected
