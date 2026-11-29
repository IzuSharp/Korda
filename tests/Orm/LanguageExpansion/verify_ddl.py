"""Compile the DDL surface and execute its immutable state and scope fixtures under Native AOT."""
from pathlib import Path
import os
import shlex
import sqlite3
import uuid
import platform
import re
import subprocess
import tempfile

from control_profiles import verify_controls
from privilege_profiles import verify_comments_and_privileges
from sequence_profiles import verify_sequence_options
from view_profiles import verify_view_options
from constraint_profiles import verify_constraints
from ddl_public_profiles import verify_public_adapters

import table_profile_checks

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Ddl/Korda.Orm.Ddl.Tests.csproj"


def transaction_sequence(controls):
    begin, save, rewind, release, commit, rollback = controls
    return ["CREATE TEMPORARY TABLE ddl_tx (n INTEGER)", "INSERT INTO ddl_tx VALUES (1)", begin,
            "INSERT INTO ddl_tx VALUES (2)", save, "INSERT INTO ddl_tx VALUES (3)", rewind, release, commit,
            begin, "INSERT INTO ddl_tx VALUES (4)", rollback, "SELECT n FROM ddl_tx ORDER BY n"]


def foreign_key_sql(statements):
    parent, child, drop_child, drop_parent = statements
    return [parent, child, "INSERT INTO ddl_parent VALUES (1)", "INSERT INTO ddl_child VALUES (1)",
            "DELETE FROM ddl_parent WHERE id=1", "SELECT count(*) FROM ddl_child", drop_child, drop_parent]


def sqlite_cases(statements, controls, raw_view, foreign, index_model, table_model, view_model):
    with sqlite3.connect(":memory:") as db:
        db.execute("PRAGMA foreign_keys=ON")
        src, view, drop, drop_src = view_model
        db.execute(src)
        db.execute("INSERT INTO ddl_view_src VALUES (4),(7),(9)")
        db.execute(view)
        assert db.execute("SELECT amount FROM ddl_model_view ORDER BY amount").fetchall() == [(7,), (9,)]
        db.execute(drop)
        db.execute(drop_src)
        db.execute(table_model[0])
        assert db.execute("SELECT wr FROM pragma_table_list WHERE name='ddl_model_storage'").fetchone() == (1,)
        db.execute(table_model[1])
        create_table, create_index, drop_index = index_model
        db.execute(create_table)
        db.execute(create_index)
        assert db.execute("SELECT name, desc FROM pragma_index_xinfo('ddl_mixed') WHERE key=1 ORDER BY seqno").fetchall() == [
            ("a", 1), ("b", 0), ("c", 0)]
        assert "IS NOT NULL" in db.execute("SELECT sql FROM sqlite_schema WHERE name='ddl_mixed'").fetchone()[0]
        db.execute(drop_index)
        db.execute("DROP TABLE ddl_index_model")
        for sql in foreign_key_sql(foreign):
            rows = db.execute(sql).fetchall()
            if sql.startswith("SELECT"): assert rows == [(0,)]
        create, drop = raw_view
        db.execute(create)
        assert db.execute("SELECT n FROM ddl_raw_view").fetchall() == [(7,), (7,)]
        db.execute(drop)
        for statement in statements[:3]:
            db.execute(statement)
        assert list(db.execute("SELECT name, type, [notnull], pk FROM pragma_table_info('ddl_book') ORDER BY cid")) == [
            ("id", "INTEGER", 1, 1), ("price", "INTEGER", 0, 0)]
        assert list(db.execute("SELECT name FROM pragma_index_info('ddl_price_ix') ORDER BY seqno")) == [("price",)]
        assert list(db.execute("SELECT n FROM ddl_view")) == [(19,)]
        db.execute("INSERT INTO ddl_book VALUES (1, NULL)")
        assert db.execute("SELECT price FROM ddl_book WHERE id=1").fetchone() == (None,)
        for statement in statements[3:]:
            db.execute(statement)
        assert db.execute("SELECT count(*) FROM sqlite_schema WHERE name LIKE 'ddl_%'").fetchone() == (0,)
        db.commit()
        db.isolation_level = None
        for statement in transaction_sequence(controls):
            cursor = db.execute(statement)
        assert cursor.fetchall() == [(1,), (2,)]
    print(f"SQLite {sqlite3.sqlite_version} verified physical DDL metadata, query results and teardown.")


