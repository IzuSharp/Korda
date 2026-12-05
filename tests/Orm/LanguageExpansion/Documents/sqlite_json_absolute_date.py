"""Compare absolute SQL/JSON calendar spellings under different PostgreSQL date and timezone settings."""
import json
import sqlite3

from sqlite_json_paths import bound_path_view


def verify(directory, run):
    verify_session_inputs(directory, run)
    verify_serialized_whitespace(directory, run)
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
    calendar = ["2024-02-29T23:30:45.125-08:00", "0001-01-01T00:00:00+14:00",
                "2024-02-29T040506.123+05:45", "9999-12-31 11:59 PM", "2024-03-01", None]
    for kind in ("bound", "row", "fixed"):
        for receiver, source, paths, wrapper in [
            ("value", calendar, [f"$[{i}]" for i in range(len(calendar))] + ["$.absent", "strict $.absent"], ""),
            ("query", [[calendar[0]]], ["$", "$[0]", "$[0][0]", "$.absent", "strict $.absent"], " WITH UNCONDITIONAL WRAPPER")]:
            for path in (["$[0]"] if kind == "fixed" else paths):
                cases.append((f"calendar-{receiver}-{kind}", json.dumps(source), path, receiver.upper(), wrapper, kind))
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
            db.execute("CREATE TEMP VIEW absolute_result(v) AS " + (bound_path_view(sql, path) if kind == "bound" else sql))
            assert db.execute("SELECT v FROM absolute_result WHERE v IS NOT NULL").fetchone() == (None if actual is None else (actual,))


def verify_serialized_whitespace(directory, run):
    values = ["\tepoch", "epoch ", "2024-02-29\v", "2024-02-29\v\v", "\v2024-02-29", " J2460370 \v ",
              "epoch\v", "2024/060\n", "\r20240229", "0004-02-29\f", " 2023.366 ", None]
    document = json.dumps(values)
    with sqlite3.connect(":memory:") as db:
        visits = []
        db.create_function("seen", 2, lambda key, v: visits.append(key) or v)
        db.execute("CREATE TABLE calendar_rows(id INTEGER PRIMARY KEY, empty_value TEXT, error_value TEXT)")
        db.execute("INSERT INTO calendar_rows VALUES(1,'1991-01-01','1992-01-01')")
        db.execute("""CREATE VIEW paths AS SELECT id, seen('empty',empty_value) empty_date,
            seen('error',error_value) error_date FROM calendar_rows""")
        for offset in range(len(values)):
            path = f"$[{offset}]"
            for receiver, wrapper, name, parameters in (("VALUE", "", "date-whitespace-value", (path,)),
                    ("QUERY", "", f"date-whitespace-query-{offset}", ()),
                    ("QUERY", " WITH UNCONDITIONAL WRAPPER", f"date-whitespace-wrapped-{offset}", ())):
                statement = (directory / f"sqlite-literal-{name}.sql").read_text()
                reference = run(f"""SELECT coalesce(JSON_{receiver}('{document}'::json,'{path}' RETURNING date{wrapper}
                    DEFAULT DATE '1991-01-01' ON EMPTY DEFAULT DATE '1992-01-01' ON ERROR)::text,'null')""").strip()
                visits.clear()
                value = db.execute("SELECT * FROM (" + statement + ")", parameters).fetchone()[0]
                assert (value or "null") == reference and visits == (["error"] if reference == "1992-01-01" else []), (
                    receiver, wrapper, values[offset], value, reference, visits)


