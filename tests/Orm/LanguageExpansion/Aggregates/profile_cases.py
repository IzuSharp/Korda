"""Check SQL results and profile diagnostics emitted by the aggregate Native AOT fixture."""

import argparse
from math import isclose
from pathlib import Path
import sqlite3
import subprocess


SCHEMA = """
CREATE TEMPORARY TABLE samples(id INT PRIMARY KEY, bits INT, xx INT, yy INT, flag BOOLEAN, title VARCHAR(10), missing BIGINT, high BIGINT, cluster INT, cluster_response INT);
INSERT INTO samples VALUES
 (1, 7,-2,4,TRUE,'b',NULL,9223372036854775804,2147483643,2147483645), (2,-2,-2,4,FALSE,'a',NULL,9223372036854775805,2147483644,2147483644),
 (3,1,3,-6,TRUE,'a',NULL,9223372036854775806,2147483645,2147483643),
 (4,NULL,NULL,88,NULL,NULL,NULL,NULL,NULL,NULL), (5,NULL,99,NULL,NULL,NULL,NULL,NULL,NULL,NULL);
"""


def expected_guard(family, operation):
    name = operation.removeprefix("aggregate.")
    if name in {"ignoreNulls", "fromLast"}:
        return "window.value-modifier"
    if family == "PostgreSql":
        return None
    if name in {"countDistinct.asterisk", "countLargeDistinct.asterisk"}:
        return "aggregate.qualified-asterisk"
    if family != "Sqlite" and name in {"minBy", "maxBy"}:
        return "arg-by-ordered-array"
    if family != "Sqlite" and name in {"mode", "mode.builder", "withinGroupOrderBy.deferred", "percentileCont", "percentileDisc",
                "approxPercentileCont", "approxPercentileDisc"}:
        return "ordered-set"
    if name in {"arrayAgg", "arrayAggDistinct"} or (family != "Sqlite" and name in {
            "median"}):
        return "aggregate.grammar"
    if family == "Sqlite":
        if name in {"stddevPopOver.alias", "stddevSampOver.alias", "varPopOver.alias", "varSampOver.alias", "proof.regr-window"}:
            return "statistics.window-materialization"
        if name in {"countDistinct.row", "countLargeDistinct.row"}:
            return "count.distinct-tuple"
        if name.startswith("binaryListAgg"):
            return "binary-concat"
    if family in {"MySql", "MariaDb"}:
        if name == "proof.coordinate-width":
            return "regression.exact-decimal-width"
        if name.startswith(("listAgg", "stringAgg", "binaryListAgg", "groupConcat")) or name in {
                "separator", "orderBy", "modifier.orderBy", "modifier.withinGroupOrderBy"}:
            return "group-concat.truncation-unproved"
    if family == "MariaDb" and name in {"window.lag.windowArgs", "window.lead.windowArgs"}:
        return "window.default"
    return None


def execute(family, container, statements):
    if family == "Sqlite":
        with sqlite3.connect(":memory:") as db:
            db.executescript(SCHEMA)
            return [db.execute(query).fetchone()[0] for query in statements]
    if family == "PostgreSql":
        cmd = ["psql", "-U", "postgres", "-XqAt", "--pset=null=NULL", "-v", "ON_ERROR_STOP=1"]
        script = SCHEMA
    else:
        cmd = ["mysql" if family == "MySql" else "mariadb", "-uroot", "-BN", "mysql"]
        script = "SET SESSION sql_mode=CONCAT_WS(',', @@session.sql_mode, 'ANSI_QUOTES');\n" + SCHEMA
    result = subprocess.run(["docker", "exec", "-i", container, *cmd], input=script + "\n".join(statements),
                            text=True, capture_output=True)
    if result.returncode:
        raise RuntimeError(f"{family}: {result.stderr}")
    return result.stdout.splitlines()


def check(family, path, container):
    cases = []
    guarded = 0
    for row in path.read_text().splitlines():
        operation, kind, expected, payload = row.split("\t")
        reason = expected_guard(family, operation)
        if kind == "guard":
            assert (expected, payload) == ("KORM-DIALECT-001", reason), (family, operation, expected, payload, reason)
            guarded += 1
            continue
        assert reason is None, (family, operation, "missing guard", reason)
        if expected.startswith(("hex:", "hex-any:")):
            payload = f"encode(({payload}), 'hex')" if family == "PostgreSql" else f"hex(({payload}))"
        query = f"SELECT {payload} FROM samples"
        if kind == "window":
            query += " ORDER BY id LIMIT 1"
        cases.append((operation, expected, query + ";"))
    results = execute(family, container, [case[2] for case in cases])
    assert len(results) == len(cases), (family, len(results), len(cases))
    for (operation, expected, query), actual in zip(cases, results, strict=True):
        if actual is None:
            actual = "NULL"
        if actual in ("t", "f"):
            actual = int(actual == "t")
        if expected.startswith(("hex:", "hex-any:")):
            valid = str(actual).lower() in expected.partition(":")[2].split(",")
        else:
            try:
                valid = isclose(float(expected), float(actual), abs_tol=1e-8, rel_tol=1e-8)
            except (TypeError, ValueError):
                valid = str(actual) == expected
        if not valid:
            raise ValueError(f"{family} {operation}: expected {expected}, observed {actual}\n{query}")
    print(f"{family}: {len(cases)} SQL results and {guarded} exact profile diagnostics passed.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("fragments", type=Path)
    parser.add_argument("--postgres-container")
    parser.add_argument("--mysql-container")
    parser.add_argument("--mariadb-container")
    args = parser.parse_args()
    for family, container in (("Sqlite", None), ("PostgreSql", args.postgres_container),
                              ("MySql", args.mysql_container), ("MariaDb", args.mariadb_container)):
        if family == "Sqlite" or container:
            check(family, Path(f"{args.fragments}.{family}.tsv"), container)
