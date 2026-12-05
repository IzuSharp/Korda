"""Check SQL/JSON sequences whose reachable items cannot be converted to a temporal type."""
import json
import sqlite3


PATHS = {
    "type": "$.v[*].type()", "boolean": "$.v[*].boolean()",
    "text-filter": '$.v[*].type()?(@ == "number")',
    "bool-filter": '$.v[*]?(@.type() == "boolean")', "null-filter": '$.v[*]?(@.type() == "null")',
    "strict": "strict $.v[*].boolean()",
}
WRAPPERS = {"value": None, "plain": "WITHOUT ARRAY WRAPPER", "conditional": "WITH CONDITIONAL ARRAY WRAPPER",
            "array": "WITH UNCONDITIONAL ARRAY WRAPPER"}
TYPES = {
    "date": ("date", "1900-01-01", "1901-01-01"),
    "time": ("time(3)", "01:02:03.100000", "04:05:06.200000"),
    "stamp": ("timestamp(3)", "1900-01-01T01:02:03.100000", "1901-01-01T04:05:06.200000"),
    "utc": ("timestamptz(3)", "1900-01-01T01:02:03.100000Z", "1901-01-01T04:05:06.200000Z"),
}
DOCUMENTS = [None, {}, {"v": []}, {"v": [True, False]}, {"v": [None]}, {"v": [20241204]},
             {"v": ["now", "tomorrow", "2024-12-04"]}, {"v": [True, "bad"]},
             {"v": [[], {}, False, 4, "yes", None]}, {"v": False}]


def oracle(run, documents):
    expressions = []
    for target, empty, error in TYPES.values():
        for path in PATHS.values():
            for wrapper in WRAPPERS.values():
                for document in documents:
                    source = "NULL::jsonb" if document is None else f"'{json.dumps(document)}'::jsonb"
                    receiver = "JSON_VALUE" if wrapper is None else "JSON_QUERY"
                    result = (f"{receiver}({source},'{path}' RETURNING {target} {wrapper or ''} "
                              f"DEFAULT '{empty}'::{target} ON EMPTY DEFAULT '{error}'::{target} ON ERROR)")
                    expressions.append(f"SELECT CASE v WHEN '{empty}'::{target} THEN 'empty' WHEN '{error}'::{target} "
                                       f"THEN 'error' ELSE CASE WHEN v IS NULL THEN 'null' ELSE 'value' END END "
                                       f"FROM (SELECT {result} AS v) t")
    return iter(run(";\n".join(expressions)).splitlines())


def verify(directory, run=None):
    if run:
        assert run("""SELECT JSON_QUERY('{"v":[20241204]}'::jsonb,'$.v[*]?(@.type() == "number")'
                      RETURNING date WITH UNCONDITIONAL ARRAY WRAPPER ERROR ON ERROR),
                      JSON_QUERY('{"v":[{"d":"2024-12-04"}]}'::jsonb,'$.v[*]?(@.type() == "object").d'
                      RETURNING date WITH UNCONDITIONAL ARRAY WRAPPER ERROR ON ERROR)""") == "2024-12-04|2024-12-04"
        expected = oracle(run, DOCUMENTS)
        documents = DOCUMENTS
    else:
        # SQL NULL, missing member, empty sequence and two boolean items.
        documents = DOCUMENTS[:4]
        expected = (state for _ in TYPES for name in PATHS for _ in WRAPPERS
                    for state in ("null", "error" if name == "strict" else "empty", "empty",
                                  "empty" if name in ("text-filter", "null-filter") else "error"))
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE temporal_items(d TEXT,e TEXT,r TEXT)")
        calls = []
        for name in ("doc", "empty", "error"):
            def capture(value, name=name):
                calls.append(name)
                return value
            db.create_function("temporal_" + name, 1, capture)
        for label, (_, empty, error) in TYPES.items():
            for name in PATHS:
                for wrapper in WRAPPERS:
                    sql = (directory / f"sqlite-temporal-item-{label}-{name}-{wrapper}.sql").read_text()
                    db.execute("CREATE VIEW selected AS " + sql)
                    for document in documents:
                        state = next(expected)
                        db.execute("DELETE FROM temporal_items")
                        source = None if document is None else json.dumps(document)
                        db.execute("INSERT INTO temporal_items VALUES (?,?,?)", (source, empty, error))
                        calls.clear()
                        value, = db.execute("SELECT v FROM selected").fetchone()
                        assert state in ("null", "empty", "error"), (label, name, wrapper, document, state)
                        wanted = {"null": None, "empty": empty, "error": error}[state]
                        assert value == wanted, (label, name, wrapper, document, value, wanted)
                        assert calls == (["doc"] if state == "null" else ["doc", state]), (name, wrapper, document, calls)
                    db.execute("DROP VIEW selected")
    assert next(expected, None) is None
    verify_input_errors(directory, run)


def verify_input_errors(directory, run):
    # Whole-document conversion precedes both sequence filtering and result defaults.
    cases = [
        ('{"v":[],"other":1e131072}', "22003"),
        (r'{"v":[true],"other":"\u0000"}', "22P05"),
        (r'{"v":[true],"other":"\ud800"}', "22P02"),
        (r'{"other":1e131072,"other":"\u0000","v":[]}', "22003"),
        (r'{"other":"\u0000","other":1e131072,"v":[]}', "22P05"),
    ]
    if run:
        rows = ",".join(f"({index},'{doc}')" for index, (doc, _) in enumerate(cases))
        observed = run(f"""
            CREATE FUNCTION pg_temp.temporal_input(d text) RETURNS text LANGUAGE plpgsql AS $$
            BEGIN RETURN JSON_QUERY(d::json,'$.v[*].type()' RETURNING date
                DEFAULT DATE '1900-01-01' ON EMPTY DEFAULT DATE '1901-01-01' ON ERROR)::text;
            EXCEPTION WHEN OTHERS THEN RETURN SQLSTATE; END $$;
            SELECT pg_temp.temporal_input(d) FROM (VALUES {rows}) inputs(i,d) ORDER BY i;
            """).splitlines()
        assert observed == [code for _, code in cases], observed
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE temporal_items(d TEXT,e TEXT,r TEXT)")
        calls = []
        for name in ("doc", "empty", "error"):
            db.create_function("temporal_" + name, 1, lambda value, name=name: calls.append(name) or value)
        for label, (_, empty, error) in TYPES.items():
            for name, wrapper in (("type", "plain"), ("boolean", "array"), ("null-filter", "conditional"), ("type", "value"), ("null-filter", "value")):
                sql = (directory / f"sqlite-temporal-item-{label}-{name}-{wrapper}.sql").read_text()
                db.execute("CREATE TEMP VIEW selected AS " + sql)
                for doc, code in cases:
                    db.execute("DELETE FROM temporal_items")
                    db.execute("INSERT INTO temporal_items VALUES (?,?,?)", (doc, empty, error))
                    calls.clear()
                    assert db.execute("SELECT v FROM selected WHERE 0").fetchall() == []
                    assert db.execute("SELECT CASE WHEN 0 THEN v END FROM selected").fetchone() == (None,)
                    assert not calls, (doc, calls)
                    try:
                        value = db.execute("SELECT v FROM selected WHERE v IS NOT NULL").fetchone()
                    except sqlite3.OperationalError as exc:
                        expected = "integer overflow" if code == "22003" else "malformed JSON"
                        assert str(exc) == expected, (label, name, doc, code, exc)
                    else:
                        raise AssertionError((label, name, doc, code, value))
                    assert calls == ["doc"], (label, name, doc, calls)
                db.execute("DROP VIEW selected")
