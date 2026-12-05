"""Compare absolute SQL/JSON calendar spellings under different PostgreSQL date and timezone settings."""
import json
import sqlite3


def verify(directory, run):
    values = ["00010101", 20240229, "2023.366", "2024/060", "j2460370", "J5373484", "epoch",
              "2024/2/9", "2024.2.29", "0004-02-29", "99991231", None]
    dates = json.dumps(values)
    singleton = json.dumps([["J2460370"]])
    cases = []
    for kind in ("bound", "row"):
        for i in range(len(values)):
            cases.append(("absolute-list-value-" + kind, dates, f"$[{i}]", "VALUE", "", kind))
        for path in ("$", "$[0]", "$[0][0]", "$[0][0][0]", "$.absent", "strict $.absent"):
            cases.append(("absolute-singleton-query-" + kind, singleton, path, "QUERY", "", kind))
    for i in range(len(values)):
        for label, wrapper in [("omit", ""), ("array", " WITH UNCONDITIONAL WRAPPER")]:
            cases.append((f"absolute-fixed-{i}-{label}", dates, f"$[{i}]", "QUERY", wrapper, "fixed"))
    queries = []
    for _, doc, path, receiver, wrapper, kind in cases:
        empty = "" if kind == "fixed" else " DEFAULT make_date(1991,1,1) ON EMPTY"
        expression = f"JSON_{receiver}('{doc}'::json,'{path}' RETURNING date{wrapper}{empty} DEFAULT make_date(1992,1,1) ON ERROR)"
        queries.append(f"SELECT coalesce(to_char({expression},'YYYY-MM-DD'),'null')")
    observed = None
    for style in ("ISO, MDY", "German, DMY", "SQL, YMD"):
        for zone in ("UTC", "Pacific/Honolulu"):
            result = run(f"SET DateStyle='{style}'; SET TIME ZONE '{zone}';" + ";".join(queries)).splitlines()
            assert len(result) == len(cases)
            if observed is None:
                observed = result
            else:
                assert result == observed, (style, zone, result)
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE paths(id INTEGER,p TEXT,empty_date TEXT,error_date TEXT)")
        for (name, doc, path, _, _, kind), expected in zip(cases, observed, strict=True):
            sql = (directory / ("sqlite-literal-" + name + ".sql")).read_text()
            db.execute("DELETE FROM paths")
            db.execute("INSERT INTO paths VALUES(1,?,'1991-01-01','1992-01-01')", (path,))
            actual, = db.execute("SELECT * FROM (" + sql + ")", (path,) if kind == "bound" else ()).fetchone()
            assert (actual or "null") == expected, (name, doc, path, expected, actual)
            db.execute("DROP VIEW IF EXISTS absolute_result")
            db.execute("CREATE TEMP VIEW absolute_result(v) AS " + (sql.replace("?", "'" + path + "'") if kind == "bound" else sql))
            assert db.execute("SELECT v FROM absolute_result WHERE v IS NOT NULL").fetchone() == (None if actual is None else (actual,))
