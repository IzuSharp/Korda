"""Check SQLite signed INTEGER transport after PostgreSQL SQL/JSON NUMERIC coercion."""
from decimal import Decimal
import json
import sqlite3

from sqlite_json_paths import bound_path_view


def verify(directory, run):
    verify_document_conversion(directory, run)
    tokens = ["0", "1", "-1", "1.000", "-0.000", "1.23e4", "1.5", "-1.5",
              "9007199254740993", "9223372036854775807", "-9223372036854775808",
              "9223372036854775808", "-9223372036854775809", "-9223372036854775808.000",
              "9223372036854775807.1", "1e30", "1e-120", "0e1000",
              *map(json.dumps, ["0xff", "  +0b1_01  ", "-0o1_77", "0x10000000000000000000000000000",
                                ".500", "1.2e2", "NaN", "inf", "-Infinity", "1__0", "4a",
                                "1e131072", "0e-16384", "1e-16383", "0e1073741824"]),
              "true", "false", "[]", "[4]", "{}", "null"]
    cases = [('{"n":' + token + '}', "$.n") for token in tokens] + [("{}", "$.n"), (None, "$.n")]
    dynamic = [("{}", "strict $.n"), ('{"n":[2,3]}', "$.n[1]"), ('{"v.k":4}', '$."v.k"'), ("[null]", "$[0]")]
    row_wildcards = [
        ('{"n":[4]}', "$.n[*]"), ('{"n":[1,2]}', "$.n[*]"), ('{"n":[]}', "strict $.n[*]"),
        ('{"n":5}', "$.n[*]"), ('{"n":5}', "strict $.n[*]"), ("{}", "strict $.n[*]"),
        ('{"v":[{"n":[4]}]}', "$.v[*].n[*]"), ('{"n":[9223372036854775808]}', "$.n[*]"),
        ('{"n":[1,9223372036854775808]}', "$.n[*]"), ('{"n":[null]}', "$.n[*]"),
    ]
    selections = {"items": "strict $.n[*]", "members": "strict $.n.*", "range": "$.n[0 to last]",
                  "positive": "$.n[*] ? (@ > 0)", "numeric": '$.n[*] ? (@.type() == "number")'}
    containers = [None, "{}", '{"n":null}', '{"n":[]}', '{"n":{}}', '{"n":23}', '{"n":[null]}',
                  '{"n":[1,2]}', '{"n":[-3,9]}', '{"n":{"a":0,"b":1}}',
                  '{"n":[0,9223372036854775808]}', '{"n":{"a":[1],"b":null}}']
    elements = ["1.00", "-9223372036854775808", "9223372036854775808", "1.5", '"-0x80"', '"not numeric"']
    for element in elements:
        containers.extend(['{"n":[' + element + ']}', '{"n":{"v":' + element + '}}'])
    bounds = -(1 << 63), (1 << 63) - 1
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE stored_integer(d TEXT,p TEXT,e INTEGER,r INTEGER)")
        calls = []
        for role in ("empty", "error"):
            db.create_function("integer_" + role, 1, lambda value, role=role: calls.append(role) or value)
        for label, receiver, wrapper in [("value", "VALUE", ""), ("query", "QUERY", ""),
                                         ("conditional", "QUERY", " WITH CONDITIONAL WRAPPER"),
                                         ("array", "QUERY", " WITH UNCONDITIONAL WRAPPER")]:
            for kind in ("fixed", "bound", "row", *selections):
                inputs = ([(doc, selections[kind]) for doc in containers] if kind in selections
                          else cases if kind == "fixed" else cases + dynamic + (row_wildcards if kind == "row" else []))
                values = ",".join(f"({index}," + ("NULL" if doc is None else "'" + doc + "'") + ",'" + path + "')"
                                  for index, (doc, path) in enumerate(inputs))
                expression = f"JSON_{receiver}(d::json,p::jsonpath RETURNING numeric{wrapper} DEFAULT 31 ON EMPTY DEFAULT -17 ON ERROR)"
                expected = json.loads(run(f"SELECT json_agg(CASE WHEN d IS NULL THEN NULL ELSE ({expression})::text END ORDER BY i) "
                                          f"FROM (VALUES {values}) inputs(i,d,p)"))
                sql = (directory / f"sqlite-stored-integer-{kind}-{label}.sql").read_text()
                # Exercise SQLite's native parser when the compiled projection is
                # composed or stored as a view. Views cannot bind a parameter.
                definition = sql if kind != "bound" else bound_path_view(sql, "$.n")
                db.execute("DROP VIEW IF EXISTS stored_result")
                db.execute("CREATE TEMP VIEW stored_result AS " + definition)
                db.execute("DELETE FROM stored_integer")
                view_doc = ('{"n":{"v":9007199254740993}}' if kind == "members" else
                            '{"n":[9007199254740993]}' if kind in selections else '{"n":9007199254740993}')
                db.execute("INSERT INTO stored_integer VALUES(?,'$.n',31,-17)", (view_doc,))
                direct, = db.execute("SELECT n FROM stored_result WHERE n IS NOT NULL").fetchone()
                assert direct == (-17 if label == "array" else 9007199254740993), (kind, label, direct)
                for (doc, path), wire in zip(inputs, expected, strict=True):
                    db.execute("DELETE FROM stored_integer")
                    db.execute("INSERT INTO stored_integer VALUES(?,?,31,-17)", (doc, path))
                    calls.clear()
                    args = (path,) if kind == "bound" else ()
                    number = Decimal(wire) if wire is not None else None
                    overflow = number is not None and (not number.is_finite() or number != number.to_integral_value()
                                                      or not bounds[0] <= number <= bounds[1])
                    try:
                        actual, = db.execute("SELECT n FROM (" + sql + ")", args).fetchone()
                    except sqlite3.OperationalError as exc:
                        assert overflow and str(exc) == "integer overflow" and not calls, (label, kind, doc, path, exc, calls)
                    else:
                        assert not overflow, (label, kind, doc, path, wire, actual)
                        if number is None:
                            assert actual is None, (wire, actual)
                        else:
                            assert type(actual) is int and actual == number, (wire, actual)
                        assert calls == (["empty"] if wire == "31" else ["error"] if wire == "-17" else []), (label, doc, path, wire, calls)

                if kind == "row":
                    for malformed, path, message in [
                        (None, "$.n[**]", "KORDA-SQLITE-JSON-COLUMN-PATH"),
                        ('{"n":[3]}', "$.n[*]bad", "KORDA-SQLITE-JSON-COLUMN-PATH"),
                        ('{"n":[3,4],"unused":1e131072}', "$.n[*]", "integer overflow"),
                        (r'{"n":[3,4],"unused":"\u0000"}', "$.n[*]", "malformed JSON"),
                    ]:
                        db.execute("DELETE FROM stored_integer")
                        db.execute("INSERT INTO stored_integer VALUES(?,?,31,-17)", (malformed, path))
                        calls.clear()
                        assert db.execute("SELECT n FROM stored_result WHERE 0").fetchall() == []
                        try:
                            db.execute("SELECT n FROM stored_result").fetchall()
                        except sqlite3.OperationalError as exc:
                            assert message in str(exc) and not calls, (label, malformed, path, exc, calls)
                        else:
                            raise AssertionError((label, malformed, path, "invalid input reached an outcome"))


