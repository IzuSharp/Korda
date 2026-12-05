"""Check selected JSON documents and evaluation order against PostgreSQL SQL/JSON."""

from decimal import Decimal
import math
import sqlite3
import struct


def verify_temporal(directory, run):
    inputs = [
        ("2024-02-29T23:59:59.999999", "1999-12-31T23:59:59.999500"),
        ("2000-01-01T00:00:00.000500", "2024-02-29T12:34:56.555555"),
        (None, "2024-02-29T12:34:56.555555"),
        ("2024-02-29T12:34:56.555555", None),
    ]
    rows = [1, 0, 1, -1, 0]
    with sqlite3.connect(":memory:") as sqlite:
        sqlite.execute("CREATE TABLE stamp_choices(i INTEGER, pick INTEGER)")
        calls = []
        sqlite.create_function("tick_pick", 1, lambda value: calls.append(value) or value)
        for left, right in inputs:
            def pg_value(value):
                return "NULL::timestamp" if value is None else "'" + value + "'::timestamp"
            for label in ("searched", "simple", "coalesced", "field-searched", "field-simple", "field-coalesced"):
                form = label.removeprefix("field-")
                choose = {
                    "searched": "CASE WHEN pick=1 THEN a ELSE b END",
                    "simple": "CASE pick WHEN 1 THEN a ELSE b END",
                    "coalesced": "COALESCE(CASE WHEN pick=1 THEN a END,b)",
                }[form]
                if label.startswith("field-"):
                    # A NULL scalar can take COALESCE's fallback; an array containing
                    # JSON null remains a non-null document.
                    input_columns = f"{pg_value(left)} a,{pg_value(right)} b"
                    document = f"json_build_object('stamp',json_build_array({choose}))"
                    path = "$.stamp[0]"
                else:
                    input_columns = f"json_build_array({pg_value(left)}) a,json_build_array({pg_value(right)}) b"
                    document, path = choose, "$[0]"
                for receiver in ("value", "query"):
                    sql = (directory / f"sqlite-temporal-choice-{label}-{receiver}.sql").read_text()
                    ref = (f"SELECT coalesce(to_char(JSON_{receiver.upper()}({document}, '{path}' "
                           """RETURNING timestamp(3) NULL ON ERROR), 'YYYY-MM-DD"T"HH24:MI:SS.US'), 'null') """
                           f"FROM (VALUES {','.join(f'({i},{p})' for i,p in enumerate(rows))}) r(i,pick), "
                           f"(SELECT {input_columns}) docs ORDER BY i")
                    sqlite.executemany("INSERT INTO stamp_choices VALUES (?,?)", enumerate(rows))
                    calls.clear()
                    actual = [row[0] or "null" for row in sqlite.execute(sql, (left, right))]
                    assert actual == run(ref).splitlines() and calls == rows, (label, receiver, left, right, actual, calls)
                    sqlite.execute("DELETE FROM stamp_choices")
                    calls.clear()
                    assert list(sqlite.execute(sql, (left, right))) == [] and not calls


