"""Publish the native atom fixture and execute its emitted SQL against the specified servers."""

import argparse
import json
import re
from pathlib import Path
import sqlite3
import subprocess
import tempfile

from Atoms.carrier_cases import verify as verify_carriers
from parameter_modes import verify_negative_cases
from Atoms.comparison_cases import verify as verify_comparisons
from Atoms.profile_cases import verify as verify_profiles


def server_query(container, client, query):
    result = subprocess.run(["docker", "exec", "-i", container, *client],
                            input=query, text=True, capture_output=True)
    if result.returncode:
        raise RuntimeError(result.stderr)
    return result.stdout.strip().splitlines()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--postgres-container")
    parser.add_argument("--mysql-container")
    parser.add_argument("--mariadb-container")
    args = parser.parse_args()
    here = Path(__file__).resolve().parent
    source = here.parents[2] / "src/Orm/Language/Catalog/operations/A02.json"
    verify_negative_cases(json.loads(source.read_text())["Signatures"])
    with tempfile.TemporaryDirectory(prefix="orm-atoms-") as tmp:
        out = Path(tmp)
        subprocess.run(["dotnet", "publish", here / "Atoms" / "Atoms.csproj", "-c", "Release",
                        "-r", "linux-x64", "-p:PublishAot=true", "-o", out], check=True)
        subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", out], check=True)

        verify_comparisons(out, args.postgres_container, args.mysql_container, args.mariadb_container)
        for family, container, client in (
            ("Sqlite", None, []),
            ("PostgreSql", args.postgres_container, ["psql", "-U", "postgres", "-XqAt", "-F", "\t", "-v", "ON_ERROR_STOP=1"]),
            ("MySql", args.mysql_container, ["mysql", "--default-character-set=utf8mb4", "-uroot", "-BN"]),
            ("MariaDb", args.mariadb_container, ["mariadb", "--default-character-set=utf8mb4", "-uroot", "-BN"]),
        ):
            parts = (out / (family + ".declaration-profiles.sql")).read_text().splitlines()
            expressions = "SELECT " + ", ".join(parts) + ";"
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    if connection.execute(expressions).fetchone() != (2, 1, 0, 1, 2, "ok", 1):
                        raise AssertionError((family, "position, collation and Boolean field"))
            elif container:
                values = server_query(container, client, expressions)
                expected = "2\t1\t0\t1\t2\tok\tt" if family == "PostgreSql" else "2\t1\t0\t1\t0\tok\t1"
                if values != [expected]:
                    raise AssertionError((family, "position, collation and Boolean field", values))
            unknown = "SELECT " + (out / (family + ".unknown-collation.sql")).read_text() + ";"
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    try:
                        connection.execute(unknown).fetchone()
                    except sqlite3.OperationalError as error:
                        assert "no such collation sequence" in str(error).lower()
                    else:
                        raise AssertionError("SQLite accepted a missing collation")
            elif container:
                failed = subprocess.run(["docker", "exec", "-i", container, *client],
                                        input=unknown, text=True, capture_output=True)
                assert failed.returncode and "collation" in failed.stderr.lower() and "korda_missing_collation" in failed.stderr
                if family in ("MySql", "MariaDb"):
                    latin = [arg.replace("=utf8mb4", "=latin1") for arg in client]
                    mismatch = subprocess.run(["docker", "exec", "-i", container, *latin],
                                              input=expressions, text=True, capture_output=True)
                    assert mismatch.returncode and "1253" in mismatch.stderr, (family, mismatch.stderr)
            client_ddl, client_value, flat_record = (out / (family + ".generation.sql")).read_text().splitlines()
            insert_client = f"INSERT INTO client_model (stored_value) VALUES ({client_value});"
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    connection.executescript(client_ddl + ";" + insert_client)
                    if connection.execute("SELECT * FROM client_model").fetchone() != (9,) or connection.execute(flat_record).fetchone() != (5, "a"):
                        raise AssertionError((family, "client generation or flat embedded record"))
            elif container:
                prefix = "USE mysql;" if family in ("MySql", "MariaDb") else ""
                result = server_query(container, client, prefix + client_ddl + ";" + insert_client + " SELECT * FROM client_model;" + flat_record + ";")
                if result != ["9", "5\ta"]:
                    raise AssertionError((family, "client generation or flat embedded record", result))
            type_ddl, cast, null_cast, zero, one, two = (out / (family + ".type-names.sql")).read_text().splitlines()
            insert_value = "INSERT INTO type_spelling VALUES (" + cast + ");"
            actual_types = f"SELECT n, {null_cast} IS NULL, {zero}, {one}, {two} FROM type_spelling;"
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    connection.executescript(type_ddl + ";" + insert_value)
                    values = connection.execute(actual_types).fetchone()
                    if values != (4, 1, 0, 1, 2):
                        raise AssertionError((family, "type spelling", values))
            elif container:
                prefix = "USE mysql;" if family in ("MySql", "MariaDb") else ""
                values = server_query(container, client, prefix + type_ddl + ";" + insert_value + actual_types)
                expected = "4\tt\t0\t1\t2" if family == "PostgreSql" else "4\t1\t0\t1\t2"
                if values != [expected]:
                    raise AssertionError((family, "type spelling", values))
            ddl = (out / (family + ".column-metadata.sql")).read_text()
            insert = "INSERT INTO typed_metadata (title) VALUES ('ok');"
            select = "SELECT x, g, title FROM typed_metadata;"
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    connection.executescript(ddl + ";" + insert)
                    result = connection.execute(select).fetchone()
                    if result != (3, 7, "ok"):
                        raise AssertionError((family, "column metadata", result))
            elif container:
                preamble = "USE mysql;" if family in ("MySql", "MariaDb") else ""
                statements = preamble + ddl + ";" + insert + select
                if family == "PostgreSql":
                    statements += (out / "identity-metadata.sql").read_text() + "; INSERT INTO typed_identity DEFAULT VALUES; SELECT x FROM typed_identity;"
                result = server_query(container, client, statements)
                expected = ["3\t7\tok", "1"] if family == "PostgreSql" else ["3\t7\tok"]
                if result != expected:
                    raise AssertionError((family, "column metadata", result))
            identifiers = (out / (family + ".identifiers.sql")).read_text()
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    assert connection.execute(identifiers).fetchall() == [(17, 1, 29)]
            elif container:
                assert server_query(container, client, identifiers) == (["17\tt\t29"] if family == "PostgreSql" else ["17\t1\t29"])
            expressions = (out / (family + ".nested-atoms.sql")).read_text().splitlines()
            sql = "SELECT " + ", ".join(expressions) + ";"
            if family == "Sqlite":
                with sqlite3.connect(":memory:") as connection:
                    cells = connection.execute(sql).fetchone()
            elif container:
                cells = server_query(container, client, sql)[0].split("\t")
            else:
                continue
            decoded = [json.loads(cell) for cell in cells]
            if decoded != [[1, "a", None], [None, "a", 1], [1]]:
                raise AssertionError((family, "rowField", decoded))
            print(f"{family} returned positional JSON for fixed and variable SQL rows.")

        verify_carriers(out, args.postgres_container, args.mysql_container, args.mariadb_container)

        verify_profiles(out, args.postgres_container, args.mysql_container, args.mariadb_container, server_query)

        negative = subprocess.run(["dotnet", "build", here / "Atoms" / "Atoms.csproj", "-c", "Release",
                                   "--no-dependencies", "-p:NegativeCase=DerivedDegree"],
                                  text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        errors = set(re.findall(r"([^/\s]+\.cs)\((\d+),\d+\): error (CS\d+)", negative.stdout))
        if negative.returncode == 0 or errors != {("DerivedDegree.cs", "8", "CS0411")}:
            raise RuntimeError("Unexpected fixed-degree compile result:\n" + negative.stdout)

        parameter_mode = subprocess.run(["dotnet", "build", here / "Atoms" / "Atoms.csproj", "-c", "Release",
                                        "--no-dependencies", "-p:NegativeCase=ParameterRenderMode"],
                                       text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        expected_errors = {("ParameterRenderMode.cs", str(line), code) for line, code in enumerate(
            ("CS0117", "CS0117", "CS0117", "CS1061", "CS1061", "CS1929"), start=10)}
        actual_errors = set(re.findall(r"([^/\s]+\.cs)\((\d+),\d+\): error (CS\d+)", parameter_mode.stdout))
        if parameter_mode.returncode == 0 or actual_errors != expected_errors:
            raise RuntimeError("Unexpected render-mode compilation result:\n" + parameter_mode.stdout)

        def query(family):
            return "SELECT " + ", ".join((out / (family + ".sql")).read_text().splitlines()) + ";"

        def case_sql(family):
            return "SELECT " + ", ".join((out / (family + ".case.sql")).read_text().splitlines()) + ";"

        expected = (1, 1, 1, 1, None, 1, 1, 1, 1, 7, None, 2, 7, 2, -1, 1, None)
        with sqlite3.connect(":memory:") as db:
            if db.execute(case_sql("Sqlite")).fetchone() != (20, 42, "A", 42, 1, 0):
                raise ValueError("Unexpected deferred CASE/collation result on SQLite")
            actual = db.execute(query("Sqlite")).fetchone()
            if actual != expected:
                raise ValueError(f"Unexpected SQLite result {actual}")
        print(f"SQLite {sqlite3.sqlite_version} passed {len(expected)} emitted expression cases.")

        if args.postgres_container:
            actual = server_query(args.postgres_container, ["psql", "-U", "postgres", "-XqAt", "-v", "ON_ERROR_STOP=1"], query("PostgreSql"))
            if actual != ["t|t|t|t||t|t|t|1|7||2|7|2|-1|t||||-42|t|t|t"]:
                raise ValueError(f"Unexpected PostgreSQL result {actual}")
            case_result = server_query(args.postgres_container, ["psql", "-U", "postgres", "-XqAt", "-v", "ON_ERROR_STOP=1"], case_sql("PostgreSql"))
            if case_result != ["20|42|A|42|t|f"]:
                raise ValueError(f"Unexpected deferred CASE/collation result {case_result}")
            stars = ", ".join((out / "stars.sql").read_text().splitlines())
            statement = f"""WITH ids(id) AS (VALUES (1), (2), (3)),
                blank(a, b) AS (VALUES (NULL::int, NULL::int), (NULL::int, NULL::int))
                SELECT {stars} FROM ids LEFT JOIN blank ON ids.id=1;"""
            counts = server_query(args.postgres_container, ["psql", "-U", "postgres", "-XqAt", "-v", "ON_ERROR_STOP=1"], statement)
            if counts != ["4|2|1"]:
                raise ValueError(f"Qualified composite counts lost outer-join NULL semantics: {counts}")
            print("PostgreSQL distinguished an absent joined record from an all-NULL present record.")
            print("PostgreSQL passed 23 emitted expressions including invalid input and overflow TRY_CAST.")

        for family, client, container in (("MySql", "mysql", args.mysql_container),
                                          ("MariaDb", "mariadb", args.mariadb_container)):
            if container:
                command = [client, "-uroot", "--default-character-set=utf8mb4", "--batch", "--skip-column-names"]
                case_result = server_query(container, command, case_sql(family))
                if case_result != ["20\t42\tA\t42\t1\t0"]:
                    raise ValueError(f"Unexpected {family} deferred CASE/collation {case_result}")
                actual = server_query(container, command, query(family))
                # Native FIELD(NULL, NULL, NULL) returns zero with multiple candidates.
                expected_mysql = list(expected)
                expected_mysql[8] = 0
                if actual != ["\t".join("NULL" if x is None else str(x) for x in expected_mysql)]:
                    raise ValueError(f"Unexpected {family} result {actual}")
                print(f"{family} passed {len(expected_mysql)} emitted expression cases.")


if __name__ == "__main__":
    main()
