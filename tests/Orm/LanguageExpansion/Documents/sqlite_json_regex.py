"""Run SQLite SQL/JSON regex filters against native PostgreSQL path selection."""
import json
import sqlite3


def verify_local(directory):
    with sqlite3.connect(":memory:") as db:
        # The target JSON1 profile has no extension-provided REGEXP function.
        try:
            db.execute("SELECT 'ab' REGEXP 'a.*b'").fetchone()
        except sqlite3.OperationalError as error:
            assert "no such function" in str(error).lower(), error
        else:
            raise AssertionError("Expected the plain SQLite profile without a regex extension")
        expression = (directory / "sqlite-regex-0.sql").read_text()
        for doc, expected in ((["abc", "ba", "a\n", 7, None], ["abc", "a\n"]), ([], [])):
            actual, = db.execute("WITH input_docs(d) AS (VALUES (?)) SELECT " + expression + " FROM input_docs",
                                 (json.dumps(doc),)).fetchone()
            assert json.loads(actual) == expected, (doc, actual, expected)


def verify_oracle(directory, run):
    documents = [
        None, "null", '"abc"', '[]', '{}', '["a","ba","a\\n","\\na",""]', '[1,null,false,{"n":"a"}]',
        '[["abc",1],["b",false],["a","a"],[]]', '{"items":["abc","ba","","a\\n","\\na",null,7]}',
        '{"items":["ø😀","xø😀!","a%_*","^.$","x^.$y","😀ø","a%a"]}',
        '{"items":[{"n":"a","n":"b"},{"n":"b","n":"a"},{"x":"a"},{"n":["a","b"]}]}',
        '{"items":[[["a","b"]],[1,"abc"],[],[{"n":[null,"ba"]}],false]}',
    ]
    inputs = [(i, d) for i,d in enumerate(documents)]
    def quote(value):
        return "NULL" if value is None else "'" + value.replace("'", "''") + "'"
    pg_rows = ",".join(f"({i},{quote(d)}::json)" for i,d in inputs)
    cases = sorted(directory.glob("sqlite-regex-*.path"))
    assert len(cases) == 256
    pg = []
    for path in cases:
        query = "JSON_QUERY(d," + quote(path.read_text()) + " RETURNING jsonb WITH UNCONDITIONAL WRAPPER EMPTY ARRAY ON EMPTY EMPTY OBJECT ON ERROR)"
        pg.append(f"SELECT json_agg({query} ORDER BY i) FROM (VALUES {pg_rows}) input_docs(i,d)")
    reference = [json.loads(line) for line in run(";".join(pg)).splitlines()]
    assert len(reference) == len(cases)
    for encoding in ("UTF-8", "UTF-16le", "UTF-16be"):
        with sqlite3.connect(":memory:") as db:
            db.execute(f"PRAGMA encoding='{encoding}'")
            db.execute("CREATE TABLE input_docs(i INTEGER PRIMARY KEY,d TEXT)")
            db.executemany("INSERT INTO input_docs VALUES(?,?)", inputs)
            for path, expected in zip(cases, reference, strict=True):
                expression = path.with_suffix(".sql").read_text()
                actual = [None if value is None else json.loads(value) for value, in
                          db.execute("SELECT " + expression + " FROM input_docs ORDER BY i")]
                assert actual == expected, (encoding, path.read_text(), actual, expected)
