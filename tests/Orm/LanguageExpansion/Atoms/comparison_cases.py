"""Evaluate category A05 against real prepared statements and its declared three-valued results."""

import sqlite3
import subprocess

SETUP = """CREATE TEMPORARY TABLE comparison_inputs(n integer);
INSERT INTO comparison_inputs VALUES (1),(2),(NULL),(NULL),(2);"""


def matrix(directory, family):
    for line in (directory / f"comparison-{family}.tsv").read_text().splitlines():
        name, expected, cells, sql = line.split("\t")
        yield name, expected, [None if v == "NULL" else v if v.startswith("{") else int(v) for v in cells.split(",") if v], sql


def verify(directory, pg_container, mysql_container, maria_container):
    with sqlite3.connect(":memory:") as db:
        db.executescript(SETUP)
        rows = list(matrix(directory, "Sqlite"))
        for name, expected, cells, sql in rows:
            value = db.execute(sql, cells).fetchone()[0]
            assert ("NULL" if value is None else str(value)) == expected, (name, expected, value, sql)
        print(f"SQLite {sqlite3.sqlite_version} passed {len(rows)} scalar comparison cases.")
    for family, container in (("PostgreSql", pg_container), ("MySql", mysql_container), ("MariaDb", maria_container)):
        if not container:
            continue
        pg = family == "PostgreSql"
        client = ["psql", "-U", "postgres", "-XqAt", "-v", "ON_ERROR_STOP=1", "-P", "null=NULL"] if pg else [
            "mysql" if family == "MySql" else "mariadb", "-uroot", "--batch", "--raw", "--skip-column-names", "mysql"]
        script = [SETUP]
        rows = list(matrix(directory, family))
        for i, (_, _, cells, sql) in enumerate(rows):
            statement = f"cmp{i}"
            tokens = ["NULL" if v is None else "'" + v.replace(":", ",") + "'" if isinstance(v, str) else str(v) for v in cells]
            if pg:
                types = "(" + ",".join("integer[]" if isinstance(v, str) else "integer" for v in cells) + ")" if cells else ""
                args = "(" + ",".join(tokens) + ")" if cells else ""
                script.extend([f"PREPARE {statement}{types} AS {sql};", f"EXECUTE {statement}{args};", f"DEALLOCATE {statement};"])
            else:
                script.append(f"PREPARE {statement} FROM '" + sql.replace("'", "''") + "';")
                slots = [f"@p{j}" for j in range(len(cells))]
                if cells:
                    script.append("SET " + ",".join(key + "=" + value for key, value in zip(slots, tokens)) + ";")
                script.extend([f"EXECUTE {statement}" + (" USING " + ",".join(slots) if slots else "") + ";",
                               f"DEALLOCATE PREPARE {statement};"])
        output = subprocess.run(["docker", "exec", "-i", container, *client], text=True,
                                input="\n".join(script), capture_output=True, check=True)
        result = [{"t": "1", "f": "0"}.get(v, v) for v in output.stdout.splitlines()]
        assert len(result) == len(rows), (family, result)
        for (name, expected, _, sql), actual in zip(rows, result):
            assert actual == expected, (family, name, expected, actual, sql)
        print(f"{family} passed {len(rows)} prepared scalar comparison cases.")