def verify_explicit_offsets(directory, run):
    verify_short_date_order(directory, run)
    verify_literal_choices(directory, run)
    verify_instant_bounds(directory, run)
    values = ["2000-01-01T00:59:59.999500+01:00", "2024-03-01T01:00:00.000499+01:00",
              "0001-01-01T14:00:00+14:00", "9999-12-31T09:59:59.999999-14:00",
              "2024-02-28T23:30:45.123-02:15", "2024-02-29T12:34:56Z", None,
              "2024-02-29T040506.123+05:45", "2024-02-29 040506.123+05:45", "2024-02-29T12:34+05:45",
              "2024-02-29 23:30:45-08:00", "2000-01-01 005959.999500+01:00"]
    values.extend("2000-01-01 00:00:00" + offset for offset in
                  ("+01", "+530", "-0230", "+8:59:59", "-00:00:45", "+15:59:59", "-15:59", "z"))
    empty = "1991-01-01T00:00:00.000000Z"
    error = "1992-01-01T00:00:00.000000Z"
    cases = []
    for precision in (0, 3, 6):
        for receiver, document, paths in [
            ("value", values, [f"$[{i}]" for i in range(len(values))] + ["$.missing", "strict $.missing", "$"]),
            ("query", [["2000-01-01T00:59:59.999500+1"]], ["$", "$[0]", "$[0][0]", "$.missing", "strict $.missing"])]:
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
            parameters = (path,) if kind == "bound" else ()
            if instant.startswith("10000-"):
                # This successful PostgreSQL conversion rounds past the maximum
                # SQLite UTC result. ON ERROR cannot replace a checked overflow.
                try:
                    db.execute("WITH result(v) AS (" + sql + ") SELECT v FROM result WHERE v IS NOT NULL", parameters)
                except sqlite3.OperationalError as exc:
                    assert "integer overflow" in str(exc), (name, path, instant, exc)
                else:
                    raise AssertionError((name, path, instant, "expected checked overflow"))
                continue
            row = db.execute("SELECT * FROM (" + sql + ")", parameters).fetchone()
            assert row == (None if instant == "null" else instant,), (name, path, instant, row)
            db.execute("DROP VIEW IF EXISTS utc_result")
            if kind == "bound":
                sql = bound_path_view(sql, path)
            db.execute("CREATE TEMP VIEW utc_result(v) AS " + sql)
            assert db.execute("SELECT v FROM utc_result WHERE v IS NOT NULL").fetchone() == (None if row[0] is None else row)


def verify_local_clocks(directory, run):
    times = ["12:34", "12:34:56.123", "00:00:00-14:00", "23:59:59.999500+14:00",
             "12:34:56.000001-07:00", "12:34:56Z", None, "0405", "040506.000001", "04:05 PM",
             "4:05 am", "12:00 AM", "12:00 PM", "1:23:45.1234 PM", "235959.999500", "2024-02-29 23:30:45.125-08:00",
             "0001-01-01 00:00:00+14:00", "2024-02-29 4:05 PM", "2024-02-29 23:59:59.999500", "   04:05 PM  "]
    stamps = ["1999-12-31 23:59:59.999500", "2000-01-01T00:00:00.000500+14:00",
              "0001-01-01T00:00:00+14:00", "2024-02-29", "2024-02-29T12:34",
              "2024-02-29T23:59:59.999500Z", None, "2024-01-02T040506.123",
              "2024-01-02 04:05 PM", "2024-01-02T12:00 AM", "2024-01-02 1:23:45.1234 PM", " 2000-02-29 040506.123500-04:30  "]
    cases = []
    queries = []
    for precision in (0, 3, 6):
        for kind, sql_type, value, singleton in [
            ("time", "time", times, times[3]), ("stamp", "timestamp", stamps, "1999-12-31T23:59:59.999500-07:00")]:
            for receiver, source, paths in [
                ("value", value, [f"$[{i}]" for i in range(len(value))] + ["$", "$.missing", "strict $.missing"]),
                ("query", [[singleton]], ["$", "$[0]", "$[0][0]", "$.missing", "strict $.missing"])]:
                wrapper = " WITH UNCONDITIONAL WRAPPER" if receiver == "query" else ""
                for mode in ("fixed", "row", "bound"):
                    for path in (["$[0]"] if mode == "fixed" else paths):
                        name = f"local-{precision}-{kind}-{receiver}-{mode}"
                        cases.append((name, mode, path))
                        project = (f"JSON_{receiver}('{json.dumps(source)}'::json,'{path}' RETURNING "
                                   f"{sql_type}({precision}){wrapper} NULL ON EMPTY NULL ON ERROR)")
                        formatted = ("split_part(v::text,'.',1)||'.'||rpad(split_part(v::text,'.',2),6,'0')"
                                     if kind == "time" else """to_char(v,'YYYY-MM-DD"T"HH24:MI:SS.US')""")
                        queries.append(f"SELECT coalesce({formatted},'null') FROM (SELECT {project} AS v) r")
    expected = None
    for style in ("ISO, MDY", "ISO, YMD"):
        for zone in ("UTC", "Pacific/Honolulu", "Asia/Kathmandu"):
            observed = run(f"SET DateStyle='{style}';SET TIME ZONE '{zone}';" + ";".join(queries)).splitlines()
            assert len(observed) == len(cases)
            if expected is None:
                expected = observed
            else:
                assert observed == expected, (style, zone)
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE paths(id INTEGER,p TEXT)")
        for (name, mode, path), value in zip(cases, expected, strict=True):
            db.execute("DELETE FROM paths")
            db.execute("INSERT INTO paths VALUES(1,?)", (path,))
            sql = (directory / ("sqlite-literal-" + name + ".sql")).read_text()
            row = db.execute("SELECT * FROM (" + sql + ")", (path,) if mode == "bound" else ()).fetchone()
            assert row == (None if value == "null" else value,), (name, path, value, row)
            db.execute("DROP VIEW IF EXISTS local_result")
            if mode == "bound":
                sql = bound_path_view(sql, path)
            db.execute("CREATE TEMP VIEW local_result(v) AS " + sql)
            assert db.execute("SELECT v FROM local_result WHERE v IS NOT NULL").fetchone() == (None if row[0] is None else row)


