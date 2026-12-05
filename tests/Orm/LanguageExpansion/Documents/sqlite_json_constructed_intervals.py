"""Check catalogued elapsed results from typed JSON constructors against physical PostgreSQL intervals."""
import json
import sqlite3


SAMPLES = ((None, None, 1), (1, 2, 1), (-9, 7, 1), (None, 15, 1), (-3, None, 0),
           (-9_223_372_036_854_775_808, 7, 1), (5, 9_223_372_036_854, 0),
           (9_223_372_036_855, 2, 1), (-9_223_372_036_855, 2, 1))
ERROR, EMPTY = -11_321_000, 7_123_000


def inputs(kind):
    for a, b, pick in SAMPLES:
        chosen = a if pick == 1 and a is not None else b
        if kind == "object":
            yield {"v": chosen, "other": "12 days"}, "$.v", a, b, pick, chosen
        elif kind == "array":
            yield [chosen, "2 days"], "$[0]", a, b, pick, chosen
        else:
            document = {"v": chosen, "array": [a, b]}
            for path, value in (("$", document), ("$.v", chosen), ("$.array", [a, b]), ("$.array[0]", a),
                                ("$.array[1]", b), ("$.absent", "missing")):
                yield document, path, a, b, pick, value


def reference(run, rows, mode):
    receiver = "VALUE" if mode == "value" else "QUERY"
    wrapper = {"wrapped": "WITH UNCONDITIONAL ARRAY WRAPPER", "conditional": "WITH CONDITIONAL ARRAY WRAPPER"}.get(mode, "")
    values = ",".join(f"({index},'{json.dumps(document)}'::jsonb,'{path}'::jsonpath)"
                      for index, (document, path, *_) in enumerate(rows))
    expr = (f"JSON_{receiver}(d,p RETURNING interval day to second {wrapper} "
            "DEFAULT interval '7.123 seconds' ON EMPTY DEFAULT interval '-11.321 seconds' ON ERROR)")
    result = run(f"SELECT coalesce((extract(epoch FROM {expr})*1000000)::bigint::text,'null') "
                 f"FROM (VALUES {values}) rows(i,d,p) ORDER BY i").splitlines()
    return [None if value == "null" else int(value) for value in result]


def expected(value, mode):
    if value == "missing":
        return EMPTY
    if value is None and mode == "value":
        return None
    if type(value) is not int or not -9_223_372_036_854 <= value <= 9_223_372_036_854:
        return ERROR
    return value * 1_000_000


def array_inputs(kind, mode):
    for a, b, pick in SAMPLES:
        document = [[a] if a is not None and pick == 1 else [], [], [b]]
        selectors = {"root": ("$",), "all": ("$[*]",), "range": ("$[0 to 2]",), "strict": ("strict $[3]",)}
        for path in selectors.get(kind, ("$", "$[0]", "$[1]", "$[2][0]", "$[3]")):
            if path == "strict $[3]":
                want = ERROR
            elif path == "$[3]":
                want = EMPTY
            else:
                items = {"$": [document], "$[*]": document, "$[0 to 2]": document, "$[0]": [document[0]],
                         "$[1]": [[]], "$[2][0]": [b]}[path]
                leaves = list(flatten(items))
                want = (expected(leaves[0], mode) if len(leaves) == 1 and (len(items) == 1 or mode != "query")
                        else ERROR)
            yield document, path, a, b, pick, want


def flatten(items):
    for item in items:
        if isinstance(item, list):
            yield from flatten(item)
        else:
            yield item


def verify(directory, run=None):
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE interval_source(pick INTEGER,path TEXT,e INTEGER,r INTEGER)")
        calls = []
        for role in ("pick", "empty", "error"):
            db.create_function("interval_" + role, 1, lambda value, role=role: calls.append(role) or value)

        def check(prefix, mode, rows, results):
            sql = (directory / (prefix + ".sql")).read_text()
            slots = (directory / (prefix + ".slots")).read_text().split(",")
            if run:
                assert reference(run, rows, mode) == results, prefix
            for (_, path, a, b, pick, _), want in zip(rows, results, strict=True):
                db.execute("DELETE FROM interval_source")
                db.execute("INSERT INTO interval_source VALUES (?,?,?,?)", (pick, path, EMPTY, ERROR))
                args = tuple({"a": a, "b": b, "path": path}[name] for name in slots)
                calls.clear()
                statements = []
                db.set_trace_callback(statements.append)
                value, = db.execute(sql, args).fetchone()
                db.set_trace_callback(None)
                expected_calls = ["pick"] + (["empty"] if want == EMPTY else ["error"] if want == ERROR else [])
                assert value == want and type(value) is type(want), (prefix, path, value, want)
                assert calls == expected_calls, (prefix, path, calls, expected_calls)
                # Trace expansion uses SQLite's exact bindings and excludes placeholders in quoted SQL text.
                db.execute("CREATE TEMP VIEW selected_interval AS " + statements[0])
                calls.clear()
                assert db.execute("SELECT n FROM selected_interval WHERE 0").fetchall() == [] and not calls
                assert db.execute("SELECT n FROM selected_interval").fetchone() == (want,) and calls == expected_calls
                db.execute("DROP VIEW selected_interval")

        for kind in ("object", "array", "bound", "column"):
            rows = list(inputs(kind))
            modes = ("value",) if kind in ("bound", "column") else ("value", "query", "wrapped", "conditional")
            for mode in modes:
                results = [expected(row[-1], mode) for row in rows]
                check(f"sqlite-constructed-interval-{kind}-{mode}", mode, rows, results)
        for kind in ("root", "all", "range", "strict", "bound", "column"):
            for mode in ("query", "wrapped", "conditional"):
                rows = list(array_inputs(kind, mode))
                check(f"sqlite-interval-array-{kind}-{mode}", mode, rows, [row[-1] for row in rows])
