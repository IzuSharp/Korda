"""Exercise the typed DISTINCT input and the resulting JSON row values on the selected database."""

import json
from pathlib import Path
import subprocess


def check_distinct(run, directory, family):
    tables = """CREATE TEMPORARY TABLE books(id integer,author_id integer,seq integer);
        INSERT INTO books VALUES(11,1,1),(12,1,2),(11,1,3),(20,2,4);
        CREATE TEMPORARY TABLE distinct_cells(n BIGINT, label VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci);
        INSERT INTO distinct_cells VALUES(NULL,NULL),(NULL,NULL),(7,'A'),(7,'a'),(9223372036854775806,'x'),(9223372036854775807,'x');"""
    statements = (directory / ("typed-distinct-" + family + ".sql")).read_text()
    if family == "MariaDb":
        statements += (directory / "typed-distinct-order.sql").read_text()
    reference = "SELECT label FROM (SELECT DISTINCT n, label FROM distinct_cells) chosen WHERE n = 7;"
    *rows, representative = run(tables + statements + reference)
    assert sorted(json.loads(rows[0])) == [[11], [12], [20]], (family, rows)
    groups = [(int(k), sorted(json.loads(v))) for k, v in (r.split("\t", 1) for r in rows[1:3])]
    assert groups == [(1, [[11, 1], [11, 3], [12, 2]]), (2, [[20, 4]])], (family, rows)
    assert json.loads(rows[3]) == [], (family, rows)
    values = json.loads(rows[4])
    assert len(values) == 4 and [None, None] in values and [7, representative] in values, (family, rows)
    assert [9223372036854775806, "x"] in values and [9223372036854775807, "x"] in values, (family, rows)
    assert sorted(json.loads(rows[5])) == [[11, 11], [12, 12], [20, 20]], (family, rows)
    if family == "MariaDb":
        assert json.loads(rows[6]) == [[20], [12], [11]], (family, rows)
    print(f"{family} returned typed DISTINCT rows for groups, empty input, collation, NULL and adjacent BIGINT values.")


def verify_server(family, client, env):
    from native_fixture import published

    with published(Path(__file__).with_name("Nested.csproj")) as (work, binary):
        out = work / "distinct-input"
        subprocess.run([binary, out, "--distinct-input", family], check=True)

        def run(statement):
            return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=statement,
                                  env=env, text=True, check=True, stdout=subprocess.PIPE).stdout.splitlines()

        check_distinct(run, out, {"mysql": "MySql", "mariadb": "MariaDb"}[family])