def verify_session_inputs(directory, run):
    for receiver, wrapper in (("VALUE", ""), ("QUERY", " WITH UNCONDITIONAL ARRAY WRAPPER")):
        def convert(word, kind):
            return f"""JSON_{receiver}('"{word}"'::json,'$' RETURNING {kind}{wrapper} ERROR ON ERROR)"""
        date = convert("01/02/03", "date")
        stamp = convert("01/02/03 04:05:06", "timestamp")
        for order, expected in (("MDY", "2003-01-02"), ("DMY", "2003-02-01"), ("YMD", "2001-02-03")):
            assert run(f"SET DateStyle='ISO, {order}'; SELECT {date},{stamp};") == expected + "|" + expected + " 04:05:06"
        zone = convert("2024-01-01T00:00:00", "timestamptz")
        local = convert("2024-01-01T00:00:00", "timestamp")
        explicit = convert("2024-01-01T00:00:00+03:30", "timestamptz")
        epoch = convert("epoch", "timestamptz")
        for setting, instant in (("UTC", "2024-01-01 00:00:00"), ("Pacific/Honolulu", "2024-01-01 10:00:00")):
            result = run(f"SET TIME ZONE '{setting}'; SELECT {zone} AT TIME ZONE 'UTC',{local},{explicit} AT TIME ZONE 'UTC',{epoch} AT TIME ZONE 'UTC';")
            assert result == instant + "|2024-01-01 00:00:00|2023-12-31 20:30:00|1970-01-01 00:00:00"
        now = ",".join(convert("now", kind) for kind in ("date", "time", "timestamp", "timestamptz"))
        observed = run("BEGIN; CREATE TEMP TABLE before_query(v int); SELECT " + now +
                       "; SELECT pg_sleep(0.15); SELECT " + now + "; SELECT clock_timestamp()>transaction_timestamp()+interval '0.1 seconds'; ROLLBACK;").splitlines()
        assert observed[0] == observed[-2] and observed[-1] == "t", observed
    errors = run("""SELECT JSON_VALUE('"today"'::json,'$' RETURNING time DEFAULT TIME '07:08:09' ON ERROR),
                         JSON_QUERY('"2024-02-30"'::json,'$' RETURNING date DEFAULT DATE '1999-02-28' ON ERROR);""")
    assert errors == "07:08:09|1999-02-28", errors
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE defaults(id INTEGER, e_time TEXT, e_date TEXT)")
        db.execute("INSERT INTO defaults VALUES(1,'07:08:09.000000','1999-02-28')")
        calls = []
        db.create_function("observed", 1, lambda value: calls.append(value) or value)
        db.execute("CREATE VIEW paths AS SELECT id, observed(e_time) AS error_time, observed(e_date) AS error_date FROM defaults")
        assert db.in_transaction
        for name, value in (("invalid-relative-time", "07:08:09.000000"), ("invalid-calendar", "1999-02-28"),
                            ("compact-offset-query", "1999-02-28"), ("compact-offset-value", "1999-02-28"),
                            ("epoch-instant", "1970-01-01T00:00:00.000000Z")):
            sql = (directory / ("sqlite-literal-" + name + ".sql")).read_text()
            calls.clear()
            assert db.execute(sql).fetchone() == (value,), name
            assert calls == ([] if name == "epoch-instant" else [value]), (name, calls)