def verify_document_conversion(directory, run):
    # Cast the complete JSON input through the real SQL/JSON operator, preserving
    # SQLSTATE even when the selected item alone would be a valid numeric value.
    inputs = [
        ('{"n":7,"hidden":1e131072}', "22003"), ('{"n":7,"hidden":1e-16384}', "22003"),
        ('{"n":7,"hidden":0e-16384}', "22003"), ('{"n":7,"hidden":0e1073741824}', "22003"),
        ('{"n":7,"hidden":[{"v":1e131072}]}', "22003"), ('{"n":1e131072,"n":7}', "22003"),
        (r'{"n":7,"hidden":"before\u0000after"}', "22P05"), (r'{"n":7,"k\u0000tail":1}', "22P05"),
        (r'{"n":7,"hidden":"\\u0000"}', "7"), ('{"n":3,"n":7}', "7"),
        ('{"n":7,"hidden":"1e131072"}', "7"), ('{"n":7,"hidden":1e131071}', "7"),
        ('{"n":7,"hidden":1e-16383}', "7"), ('{"n":7,"hidden":0e1073741823}', "7"),
    ]
    # A stored JSON column can contain input which the public JsonText carrier rejects.
    # PostgreSQL reports the first input-conversion error in document order.
    inputs.extend([
        (r'{"n":7,"x":"\ud800"}', "22P02"), (r'{"n":7,"x":"\udc00"}', "22P02"),
        (r'{"n":7,"\ud800":1}', "22P02"), (r'{"n":7,"x":"\ud800\u000a"}', "22P02"),
        (r'{"n":7,"x":"\uDFFF"}', "22P02"), (r'{"n":7,"x":"\ud800\udfff"}', "7"),
        (r'{"n":7,"x":"\\ud800"}', "7"), (r'{"n":7,"x":"\uD800\uDC00"}', "7"),
        (r'{"n":7,"h":1e131072,"x":"\u0000"}', "22003"), (r'{"n":7,"x":"\u0000","h":1e131072}', "22P05"),
        (r'{"n":7,"h":1e131072,"x":"\ud800"}', "22003"), (r'{"n":7,"x":"\ud800","h":1e131072}', "22P02"),
    ])
    for padding in (125, 126, 127, 128, 129):
        # Put an escape, a quoted numeric-looking token and real input on both
        # sides of the scanner's block boundary, including UTF-16 databases.
        prefix = "ab\u2603" * padding + '\\"123e131072'
        inputs.append((json.dumps({"n": 7, "x": prefix, "tail": "0e-16384"}, ensure_ascii=False), "7"))
        inputs.append(('{"text":' + json.dumps(prefix, ensure_ascii=False) + ',"tail":1e131072,"n":7}', "22003"))
    sql_inputs = ",".join(f"({i},'{doc}')" for i, (doc, _) in enumerate(inputs))
    for receiver in ("value", "query"):
        oracle = f"""
        CREATE FUNCTION pg_temp.checked_input(d text) RETURNS text LANGUAGE plpgsql AS $$
        BEGIN RETURN JSON_{receiver}(d::json,'$.n' RETURNING numeric DEFAULT 31 ON EMPTY DEFAULT -17 ON ERROR)::text;
        EXCEPTION WHEN OTHERS THEN RETURN SQLSTATE; END $$;
        SELECT pg_temp.checked_input(d) FROM (VALUES {sql_inputs}) input(i,d) ORDER BY i;
        """
        expected = run(oracle).splitlines()
        assert expected == [value for _, value in inputs], (receiver, expected)
        for encoding in ("UTF-8", "UTF-16le", "UTF-16be"):
            with sqlite3.connect(":memory:") as db:
                db.execute(f"PRAGMA encoding='{encoding}'")
                db.execute("CREATE TABLE stored_integer(d TEXT,p TEXT,e INTEGER,r INTEGER)")
                calls = []
                for role in ("empty", "error"):
                    db.create_function("integer_" + role, 1, lambda v, role=role: calls.append(role) or v)
                for kind in ("fixed", "bound", "row"):
                    sql = (directory / f"sqlite-stored-integer-{kind}-{receiver}.sql").read_text()
                    for (doc, _), outcome in zip(inputs, expected, strict=True):
                        db.execute("DELETE FROM stored_integer")
                        db.execute("INSERT INTO stored_integer VALUES(?,'$.n',31,-17)", (doc,))
                        args = ("$.n",) if kind == "bound" else ()
                        assert db.execute("SELECT n FROM (" + sql + ") WHERE 0", args).fetchall() == []
                        assert db.execute("SELECT CASE WHEN 0 THEN n ELSE 19 END FROM (" + sql + ")", args).fetchone() == (19,)
                        try:
                            row = db.execute("SELECT n FROM (" + sql + ") WHERE n IS NOT NULL", args).fetchone()
                        except sqlite3.OperationalError as error:
                            assert str(error) == {"22003": "integer overflow", "22P05": "malformed JSON", "22P02": "malformed JSON"}.get(outcome), (doc, error, outcome)
                        else:
                            assert outcome == "7" and row == (7,), (receiver, kind, doc, outcome, row)
                        assert not calls, (receiver, kind, calls)
        with sqlite3.connect(":memory:") as db:
            db.execute("CREATE TABLE stored_float(d TEXT,p TEXT,e REAL,r REAL)")
            db.execute("CREATE TABLE decimal_inputs(d TEXT,e TEXT,r TEXT)")
            defaults = []
            for role in ("empty", "error"):
                db.create_function("decimal_" + role, 1, lambda v, role=role: defaults.append(role) or v)
            scalar = "fixed" if receiver == "value" else "query"
            queries = [(f"sqlite-stored-float-{scalar}-{size}.sql", "stored_float") for size in ("single", "double")]
            queries.append((f"sqlite-json-decimal-default-{receiver}.sql", "decimal_inputs"))
            for name, table in queries:
                sql = (directory / name).read_text()
                db.execute("DROP VIEW IF EXISTS result")
                db.execute("CREATE TEMP VIEW result(v) AS " + sql)
                for (doc, _), outcome in zip(inputs, expected, strict=True):
                    db.execute("DELETE FROM " + table)
                    db.execute("INSERT INTO " + table + "(d,e,r) VALUES(?,31,-17)", (doc,))
                    try:
                        value, = db.execute("SELECT v FROM result WHERE v IS NOT NULL").fetchone()
                    except sqlite3.OperationalError as error:
                        assert str(error) == {"22003": "integer overflow", "22P05": "malformed JSON", "22P02": "malformed JSON"}.get(outcome), (name, doc, outcome, error)
                    else:
                        assert outcome == "7" and Decimal(str(value)) == 7, (name, doc, outcome, value)
                    assert not defaults

    # Long significands trigger the same rules without an exponent marker.
    wide = run("""
        CREATE FUNCTION pg_temp.input_code(d json) RETURNS text LANGUAGE plpgsql AS $$
        BEGIN RETURN JSON_VALUE(d,'$.n' RETURNING numeric NULL ON ERROR)::text;
        EXCEPTION WHEN OTHERS THEN RETURN SQLSTATE; END $$;
        SELECT pg_temp.input_code(('{"n":7,"x":'||token||'}')::json) FROM (VALUES
            (1,repeat('1',131072)),(2,repeat('1',131073)),(3,'0.'||repeat('0',16383)),(4,'0.'||repeat('0',16384))
        ) numbers(i,token) ORDER BY i;
        """).splitlines()
    assert wide == ["7", "22003", "7", "22003"]
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE stored_integer(d TEXT,p TEXT,e INTEGER,r INTEGER)")
        for role in ("empty", "error"):
            db.create_function("integer_" + role, 1, lambda value: 99)
        sql = (directory / "sqlite-stored-integer-fixed-value.sql").read_text()
        for token, outcome in zip(("1" * 131072, "1" * 131073, "0." + "0" * 16383, "0." + "0" * 16384), wide, strict=True):
            db.execute("DELETE FROM stored_integer")
            db.execute("INSERT INTO stored_integer VALUES(?,'$.n',31,-17)", ('{"n":7,"x":' + token + '}',))
            try:
                row = db.execute(sql).fetchone()
            except sqlite3.OperationalError as error:
                assert outcome == "22003" and str(error) == "integer overflow", (len(token), outcome, error)
            else:
                assert outcome == "7" and row == (7,), (len(token), outcome, row)
