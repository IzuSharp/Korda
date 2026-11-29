"""Execute the filtered foreign-key table queries with their physical parameter values."""
import sqlite3

SETUP = """CREATE TEMPORARY TABLE parent_rows(id integer,region integer);
CREATE TEMPORARY TABLE child_rows(id integer,parent_id integer,region integer);
INSERT INTO parent_rows VALUES (1,7),(2,7),(3,8);
INSERT INTO child_rows VALUES (10,1,7),(11,2,7),(12,1,7),(13,3,8),(20,NULL,7),(24,1,8);"""
EXPECTED = {"one-parent":[1],"many-parents":[1,2],"null-parent":[],"empty":[],"one-child":[11],
            "many-children":[10,11,12],"parent-params":[1,2],"child-params":[10,11,12],"short-key":[1,2],
            "referenced-order":[1],"large-list":[1,2],"schema-lookup":[2]}


def check_references(run, directory, family):
    seen = set()
    for line in (directory / ("references-" + family + ".tsv")).read_text().splitlines():
        name, flat, sql = line.split("\t")
        values = flat.split(",") if flat else []
        assert all(x == "NULL" or str(int(x)) == x for x in values)
        if family == "Sqlite":
            with sqlite3.connect(":memory:") as db:
                db.executescript(SETUP)
                rows = [row[0] for row in db.execute(sql, [None if v == "NULL" else int(v) for v in values])]
        elif family == "PostgreSql":
            args = "(" + flat + ")" if values else ""
            rows = list(map(int, run(SETUP + "PREPARE ref AS " + sql + "; EXECUTE ref" + args + ";")))
        else:
            assignments = "".join(f"SET @k{i}={v};" for i, v in enumerate(values))
            args = " USING " + ",".join(f"@k{i}" for i in range(len(values))) if values else ""
            prepared_sql = sql.replace("'", "''")
            rows = list(map(int, run("USE mysql;" + SETUP + assignments + f"PREPARE ref FROM '{prepared_sql}'; EXECUTE ref{args};")))
        assert rows == EXPECTED[name], (family, name, rows)
        seen.add(name)
    assert seen == EXPECTED.keys()
    print(f"{family} verified eleven bound foreign-key queries and one declared-schema SELECT.")