def verify_instant_bounds(directory, run):
    inputs = ["0001-01-01T00:00:00+14:00", "0001-01-01T00:00:00.500001+00:00:01",
              "0001-01-01T00:00:00.500000+00:00:01", "0001-01-01T00:00:00.999501+00:00:01",
              "0001-01-01T00:00:00.999500+00:00:01", "9999-12-31T23:59:59.499999Z",
              "9999-12-31T23:59:59.500000Z", "9999-12-31T23:59:59-00:00:01"]
    cases = []
    queries = []
    for index, text in enumerate(inputs):
        for precision in (0, 3, 6):
            for operation, wrapper in (("value", ""), ("query", " WITH UNCONDITIONAL ARRAY WRAPPER")):
                cases.append(f"instant-range-{index}-{precision}-{operation}")
                result = f"""JSON_{operation}('"{text}"'::json, '$' RETURNING timestamptz({precision}){wrapper}
                    DEFAULT TIMESTAMPTZ '1997-01-01 00:00:00Z' ON ERROR)"""
                queries.append(f"""SELECT CASE WHEN v < TIMESTAMPTZ '0001-01-01Z' OR v >= TIMESTAMPTZ '10000-01-01Z'
                    THEN 'outside' ELSE to_char(v, 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"') END FROM (SELECT {result} v) x""")
    expected = run("SET TIME ZONE 'UTC';" + ";".join(queries)).splitlines()
    assert len(expected) == 48 and 0 < expected.count("outside") < len(expected)
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE paths(id INTEGER, error_instant TEXT)")
        db.execute("INSERT INTO paths VALUES(1,'1997-01-01T00:00:00.000000Z')")
        for case, value in zip(cases, expected, strict=True):
            sql = (directory / ("sqlite-literal-" + case + ".sql")).read_text()
            db.execute("DROP VIEW IF EXISTS checked_result")
            db.execute("CREATE TEMP VIEW checked_result(v) AS " + bound_path_view(sql, "$"))
            assert db.execute("SELECT v FROM checked_result WHERE 0").fetchall() == []
            assert db.execute("SELECT CASE WHEN 0 THEN v ELSE 17 END FROM checked_result").fetchone() == (17,)
            for statement in ("SELECT v FROM checked_result", "SELECT 1 FROM checked_result WHERE v IS NOT NULL"):
                try:
                    row = db.execute(statement).fetchone()
                except sqlite3.OperationalError as exc:
                    assert value == "outside" and "integer overflow" in str(exc), (case, exc, value)
                else:
                    assert value != "outside" and row == ((value,) if statement.startswith("SELECT v") else (1,)), (case, row, value)

