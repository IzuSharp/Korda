"""Check SQLite signed INTEGER transport after PostgreSQL SQL/JSON NUMERIC coercion."""
from decimal import Decimal
import json
import sqlite3


def verify(directory, run):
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
                          else cases if kind == "fixed" else cases + dynamic)
                values = ",".join(f"({index}," + ("NULL" if doc is None else "'" + doc + "'") + ",'" + path + "')"
                                  for index, (doc, path) in enumerate(inputs))
                expression = f"JSON_{receiver}(d::json,p::jsonpath RETURNING numeric{wrapper} DEFAULT 31 ON EMPTY DEFAULT -17 ON ERROR)"
                expected = json.loads(run(f"SELECT json_agg(CASE WHEN d IS NULL THEN NULL ELSE ({expression})::text END ORDER BY i) "
                                          f"FROM (VALUES {values}) inputs(i,d,p)"))
                sql = (directory / f"sqlite-stored-integer-{kind}-{label}.sql").read_text()
                # Exercise SQLite's native parser when the compiled projection is
                # composed or stored as a view. Views cannot bind a parameter.
                definition = sql if kind != "bound" else sql.replace("?", "'$.n'")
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