def verify_dynamic_temporal(directory, run):
    types = {
        "date": ("date", "date", "2024-02-29", "1999-12-31", "2001-01-01", "YYYY-MM-DD"),
        "time": ("time", "time(3)", "12:00:59.999500", "01:00:00.000000", "22:00:00.000000", "HH24:MI:SS.US"),
        "timestamp": ("timestamp", "timestamp(3)", "1999-12-31T23:59:59.999500",
                      "1999-12-30T00:00:00.000000", "2024-03-01T00:00:00.000000", 'YYYY-MM-DD"T"HH24:MI:SS.US'),
        "date-as-stamp": ("date", "timestamp(3)", "0001-01-01",
                          "1999-12-30T00:00:00.000000", "2024-03-01T00:00:00.000000", 'YYYY-MM-DD"T"HH24:MI:SS.US'),
        "stamp-as-date": ("timestamp", "date", "9999-12-31T23:59:59.999999", "1999-12-31", "2001-01-01", "YYYY-MM-DD"),
        "utc": ("timestamptz", "timestamp(3) with time zone", "2024-02-29T23:59:59.999500Z",
                "1999-12-30T00:00:00.000000Z", "2024-03-02T00:00:00.000000Z", 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),
    }
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE paths(id INTEGER, path TEXT)")
        calls = []
        db.create_function("observed_path", 1, lambda path: calls.append(path) or path)
        for name, (carrier, target, source, empty, error, fmt) in types.items():
            for form, wrapper in [("value", ""), ("query", ""), ("conditional", "WITH CONDITIONAL WRAPPER"),
                                  ("unconditional", "WITH UNCONDITIONAL WRAPPER")]:
                bound = (directory / f"sqlite-temporal-dynamic-{name}-bound-{form}.sql").read_text()
                column = (directory / f"sqlite-temporal-dynamic-{name}-column-{form}.sql").read_text()
                paths = (["$.v[0]", '$."v"[0]', "$.missing", "strict $.missing", "$.v", "$", "$.v[1]"] if form == "value" else
                         ["$", "$[0]", "$[0][0]", "$[1]", "strict $[1]", "$.missing", "strict $.missing"])
                for value in [source, None]:
                    literal = "NULL" if value is None else f"'{value}'"
                    array = f"json_build_array({literal}::{carrier})"
                    document = f"json_build_object('v',{array})" if form == "value" else f"json_build_array({array})"
                    receiver = "JSON_VALUE" if form == "value" else "JSON_QUERY"
                    # Isolate each PostgreSQL 18.0 operation from the previous path's NULL flag.
                    oracle = [f"""SELECT coalesce(to_char({receiver}({document},
                        '{path}' RETURNING {target} {wrapper} DEFAULT '{empty}'::{target} ON EMPTY DEFAULT '{error}'::{target} ON ERROR),
                        '{fmt}'), '<null>')""" for path in paths]
                    expected = [None if item == '<null>' else item for item in run("SET TIME ZONE 'UTC'; " + ";".join(oracle)).splitlines()]
                    actual = [db.execute(bound, (value, path, empty, error)).fetchone()[0] for path in paths]
                    assert actual == expected, (name, form, value, expected, actual)
                    literal_results = [db.execute((directory / f"sqlite-temporal-dynamic-{name}-literal-{i}-{form}.sql").read_text(),
                                                  (value, empty, error)).fetchone()[0] for i in range(len(paths))]
                    assert literal_results == expected, (name, form, value, expected, literal_results)
                    db.executemany("INSERT INTO paths VALUES (?,?)", enumerate(paths))
                    calls.clear()
                    actual = [row[0] for row in db.execute(column, (value, empty, error))]
                    assert actual == expected and calls == paths, (name, form, value, actual, calls)
                    db.execute("DELETE FROM paths")
                    calls.clear()
                    assert list(db.execute(column, (value, empty, error))) == [] and not calls
                db.execute("INSERT INTO paths VALUES (0,'$[*]')")
                try:
                    db.execute(column, (None, empty, error)).fetchall()
                except sqlite3.OperationalError as fault:
                    assert "KORDA-SQLITE-JSON-COLUMN-PATH" in str(fault), fault
                else:
                    raise AssertionError("An invalid row path bypassed the SQLite temporal evaluation.")
                db.execute("DELETE FROM paths")


