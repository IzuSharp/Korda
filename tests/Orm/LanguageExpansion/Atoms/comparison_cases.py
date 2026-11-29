"""Evaluate category A05 against real prepared statements and its declared three-valued results."""

import sqlite3
import subprocess

SETUP = """CREATE TEMPORARY TABLE comparison_inputs(n integer);
INSERT INTO comparison_inputs VALUES (1),(2),(NULL),(NULL),(2);"""


def decode(value):
    if value == "NULL":
        return None
    if value.startswith("@"):
        return bytes.fromhex(value[1:]).decode()
    if value.startswith("#"):
        return ("text[]", [None if v == "~" else bytes.fromhex(v).decode() for v in value[1:].split(":")])
    if value.startswith("{"):
        return ("integer[]", [None if v == "NULL" else int(v) for v in value[1:-1].split(":")])
    return int(value)


def token(value):
    if value is None:
        return "NULL"
    if isinstance(value, tuple):
        return "ARRAY[" + ",".join(token(element) for element in value[1]) + "]"
    return "'" + value.replace("'", "''") + "'" if isinstance(value, str) else str(value)


def matrix(directory, family):
    for line in (directory / f"comparison-{family}.tsv").read_text().splitlines():
        name, expected, cells, sql = line.split("\t")
        yield name, expected, [decode(v) for v in cells.split(",") if v], sql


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
        if pg:
            script.extend(["CREATE TEMP TABLE comparison_arrays(missing text[], empty_values text[], unknown_element text[]);",
                           "INSERT INTO comparison_arrays VALUES (NULL, ARRAY[]::text[], ARRAY[NULL]::text[]);"])
        rows = list(matrix(directory, family))
        for i, (_, _, cells, sql) in enumerate(rows):
            statement = f"cmp{i}"
            tokens = [token(v) for v in cells]
            if pg:
                types = "(" + ",".join(v[0] if isinstance(v, tuple) else "text" if isinstance(v, str) else "integer" for v in cells) + ")" if cells else ""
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
                                input="\n".join(script), capture_output=True)
        if output.returncode:
            raise RuntimeError(f"{family} prepared comparison failed: {output.stderr}")
        result = [{"t": "1", "f": "0"}.get(v, v) for v in output.stdout.splitlines()]
        assert len(result) == len(rows), (family, result)
        for (name, expected, _, sql), actual in zip(rows, result):
            assert actual == expected, (family, name, expected, actual, sql)
        print(f"{family} passed {len(rows)} prepared scalar comparison cases.")
