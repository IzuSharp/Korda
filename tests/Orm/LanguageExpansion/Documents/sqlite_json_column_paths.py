"""Check a single prepared template as the SQL/JSON path changes across physical rows."""

from contextlib import closing
import json
import sqlite3


def connection():
    db = sqlite3.connect(":memory:")
    db.execute("CREATE TABLE path_rows(id INTEGER PRIMARY KEY, doc TEXT, p TEXT, empty_value TEXT, error_value TEXT)")
    return db


def verify(directory):
    with closing(connection()) as db:
        doc = '{"items":[1,2]}'
        db.executemany("INSERT INTO path_rows VALUES(?,?,?,?,?)", [(1,doc,"$.items[0]","17","19"),(2,doc,"$.items[1]","17","19")])
        for case in sorted(directory.glob("sqlite-column-*.sql")):
            expression = case.read_text()
            sql = "SELECT " + expression + " FROM path_rows ORDER BY id"
            want = ["[1]","[2]"] if case.name.endswith("-wrapper.sql") else ["1","2"]
            assert [value for value, in db.execute(sql)] == want, case.name
            for path in ("$[","$[]","$[00]","$.0","$[2147483648]","$.a!","strictX $","$.*","$.items[*]","$[0] ? (@ > 0)"):
                for value in (doc,None):
                    db.execute("UPDATE path_rows SET p=?, doc=? WHERE id=1",(path,value))
                    try:
                        db.execute(sql).fetchall()
                    except sqlite3.OperationalError as e:
                        assert "KORDA-SQLITE-JSON-COLUMN-PATH" in str(e), (case, path, e)
                    else:
                        raise AssertionError((case, path, value))
            db.execute("UPDATE path_rows SET p=NULL, doc=? WHERE id=1",(doc,))
            assert db.execute(sql).fetchone() == (None,), case
            db.execute("UPDATE path_rows SET p='$.items[0]', doc=? WHERE id=1",(doc,))

        calls = []
        def observed(path):
            calls.append(path)
            return path

        db.create_function("tick_path", 1, observed)
        for case in sorted(directory.glob("sqlite-computed-*.sql")):
            sql = "SELECT " + case.read_text() + " FROM path_rows ORDER BY id"
            for path, expected in [("$.items[0]", "1"), ("$.missing", "17"), ("strict $.missing", "19")]:
                db.execute("UPDATE path_rows SET p=? WHERE id=1", (path,))
                calls.clear()
                assert [v for v, in db.execute(sql)] == [expected, "2"], (case, path)
                assert calls == ([path, "$.items[1]"] if case.stem.endswith("-tick") else []), (case, calls)
            calls.clear()
            assert not db.execute(sql.removesuffix(" ORDER BY id") + " WHERE id<0 ORDER BY id").fetchall()
            assert not calls, (case, calls)
            db.execute("UPDATE path_rows SET p='$.items[0]' WHERE id=1")

        # Both rows use the same template and document. The result descriptor is fixed
        # while the SQL path, result storage class and selected fallback change by row.
        for id, path in [(1, "$.short"), (2, "$.long")]:
            db.execute("UPDATE path_rows SET doc=?, p=? WHERE id=?",
                       (json.dumps({"short": "🚀", "long": r"\x0041"}), path, id))
        for suffix, expected in [("width", ["🚀", "no"]), ("binary", ["🚀".encode(), bytes.fromhex("0041")])]:
            expression = (directory / f"sqlite-path-column-{suffix}.sql").read_text()
            assert [v for v, in db.execute("SELECT " + expression + " FROM path_rows ORDER BY id")] == expected


def verify_oracle(directory, run):
    docs = [None, 'null', '42', '[]', '{}', '"hello"', '{"items":[1,2,null]}',
            '[{"items":[1]},{"items":[2]}]', '{"items":{"v":7}}',
            '{"items":[{"v":[1,2]}]}', '{"items":[[{"v":"nested"}]]}', '{"items":0,"i\\u0074ems":[7]}']
    paths = [None, "$", "$.items", "$.items[0]", "$.items[1]", "$.items[0].v",
             "$.items[1].v", "$.items[0].v[1]", "$[0].items[0]", "$[2147483647]",
             "strict$.items[0]", "strict $.items[0].v", "lax$.items[0].v", "strict $.missing", " $.items[0] "]
    rows = [(i,doc,path,"17","19") for i,(doc,path) in enumerate((d,p) for d in docs for p in paths)]
    def parsed(value):
        return None if value is None else ("json", json.loads(value))

    def quoted(value):
        return "NULL" if value is None else "'" + value.replace("'","''") + "'"
    inputs = ",".join(f"({i},{quoted(d)}::json,{quoted(p)}::jsonpath)" for i,d,p,_,_ in rows)
    with closing(connection()) as db:
        db.executemany("INSERT INTO path_rows VALUES(?,?,?,?,?)",rows)
        for receiver,clause,suffix in [("value","","paired"),("query","","paired"),("query"," WITH UNCONDITIONAL WRAPPER","wrapper")]:
            case = directory / f"sqlite-column-{receiver}-{suffix}.sql"
            native = f"JSON_{receiver.upper()}(d,p RETURNING json{clause} DEFAULT '17'::json ON EMPTY DEFAULT '19'::json ON ERROR)"
            expected = json.loads(run(f"SELECT json_agg(({native})::text ORDER BY i) FROM (VALUES {inputs}) src(i,d,p)"))
            values = [value for value, in db.execute("SELECT " + case.read_text() + " FROM path_rows ORDER BY id")]
            for (_,doc,path,*_), actual, want in zip(rows, values, expected, strict=True):
                assert parsed(actual) == parsed(want), (case.name,doc,path,actual,want)
