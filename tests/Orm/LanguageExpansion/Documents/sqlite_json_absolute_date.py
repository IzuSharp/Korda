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


def verify_explicit_offsets(directory, run):
    values = ["2000-01-01T00:59:59.999500+01:00", "2024-03-01T01:00:00.000499+01:00",
              "0001-01-01T14:00:00+14:00", "9999-12-31T09:59:59.999999-14:00",
              "2024-02-28T23:30:45.123-02:15", "2024-02-29T12:34:56Z", None]
    empty = "1991-01-01T00:00:00.000000Z"
    error = "1992-01-01T00:00:00.000000Z"
    cases = []
    for precision in (0, 3, 6):
        for receiver, document, paths in [
            ("value", values, [f"$[{i}]" for i in range(len(values))] + ["$.missing", "strict $.missing", "$"]),
            ("query", [[values[0]]], ["$", "$[0]", "$[0][0]", "$.missing", "strict $.missing"])]:
            for kind in ("row", "bound", "fixed"):
                for path in (["$[0]"] if kind == "fixed" else paths):
                    name = f"offset-{precision}-{receiver}-{kind}"
                    wrapper = " WITH UNCONDITIONAL WRAPPER" if receiver == "query" else ""
                    cases.append((name, json.dumps(document), path, kind, receiver, precision, wrapper))
    cases.append(("offset-mixed", json.dumps({"else": "now", "v": ["2024-01-01T00:00:00+03:30"]}),
                  "$.v[0]", "fixed", "value", 6, ""))
    queries = []
    for _, doc, path, _, receiver, precision, wrapper in cases:
        stamp = (f"JSON_{receiver}('{doc}'::json,'{path}' RETURNING timestamptz({precision}){wrapper}"
                 f" DEFAULT '{empty}'::timestamptz ON EMPTY DEFAULT '{error}'::timestamptz ON ERROR)")
        queries.append(f"""SELECT coalesce(to_char({stamp} AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),'null')""")
    expected = None
    for zone in ("UTC", "Pacific/Honolulu", "Asia/Kathmandu"):
        observed = run(f"SET TIME ZONE '{zone}';" + ";".join(queries)).splitlines()
        assert len(observed) == len(cases)
        if expected is None:
            expected = observed
        else:
            assert expected == observed, zone
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE paths(id INTEGER,p TEXT,empty_instant TEXT,error_instant TEXT)")
        for (name, _, path, kind, *rest), instant in zip(cases, expected, strict=True):
            sql = (directory / ("sqlite-literal-" + name + ".sql")).read_text()
            db.execute("DELETE FROM paths")
            db.execute("INSERT INTO paths VALUES(1,?,?,?)", (path, empty, error))
            row = db.execute("SELECT * FROM (" + sql + ")", (path,) if kind == "bound" else ()).fetchone()
            assert row == (None if instant == "null" else instant,), (name, path, instant, row)
            db.execute("DROP VIEW IF EXISTS utc_result")
            if kind == "bound":
                sql = sql.replace("?", "'" + path + "'")
            db.execute("CREATE TEMP VIEW utc_result(v) AS " + sql)
            assert db.execute("SELECT v FROM utc_result WHERE v IS NOT NULL").fetchone() == (None if row[0] is None else row)
