"""Check the SQL produced by typed casts, Boolean connectives, case expressions and quantified patterns."""
import sqlite3


def verify(out, pg, mysql, maria, run):
    results = [314, 1, 1, None, 2, None, 2, False, True, True, True, False,
               True, True, False, True, True, False, True, None, False, None, False, True, True, True, "X!!!%!_Y", "X!!!%!_Y", 1, 2, 1, 0]
    for family, container, cli in (
        ("Sqlite", None, []),
        ("PostgreSql", pg, ["psql", "-U", "postgres", "-XqAt", "-v", "ON_ERROR_STOP=1", "-P", "null=NULL"]),
        ("MySql", mysql, ["mysql", "-uroot", "--batch", "--skip-column-names"]),
        ("MariaDb", maria, ["mariadb", "-uroot", "--batch", "--skip-column-names"])
    ):
        if family != "Sqlite" and not container:
            continue
        def binary(hex_value):
            return f"decode('{hex_value}','hex')" if family == "PostgreSql" else f"X'{hex_value}'"
        source = (f"WITH patterns(id,pattern,bytes) AS (SELECT 1,'al%',{binary('ff25')} "
                  f"UNION ALL SELECT 2,'z%',{binary('7a25')} UNION ALL SELECT 3,NULL,NULL "
                  f"UNION ALL SELECT 4,'a!%',{binary('00')}) ")
        expressions = (out / (family + ".profile.sql")).read_text().splitlines()
        expected = list(results)
        if family == "PostgreSql":
            expected += [True, True]
        if family != "Sqlite":
            expected += [True, False, True, True]
        assert len(expressions) == len(expected)
        sql = source + "SELECT " + ",".join(expressions) + ";"
        if family == "Sqlite":
            with sqlite3.connect(":memory:") as db:
                actual = db.execute(sql).fetchone()
            assert actual == tuple(expected), (family, actual, expected)
        else:
            values = run(container, cli, sql)
            def encode(v):
                if v is None:
                    return "NULL"
                if isinstance(v, bool):
                    return ("t" if v else "f") if family == "PostgreSql" else str(int(v))
                return str(v)
            sep = "|" if family == "PostgreSql" else "\t"
            assert values == [sep.join(map(encode, expected))], (family, values, expected)
        truth_query = (out / (family + ".truth.sql")).read_text()
        inputs = [("TRUE", True), ("FALSE", False), ("NULL", None)]
        if family != "PostgreSql":
            inputs.append(("2", True))
        rows, wanted = [], []
        for x, left in inputs:
            for y, right in inputs:
                rows.append(f"SELECT {x} AS a, {y} AS b")
                both = False if False in (left, right) else None if None in (left, right) else True
                either = True if True in (left, right) else None if None in (left, right) else False
                xor = left != right if None not in (left, right) else None
                wanted.append((both, either, xor, None if left is None else not left))
        sql = "WITH flags(a,b) AS (" + " UNION ALL ".join(rows) + ") " + truth_query
        if family == "Sqlite":
            with sqlite3.connect(":memory:") as db:
                observed = db.execute(sql).fetchall()
            assert sorted(map(repr, observed)) == sorted(map(repr, [tuple(None if x is None else int(x) for x in r) for r in wanted]))
        else:
            observed = run(container, cli, sql)
            assert sorted(observed) == sorted(sep.join(map(encode, r)) for r in wanted), (family, observed, wanted)
        print(f"{family}: {len(expected)} cast, case and pattern expressions and {len(wanted)} Boolean input pairs")