def verify_integral_floats(directory, run):
    samples = [(9007199254740993, -9007199254740993), (16777217, -16777217),
               (9223372036854775807, -9223372036854775808), (None, 3), (7, None)]
    rows = [(0, 1, "$.v[0]"), (1, 0, "$.v[0]"), (2, 1, "$.absent"), (3, 0, "strict $.absent"),
            (4, 1, "$"), (5, 0, "$.v"), (6, 1, "$.v[1]")]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE choice_docs(id INTEGER PRIMARY KEY, pick INTEGER, path TEXT)")
        calls = []
        db.create_function("watch_pick", 1, lambda pick: calls.append(pick) or pick)
        for width, target, send, fmt in (("single", "real", "float4send", ">f"), ("double", "double precision", "float8send", ">d")):
            for receiver in ("value", "query"):
                for label in ("literal", "bound", "row", "mixed"):
                    sql = (directory / f"sqlite-integral-float-{label}-{receiver}-{width}.sql").read_text()
                    for a, b in samples:
                        left, right = ("NULL::bigint" if v is None else f"({v})::bigint" for v in (a, b))
                        selected = (f"CASE pick WHEN 1 THEN {left} ELSE {right} END" if label == "mixed" else
                                    f"COALESCE(CASE WHEN pick=1 THEN {left} END,{right})")
                        doc = f"jsonb_build_object('v',jsonb_build_array({selected}))"
                        if label == "mixed":
                            doc = f"({doc} || jsonb_build_object('other','NaN'::text))"
                        for bound_path in (["$.v[0]", "$.absent", "strict $.missing", "$"] if label == "bound" else [None]):
                            oracle = []
                            for _, pick, row_path in rows:
                                path = row_path if label == "row" else bound_path or "$.v[0]"
                                oracle.append(f"""SELECT coalesce(encode({send}(JSON_{receiver.upper()}({doc},'{path}' RETURNING {target}
                                    DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)),'hex'),'null') FROM (VALUES ({pick})) input(pick)""")
                            expected = run(";".join(oracle)).splitlines()
                            args = (a, b, bound_path) if label == "bound" else (a, b)
                            db.executemany("INSERT INTO choice_docs VALUES (?,?,?)", rows)
                            calls.clear()
                            actual = ["null" if v is None else struct.pack(fmt, v).hex() for v, in db.execute(sql, args)]
                            assert actual == expected and calls == ([] if label == "mixed" else [r[1] for r in rows]), (label, receiver, width, a, b, actual, expected, calls)
                            db.execute("DELETE FROM choice_docs")
                            calls.clear()
                            assert list(db.execute(sql, args)) == [] and not calls


def verify_integer_float_ties(db, directory, run):
    # Cover each Int64-to-binary32 tie, with either parity of the retained
    # low bit on both sides of zero. The sent bytes come from real PostgreSQL.
    samples = {0, 1, -1, -(1 << 63), (1 << 63)-1}
    for shift in range(1, 40):
        for mantissa in (1 << 23, (1 << 23)+1):
            midpoint = (mantissa << shift) + (1 << (shift-1))
            samples.update(sign * (midpoint + offset) for sign in (-1, 1) for offset in (-1, 0, 1))
    values_sql = ",".join(f"({i},({value})::bigint)" for i,value in enumerate(sorted(samples)))
    reference = run(f"SELECT encode(float4send(JSON_VALUE(jsonb_build_array(n),'$[0]' RETURNING real)),'hex') "
                    f"FROM (VALUES {values_sql}) t(i,n) ORDER BY i").splitlines()
    point = (directory / "sqlite-float-sequence-numeric-value-single.sql").read_text()
    actual = [struct.pack(">f", db.execute(point,(value,None)).fetchone()[0]).hex() for value in sorted(samples)]
    assert actual == reference, [(value,a,b) for value,a,b in zip(sorted(samples),actual,reference) if a != b]