def server_cases(family, client, statements, controls, domain_statements, routine_comment, sequence_statements, raw_view, foreign, index_model, domain_types, table_model, view_model, fixture_directory):
    # Each run uses a new namespace, including concurrent runs against the same fixture server.
    namespace = "korda_ddl_" + uuid.uuid4().hex
    postgres = family == "PostgreSql"
    args = shlex.split(client) + (["-X", "-qAt", "-v", "ON_ERROR_STOP=1"] if postgres
                                  else ["--batch", "--raw", "--skip-column-names"])
    def execute(sql):
        return subprocess.run(args, text=True, check=True, input=sql, stdout=subprocess.PIPE).stdout.splitlines()
    if postgres:
        assert 180000 <= int(execute("SHOW server_version_num;")[0]) < 190000
        prefix = f"BEGIN; CREATE SCHEMA {namespace}; SET search_path TO {namespace};"
        indexes = "SELECT count(*) FROM pg_indexes WHERE schemaname=current_schema() AND indexname='ddl_price_ix';"
        scope = "current_schema()"
        kind = "bigint"
    else:
        version = "8.4." if family == "MySql" else "11.8."
        assert execute("SELECT VERSION();")[0].startswith(version)
        execute(f"CREATE DATABASE {namespace};")
        prefix = f"USE {namespace};"
        indexes = ("SELECT count(*) FROM information_schema.statistics WHERE table_schema=DATABASE() "
                   "AND table_name='ddl_book' AND index_name='ddl_price_ix' AND column_name='price';")
        scope = "DATABASE()"
        kind = "bigint"
    try:
        verify_public_adapters(family, fixture_directory, execute, prefix, namespace)
        verify_constraints(family, fixture_directory, execute, prefix)
        verify_view_options(family, fixture_directory, execute, prefix)
        verify_controls(family, fixture_directory, namespace, execute, prefix)
        verify_comments_and_privileges(family, fixture_directory, namespace, execute, prefix)
        metadata = ("SELECT concat(column_name, '/', lower(data_type), '/', is_nullable) "
                    f"FROM information_schema.columns WHERE table_schema={scope} AND table_name='ddl_book' ORDER BY ordinal_position;")
        sql = [prefix, *(stmt + ";" for stmt in statements[:3]), metadata, indexes,
               "SELECT n FROM ddl_view;", "INSERT INTO ddl_book VALUES (1, NULL);",
               "SELECT count(*) FROM ddl_book WHERE id=1 AND price IS NULL;",
               *(stmt + ";" for stmt in statements[3:]),
               f"SELECT count(*) FROM information_schema.tables WHERE table_schema={scope} AND table_name IN ('ddl_view','ddl_book');"]
        if postgres:
            sql.append("ROLLBACK;")
        rows = execute("\n".join(sql))
        assert rows == [f"id/{kind}/NO", f"price/{kind}/YES", "1", "19", "1", "0"], (family, rows)
        if postgres:
            routine = [prefix, "CREATE FUNCTION ddl_routine(IN x bigint, OUT label text) LANGUAGE SQL AS 'SELECT x::text';",
                       routine_comment + ";", "SELECT obj_description('ddl_routine(bigint)'::regprocedure);", "ROLLBACK;"]
            assert execute("\n".join(routine)) == ["ordered roles"]
            checks = [prefix, *(statement + ";" for statement in domain_statements),
                      "SELECT (5::ddl_amount)::bigint, (NULL::ddl_amount) IS NULL;",
                      "DO $$ DECLARE n bigint; BEGIN FOREACH n IN ARRAY ARRAY[-1,9] LOOP "
                      "BEGIN PERFORM n::ddl_amount; RAISE EXCEPTION 'domain accepted %', n; "
                      "EXCEPTION WHEN check_violation THEN NULL; END; END LOOP; END $$;", "ROLLBACK;"]
            assert execute("\n".join(checks)) == ["5|t"]
        create, drop = raw_view
        sql = [prefix, create + ";", "SELECT n FROM ddl_raw_view;", drop + ";"]
        if postgres:
            sql.append("ROLLBACK;")
        assert execute("\n".join(sql)) == ["7", "7"]
        sql = [prefix, *(statement + ";" for statement in foreign_key_sql(foreign))]
        if postgres:
            sql.append("ROLLBACK;")
        assert execute("\n".join(sql)) == ["0"]
        describe_storage = ("SELECT array_to_string(reloptions, ',') FROM pg_class WHERE oid='ddl_model_storage'::regclass;"
                            if postgres else "SELECT engine FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='ddl_model_storage';")
        sql = [prefix, table_model[0] + ";", describe_storage, table_model[1] + ";"]
        if postgres: sql.append("ROLLBACK;")
        assert execute("\n".join(sql)) == ["fillfactor=75" if postgres else "InnoDB"]
        src, view, *changes, drop_view, drop_src = view_model
        sql = [prefix, src + ";", "INSERT INTO ddl_view_src VALUES (4),(7),(9);", view + ";"]
        if postgres:
            sql += [changes[0] + ";", "SELECT obj_description('ddl_model_view'::regclass,'pg_class');", changes[1] + ";"]
        else: sql.append(changes[0] + ";")
        sql += ["SELECT amount FROM ddl_model_renamed ORDER BY amount;", drop_view + ";", drop_src + ";"]
        if postgres: sql.append("ROLLBACK;")
        assert execute("\n".join(sql)) == (["model comment", "7", "9"] if postgres else ["7", "9"])
        if domain_types:
            domain, drop_check, enum, composite, rename_label, drop_types, drop_domain = domain_types
            sql = [prefix, domain + ";", "SELECT 5::model_amount;", drop_check + ";", "SELECT (-1)::model_amount;",
                   enum + ";", composite + ";", rename_label + ";",
                   "SELECT enumlabel FROM pg_enum WHERE enumtypid='model_mood'::regtype ORDER BY enumsortorder;",
                   "SELECT (ROW(7)::model_pair).x;", drop_types + ";", drop_domain + ";", "ROLLBACK;"]
            assert execute("\n".join(sql)) == ["5", "-1", "a", "c", "7"]
        if sequence_statements:
            verify_sequence_options(family, fixture_directory, execute, prefix)
            create, restart, rename = sequence_statements
            next_value = "SELECT nextval('ddl_seq');" if postgres else "SELECT NEXT VALUE FOR ddl_seq;"
            sql = [prefix, create + ";", next_value, next_value, restart + ";", next_value, rename + ";",
                   next_value.replace("ddl_seq", "ddl_renamed_seq")]
            if postgres:
                sql.append("ROLLBACK;")
            assert execute("\n".join(sql)) == ["3", "5", "9", "11"]
        make_table, make_index, rename_index, drop_index = index_model
        sql = [prefix, make_table + ";", make_index + ";", rename_index + ";"]
        if postgres:
            sql.append("SELECT indnkeyatts || '/' || indnatts || '/' || (indpred IS NOT NULL) "
                       "FROM pg_index WHERE indexrelid='ddl_renamed'::regclass;")
            expected = "2/3/true"
        else:
            sql.append("SELECT group_concat(column_name ORDER BY seq_in_index) FROM information_schema.statistics "
                       "WHERE table_schema=DATABASE() AND table_name='ddl_index_model' AND index_name='ddl_renamed';")
            expected = "a,b,c"
        sql += [drop_index + ";", "DROP TABLE ddl_index_model;"]
        if postgres: sql.append("ROLLBACK;")
        assert execute("\n".join(sql)) == [expected]
        tx = [stmt + ";" for stmt in transaction_sequence(controls)]
        if not postgres:
            tx.insert(0, prefix)
        assert execute("\n".join(tx)) == ["1", "2"]
        print(f"{family} verified DDL metadata, index, query results, rollback and savepoints.")
    finally:
        if not postgres:
            execute(f"DROP DATABASE {namespace};")


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("DDL verification requires Linux x64.")
    build = ["dotnet", "build", str(PROJECT), "-c", "Release"]
    subprocess.run(build, cwd=ROOT, check=True)
    rejected = subprocess.run([*build, "--no-restore", "-p:CheckInvalidDdl=true"], cwd=ROOT,
                              text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    failures = set(re.findall(r"Rejected\.cs\((\d+),\d+\): error (CS\d+)", rejected.stdout))
    if not rejected.returncode or {line for line, _ in failures} != {"7", "8", "10"} or not (
        {("7", "CS0029"), ("8", "CS1929")} <= failures and
        all(code in {"CS1503", "CS1929", "CS0411"} for line, code in failures if line == "10")
    ):
        raise RuntimeError(f"Unexpected DDL pair/command diagnostics: {rejected.stdout}")
    artifacts = ROOT / "artifacts/orm/ddl"
    artifacts.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=artifacts) as publish:
        subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-o", publish], cwd=ROOT, check=True)
        directory = Path(publish) / "fixtures"
        subprocess.run([Path(publish) / "Korda.Orm.LanguageExpansion.Tests", directory], cwd=ROOT, check=True)
        verify_view_options("Sqlite", directory)
        verify_constraints("Sqlite", directory)
        verify_public_adapters("Sqlite", directory)
        sqlite_cases((directory / "Sqlite.sql").read_text().splitlines(),
                     (directory / "Sqlite.tx.sql").read_text().splitlines(),
                     (directory / "Sqlite.raw-view.sql").read_text().splitlines(),
                     (directory / "Sqlite.foreign.sql").read_text().splitlines(),
                     (directory / "Sqlite.index-model.sql").read_text().splitlines(),
                     (directory / "Sqlite.table-model.sql").read_text().splitlines(),
                     (directory / "Sqlite.view-model.sql").read_text().splitlines())
        table_profile_checks.verify(directory / "table-capabilities.json")
        for family, variable in (("PostgreSql", "KORDA_DDL_PSQL"), ("MySql", "KORDA_DDL_MYSQL"),
                                 ("MariaDb", "KORDA_DDL_MARIADB")):
            if client := os.getenv(variable):
                server_cases(family, client, (directory / (family + ".sql")).read_text().splitlines(),
                             (directory / (family + ".tx.sql")).read_text().splitlines(),
                             (directory / "PostgreSql.domain.sql").read_text().splitlines() if family == "PostgreSql" else [],
                             (directory / "PostgreSql.routine.sql").read_text().strip() if family == "PostgreSql" else "",
                             (directory / (family + ".sequence.sql")).read_text().splitlines()
                             if family in {"PostgreSql", "MariaDb"} else [],
                             (directory / (family + ".raw-view.sql")).read_text().splitlines(),
                             (directory / (family + ".foreign.sql")).read_text().splitlines(),
                             (directory / (family + ".index-model.sql")).read_text().splitlines(),
                             (directory / "PostgreSql.domain-type-model.sql").read_text().splitlines() if family == "PostgreSql" else [],
                             (directory / (family + ".table-model.sql")).read_text().splitlines(),
                             (directory / (family + ".view-model.sql")).read_text().splitlines(), directory)


if __name__ == "__main__":
    main()