def verify_short_date_order(directory, run):
    dates = [f"{n:02}/{n:02}/{n:02}" for n in range(1, 13)]
    with sqlite3.connect(":memory:") as db:
        visits = []
        db.create_function("fallback", 0, lambda: visits.append(1) or "1997-01-01")
        db.create_function("empty", 0, lambda: visits.append(2) or "1991-01-01")
        db.execute("CREATE TABLE calendar_rows(id INTEGER PRIMARY KEY)")
        db.execute("INSERT INTO calendar_rows VALUES(1)")
        db.execute("CREATE VIEW paths AS SELECT id, fallback() error_date, empty() empty_date FROM calendar_rows")
        doc = json.dumps({"v": [["2000-02-29", "23:45:54.123500-04:30"]], "other": "now"})
        for name, mode in (("plain", ""), ("conditional", " WITH CONDITIONAL WRAPPER"), ("wrapped", " WITH UNCONDITIONAL WRAPPER")):
            for stem, typ, fmt in (("date", "date", "YYYY-MM-DD"), ("time", "time(3)", "HH24:MI:SS.US"),
                    ("stamp", "timestamp(3)", 'YYYY-MM-DD"T"HH24:MI:SS.US'), ("instant", "timestamptz(3)", 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"')):
                expr = f"JSON_QUERY('{doc}'::json,'strict $.v[0]' RETURNING {typ}{mode} NULL ON ERROR)"
                if stem == "time":
                    expr = "date '2000-01-01'+" + expr
                if stem == "instant":
                    expr += " AT TIME ZONE 'UTC'"
                case = (directory / f"sqlite-literal-paired-{stem}-{name}.sql").read_text()
                visits.clear()
                actual = db.execute("SELECT * FROM (" + case + ")").fetchone()[0]
                for zone in ("UTC", "America/New_York"):
                    expected = run(f"SET TIME ZONE '{zone}'; SELECT to_char({expr},'{fmt}')")
                    assert actual == expected and not visits, (name, stem, actual, expected, visits)
        value = (directory / "sqlite-literal-paired-component-value.sql").read_text()
        visits.clear()
        assert db.execute(value).fetchone() == ("1997-01-01",) and visits == [1]
        assert run(f"SELECT JSON_VALUE('{doc}'::json,'strict $.v[0]' RETURNING date DEFAULT DATE '1997-01-01' ON ERROR)") == "1997-01-01"
        # JSON_VALUE rejects the selected array before interpreting its nested relative clock.
        invalid = (directory / "sqlite-literal-relative-array-value.sql").read_text()
        visits.clear()
        assert db.execute(invalid).fetchone() == ("1997-01-01",) and visits == [1]
        assert run("""SELECT JSON_VALUE('{"w":[["now"]]}'::json,'$.w' RETURNING date
            DEFAULT DATE '1997-01-01' ON ERROR)""") == "1997-01-01"
        plural = (directory / "sqlite-literal-short-order-list-default.sql").read_text()
        for path, outcome, trace in (("$", "1997-01-01", [1]), ("$[1]", "2002-02-02", []), ("$.missing", "1991-01-01", [2])):
            visits.clear()
            assert db.execute(plural, (path,)).fetchone() == (outcome,) and visits == trace, (path, trace, visits)
            reference = run(f"""SELECT JSON_QUERY('{json.dumps(dates)}'::json,'{path}' RETURNING date WITH UNCONDITIONAL WRAPPER
                DEFAULT DATE '1991-01-01' ON EMPTY DEFAULT DATE '1997-01-01' ON ERROR)""")
            assert reference == outcome, (path, reference)
        for receiver in ("value", "query"):
            for order, expected in {
                "MDY": ["2040-01-01", "2000-02-29", "04:05:06", "04:05:06"],
                "DMY": ["2040-01-01", "null", "04:05:06", "04:05:06"],
                "YMD": ["null", "null", "null", "null"],
            }.items():
                inputs = (("01/01/40", "date"), ("02/29/00", "date"),
                          ("01/01/40 04:05:06+0330", "time"), ("02/02/29 04:05:06", "time"))
                statements = [f"SELECT coalesce(JSON_{receiver}(to_json('{word}'::text),'$' RETURNING {target} NULL ON ERROR)::text,'null')"
                              for word, target in inputs]
                assert run(f"SET DateStyle='ISO,{order}';" + ";".join(statements)).splitlines() == expected
            for index, invalid in ((4, "13/13/13"), (5, "00/00/00 04:05:06")):
                sql = (directory / f"sqlite-literal-short-order-{receiver}-invalid-{index}.sql").read_text()
                visits.clear()
                value, = db.execute(sql).fetchone()
                assert value == "1997-01-01" and visits == [1], (receiver, invalid, value, visits)
                for order in ("MDY", "DMY", "YMD"):
                    reference = run(f"""SET DateStyle='ISO,{order}'; SELECT JSON_{receiver}(to_json('{invalid}'::text),'$'
                        RETURNING date DEFAULT DATE '1997-01-01' ON ERROR)""")
                    assert reference.strip() == value
            for kind, pg_type, fmt in (("date", "date", "YYYY-MM-DD"), ("time", "time(3)", "HH24:MI:SS.US"),
                                       ("clock", "time(3)", "HH24:MI:SS.US"),
                                       ("timestamp", "timestamp(3)", 'YYYY-MM-DD"T"HH24:MI:SS.US')):
                samples = dates if kind == "date" else [d + " 04:05:06.1236" for d in dates]
                if kind == "clock":
                    samples = ["01/01/02 04:05:06.1236", "12/01/09 04:05:06.1236+03:30", "04/06/08 04:05:06.1236-0230",
                               "01/01/31 04:05:06.1236", "02/02/28 04:05:06.1236"]
                value = json.dumps(samples)
                paths = [f"$[{i}]" for i in range(len(samples))] + ["$", "$.missing", "strict $.missing"]
                expression = f"JSON_{receiver}('{value}'::json,p::jsonpath RETURNING {pg_type} NULL ON ERROR)"
                # PostgreSQL formats a standalone time through a same-day timestamp.
                if kind in ("time", "clock"):
                    expression = f"(date '2000-01-01' + {expression})"
                selected = ",".join(f"('{p}',{i})" for i, p in enumerate(paths))
                query = f"SELECT coalesce(to_char({expression},'{fmt}'),'null') FROM (VALUES {selected}) paths(p,i) ORDER BY i"
                case = (directory / f"sqlite-literal-short-order-{receiver}-{kind}.sql").read_text()
                actual = [db.execute(case, (p,)).fetchone()[0] or "null" for p in paths]
                for order in ("MDY", "DMY", "YMD"):
                    reference = run(f"SET DateStyle='ISO,{order}';" + query).splitlines()
                    assert actual == reference, (receiver, kind, order, actual, reference)


def verify_literal_choices(directory, run):
    west = """'["2000-01-01 00:00:00-0230"]'::json"""
    east = """'["2000-01-01 00:00:00+8:59:59"]'::json"""
    searched = f"CASE WHEN pick=1 THEN {west} END"
    sources = {"searched": searched, "simple": f"CASE pick WHEN 1 THEN {west} ELSE {east} END",
               "coalesce": f"coalesce({searched},{east})", "constant": f"coalesce({west},{east})"}
    with sqlite3.connect(":memory:") as db:
        calls = []
        db.create_function("observed", 2, lambda role, value: calls.append(role) or value)
        db.execute("CREATE TABLE flags(id INTEGER)")
        db.executemany("INSERT INTO flags VALUES(?)", [(1,), (2,)])
        db.execute("CREATE VIEW paths AS SELECT id, observed('pick',id) pick, observed('error','1997-01-01T00:00:00.000000Z') error_instant FROM flags")
        for shape, source in sources.items():
            for receiver, wrapper in (("value", ""), ("query", " WITH UNCONDITIONAL ARRAY WRAPPER")):
                sql = (directory / f"sqlite-literal-choice-instant-{shape}-{receiver}.sql").read_text()
                for path in ("$[0]", "$.absent"):
                    expression = f"""JSON_{receiver}({source},'{path}' RETURNING timestamptz{wrapper} NULL ON EMPTY NULL ON ERROR)"""
                    expected = run(f"""SET TIME ZONE 'UTC'; SELECT coalesce(to_char({expression},'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),'null')
                        FROM (VALUES(1),(2)) flags(pick) ORDER BY pick""").splitlines()
                    calls.clear()
                    actual = [row[0] or "null" for row in db.execute(sql, (path,))]
                    assert actual == expected and calls == ([] if shape == "constant" else ["pick", "pick"]), (shape, receiver, path, actual, expected, calls)