def verify_float_sequences(directory, run):
    import json
    paths = {"wildcard":"$.n[*]", "range":"$.n[0 to 1]", "positive":"$.n[*] ? (@ > 0)",
             "numeric":'$.n[*] ? (@.type() == "number")', "strict":"strict $.missing[*]",
             "empty":"$.n[1 to 0]", "null":"$.n[*] ? (@ == null)"}
    values = [(9007199254740993,-9007199254740993), (16777217,None), (None,None),
              (-9223372036854775808,9223372036854775807), (3,4)]
    with sqlite3.connect(":memory:") as db:
        verify_integer_float_ties(db, directory, run)
        for key, path in paths.items():
            for receiver in ("value", "query"):
                for width, target, send, fmt in (("single","real","float4send",">f"), ("double","double precision","float8send",">d")):
                    sql = (directory / f"sqlite-float-sequence-{key}-{receiver}-{width}.sql").read_text()
                    oracle = [f"SELECT coalesce(encode({send}(JSON_{receiver.upper()}('{json.dumps({'n': pair})}'::jsonb,'{path}' "
                              f"RETURNING {target} DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)),'hex'),'null')" for pair in values]
                    expected = run(";".join(oracle)).splitlines()
                    actual = ["null" if value is None else struct.pack(fmt,value).hex()
                              for pair in values for value, in db.execute(sql,pair)]
                    assert actual == expected, (key,receiver,width,expected,actual)
                    # A stored view is parsed when it is defined and expanded
                    # when queried. Exercise both stock SQLite parser depths.
                    # Have SQLite expand its actual bound variables. Its GLOB
                    # string literals can also contain question marks.
                    expanded = []
                    db.set_trace_callback(expanded.append)
                    try:
                        db.execute(sql, values[0]).fetchone()
                    finally:
                        db.set_trace_callback(None)
                    definition, = expanded
                    db.execute("DROP VIEW IF EXISTS selected_numbers")
                    db.execute("CREATE TEMP VIEW selected_numbers AS " + definition)
                    value, = db.execute("SELECT * FROM selected_numbers").fetchone()
                    assert ("null" if value is None else struct.pack(fmt, value).hex()) == expected[0]




def verify_literal_domains(directory, run):
    import json
    numbers = r'{"\u006e":[1.0000000596046447753906250000000000001,9.75527957177886534878744040434e23,1e309,-0.0,null],"v.dot":[3.25]}'
    numeric_paths = ["$.n[0]", "$.n[1]", "$.n[2]", "$.n[3]", "$.n[4]", '$."v.dot"[0]', "$.absent", "strict $.absent", "$"]
    temporals = [
        ("date", "2024-02-29", "date", "YYYY-MM-DD"),
        ("time", "23:59:59.999500", "time(3)", "HH24:MI:SS.US"),
        ("timestamp", "1999-12-31T23:59:59.999500", "timestamp(3)", 'YYYY-MM-DD"T"HH24:MI:SS.US'),
        ("utc", "2024-02-29T23:59:59.999500Z", "timestamptz(3)", 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),
    ]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE paths(id INTEGER PRIMARY KEY, p TEXT)")
        def compare(name, source, paths, fixed, expression, encode):
            db.execute("DELETE FROM paths")
            db.executemany("INSERT INTO paths VALUES (?,?)", enumerate(paths))
            for mode in ("bound", "row", "fixed"):
                sql = (directory / ("sqlite-literal-" + name + "-" + mode + ".sql")).read_text()
                for parameter in paths if mode == "bound" else (None,):
                    chosen = [parameter or (fixed if mode == "fixed" else path) for path in paths]
                    statements = ["SELECT coalesce(" + expression.format(doc="'" + source + "'::jsonb", path="'" + path + "'") +
                                  ",'null')" for path in dict.fromkeys(chosen)]
                    cells = dict(zip(dict.fromkeys(chosen), run("SET TIME ZONE 'UTC';" + ";".join(statements)).splitlines(), strict=True))
                    expected = [cells[path] for path in chosen]
                    actual = ["null" if value is None else encode(value) for value, in db.execute(sql, (parameter,) if mode == "bound" else ())]
                    assert expected == actual, (name, mode, parameter, expected, actual)
        doc = '{"n":[1,1.0000000596046447753906250000000000001],"d.key":[["2024-02-29"]],"unrelated":"NaN","flag":true}'
        db.execute("INSERT INTO paths VALUES(0,'$')")
        for name, receiver, path, target, rendering, encode in [
            ("single","value","strict $.n[last]","real","encode(float4send(extracted),'hex')",lambda v: struct.pack(">f",v).hex()),
            ("double","value","strict $.n[last]","double precision","encode(float8send(extracted),'hex')",lambda v: struct.pack(">d",v).hex()),
            ("date-value","value",'strict $."d.key"[0][0]',"date","extracted::text",str),
            ("date-query","query",'strict $."d.key"[last]',"date","extracted::text",str)]:
            sql = (directory / ("sqlite-literal-mixed-" + name + ".sql")).read_text()
            expected = run(f"SELECT {rendering} FROM (SELECT JSON_{receiver.upper()}('{doc}'::jsonb,'{path}' "
                           f"RETURNING {target} ERROR ON ERROR) AS extracted) v")
            actual, = db.execute(sql).fetchone()
            assert expected == encode(actual), (name, expected, actual)

        for width, target, send, fmt in (("single", "real", "float4send", ">f"), ("double", "double precision", "float8send", ">d")):
            compare("number-" + width, numbers, numeric_paths, "$.n[1]",
                    f"encode({send}(JSON_VALUE({{doc}},{{path}} RETURNING {target} DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)),'hex')",
                    lambda value: struct.pack(fmt, value).hex())
            words = '{"n":["-0","-0.000","1.0000000596046447753906250000000000001","9.75527957177886534878744040434e23","1e309","1e-324",0,-0.0,null,"  -1.25e+1  "]}'
            word_paths = [f"$.n[{index}]" for index in range(10)] + ["$.missing", "strict $.missing", "$"]
            compare("numeric-strings-" + width, words, word_paths, "$.n[0]",
                    f"encode({send}(JSON_VALUE({{doc}},{{path}} RETURNING {target} DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)),'hex')",
                    lambda value: struct.pack(fmt, value).hex())
        for name, value, target, pattern in temporals:
            for receiver in ("value", "query"):
                doc = json.dumps({"v":[value, None]} if receiver == "value" else [[value]], separators=(",", ":"))
                paths = (["$.v[0]", "$.v[1]", "$.v", "$.absent", "strict $.absent", "$"] if receiver == "value" else
                         ["$[0]", "$[0][0]", "$", "$[1]", "strict $.absent", "$.absent"])
                compare(name + "-" + receiver, doc, paths, paths[0],
                        f"to_char(JSON_{receiver.upper()}({{doc}},{{path}} RETURNING {target} NULL ON EMPTY NULL ON ERROR),'{pattern}')",
                        str)


def verify(directory, run):
    verify_literal_domains(directory, run)
    verify_float_sequences(directory, run)
    verify_integral_floats(directory, run)
    verify_temporal(directory, run)
    verify_dynamic_temporal(directory, run)
    verify_stored_choices(directory, run)


def verify_stored_choices(directory, run):
    cases = [
        (1, '{"n":9.75527957177886534878744040434e23}', '{"n":"NaN"}'),
        (0, '{"n":"NaN"}', '{"n":1.0000000596046447753906250000000000001}'),
        (1, None, '{"n":3.5}'), (0, '{"n":-2.25}', None), (0, None, None),
        (1, 'null', '{"n":7}'), (0, '{"n":1}', '{}'), (1, '{"n":[2,3]}', '{"n":4}'),
        (1, '{"n":"0x1.000000000000080000001p0"}', '{"n":"NaN"}'),
        (0, '{"n":"-0"}', '{"n":9007199254740993}'),
        (1, '{"n":9223372036854775808}', '{"n":"0xff"}'), (0, None, '{"n":"-inf"}'),
    ]
    forms = {"coalesce": "COALESCE(choice_a(a),choice_b(b))",
             "searched": "CASE WHEN pick=1 THEN choice_a(a) ELSE choice_b(b) END",
             "simple": "CASE pick WHEN 1 THEN choice_a(a) ELSE choice_b(b) END",
             "nested": "COALESCE(CASE WHEN pick=1 THEN choice_a(a) ELSE choice_b(b) END,choice_b(b))"}
    setup = ["CREATE TEMP TABLE choice_docs(id integer,pick integer,a jsonb,b jsonb)",
             "CREATE TEMP TABLE calls(i serial,role text)"]
    for role in ("a", "b"):
        setup.append(f"""CREATE FUNCTION pg_temp.choice_{role}(v jsonb) RETURNS jsonb VOLATILE LANGUAGE plpgsql
            AS $$ BEGIN INSERT INTO calls(role) VALUES ('{role}'); RETURN v; END $$""")

    def word(doc):
        return "NULL" if doc is None else "'" + doc.replace("'", "''") + "'::jsonb"

    calls = []
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE choice_docs(id integer, pick integer, a text, b text)")

        def watcher(role):
            def watch(value):
                calls.append(role)
                return value
            return watch

        for role in ("a", "b"):
            db.create_function("choice_" + role, 1, watcher(role))
        for label, form in forms.items():
            targets = [("single", "real", "float4send", ">f"), ("double", "double precision", "float8send", ">d")]
            selections = [(suffix + "-" + width, receiver, path, target, sender, fmt, policy)
                          for width, target, sender, fmt in targets for suffix, receiver, path, policy in [
                              ("", "JSON_QUERY", "$.n", "NULL ON ERROR"), ("-stored", "JSON_VALUE", "$.n", "NULL ON ERROR"),
                              ("-filter", "JSON_VALUE", '$.n ? (@.type() == "number")', "DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR"),
                              ("-absolute", "JSON_VALUE", "$.n.abs()", "DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR")]]
            selections += [("-integer-" + receiver.lower(), "JSON_" + receiver, "$.n", "numeric", None, None, "NULL ON ERROR")
                           for receiver in ("VALUE", "QUERY")]
            for suffix, receiver, path, target, sender, fmt, policies in selections:
                sql = (directory / f"sqlite-choice-{label}{suffix}.sql").read_text()
                commands = list(setup)
                expression = form.replace("choice_", "pg_temp.choice_")
                result = f"{receiver}({expression},'{path}' RETURNING {target} {policies})"
                wire = f"encode({sender}({result}),'hex')" if sender else f"({result})::text"
                for pick, left, right in cases:
                    commands.extend(["DELETE FROM choice_docs", "DELETE FROM calls",
                        f"INSERT INTO choice_docs VALUES (1,{pick},{word(left)},{word(right)})",
                        f"SELECT coalesce({wire},'null') FROM choice_docs",
                        "SELECT 'calls=' || coalesce(string_agg(role,'' ORDER BY i),'') FROM calls"])
                observed = run(";\n".join(commands)).splitlines()
                assert len(observed) == 2 * len(cases), observed
                for i, (pick, left, right) in enumerate(cases):
                    db.execute("DELETE FROM choice_docs")
                    db.execute("INSERT INTO choice_docs VALUES (1,?,?,?)", (pick, left, right))
                    calls.clear()
                    wire = observed[2*i]
                    if wire == "null":
                        expected, error = None, None
                    elif fmt:
                        expected = struct.unpack(fmt, bytes.fromhex(wire))[0]
                        error = "KORDA-SQLITE-UNREPRESENTABLE-FLOAT-NAN" if math.isnan(expected) else None
                    else:
                        expected = Decimal(wire)
                        fits = expected.is_finite() and expected == expected.to_integral_value() and -(1<<63) <= expected < (1<<63)
                        error = None if fits else "integer overflow"
                    try:
                        value, = db.execute(sql).fetchone()
                    except sqlite3.OperationalError as exc:
                        assert error and error in str(exc), (suffix, label, i, wire, exc)
                    else:
                        assert not error and value == expected, (suffix, label, i, wire, value)
                        if fmt and value is not None:
                            assert struct.pack(fmt,value).hex() == wire
                        elif value is not None:
                            assert type(value) is int
                    assert "calls=" + "".join(calls) == observed[2*i+1], (label, suffix, i, calls, observed)
                db.execute("DELETE FROM choice_docs")
                calls.clear()
                assert db.execute(sql).fetchall() == [] and not calls
