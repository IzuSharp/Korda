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
            selected = "[9]" if case.name.endswith("-wrapper.sql") else "9"
            for name in ('', 'a.b', 'a[0]', 'a"b', 'a\\b', '\U0001f43e', 'a\0b'):
                # A single quoted path step can contain path separators. The last
                # duplicate member wins for both escaped and literal spellings.
                spelled = json.dumps(name, ensure_ascii=False)
                escaped = json.dumps(name, ensure_ascii=True)
                document = '{"items":[{' + spelled + ':4,' + escaped + ':9}]}'
                for key in (spelled, escaped):
                    db.execute("UPDATE path_rows SET doc=?,p=? WHERE id=1", (document, '$.items[0].' + key))
                    assert [v for v, in db.execute(sql)] == [selected, want[1]], (case, name, key)
            name = "\u00e9\U0001f43e"
            db.execute("UPDATE path_rows SET doc=?,p=? WHERE id=1", (json.dumps({name: 9}), "$." + name))
            assert [v for v, in db.execute(sql)] == [selected, want[1]], (case, name)
            for path in ("$[","$[]","$[00]","$.0","$[2147483648]","$.a!","strictX $","$.*","$.items[*]","$[0] ? (@ > 0)",
                         '$."unterminated', r'$."\uD800"', r'$."\uDC00"', r'$."\uD800\uD801"', r'$."\q"', '$."a"stray'):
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
    verify_typed_inputs(directory, run)
    docs = [None, 'null', '42', '[]', '{}', '"hello"', '{"items":[1,2,null]}',
            '[{"items":[1]},{"items":[2]}]', '{"items":{"v":7}}',
            '{"items":[{"v":[1,2]}]}', '{"items":[[{"v":"nested"}]]}', '{"items":0,"i\\u0074ems":[7]}']
    paths = [None, "$", "$.items", "$.items[0]", "$.items[1]", "$.items[0].v",
             "$.items[1].v", "$.items[0].v[1]", "$[0].items[0]", "$[2147483647]",
             "strict$.items[0]", "strict $.items[0].v", "lax$.items[0].v", "strict $.missing", " $.items[0] "]
    docs += ['{"items":[{"display.name":1,"display.name":2}]}', json.dumps({"\u00e9\U0001f43e": 42})]
    paths += ['$.items[0]."display.name"', r'$.items[0]."display\u002ename"', '$.\u00e9\U0001f43e',
              r'$."\u00e9\ud83d\udc3e"']
    rows = [(i,doc,path,"17","19") for i,(doc,path) in enumerate((d,p) for d in docs for p in paths)]
    def parsed(value):
        return None if value is None else ("json", json.loads(value))

    def quoted(value):
        return "NULL" if value is None else "'" + value.replace("'","''") + "'"
    inputs = [f"(VALUES ({quoted(d)}::json,{quoted(path)}::jsonpath)) AS src(d,p)" for _,d,path,_,_ in rows]
    with closing(connection()) as db:
        db.executemany("INSERT INTO path_rows VALUES(?,?,?,?,?)",rows)
        for receiver,clause,suffix in [("value","","paired"),("query","","paired"),("query"," WITH UNCONDITIONAL WRAPPER","wrapper")]:
            case = directory / f"sqlite-column-{receiver}-{suffix}.sql"
            native = f"JSON_{receiver.upper()}(d,p RETURNING json{clause} DEFAULT '17'::json ON EMPTY DEFAULT '19'::json ON ERROR)"
            # Keep each PostgreSQL 18.0 oracle row independent of prior SQL NULLs and outcomes.
            statements = ";".join(f"SELECT json_build_array(({native})::text) FROM {source}" for source in inputs)
            expected = [json.loads(line)[0] for line in run(statements).splitlines()]
            values = [value for value, in db.execute("SELECT " + case.read_text() + " FROM path_rows ORDER BY id")]
            for (_,doc,path,*_), actual, want in zip(rows, values, expected, strict=True):
                assert parsed(actual) == parsed(want), (case.name,doc,path,actual,want)


def verify_typed_inputs(directory, run):
    # Compare the source error order with PostgreSQL and keep the SQLite
    # text, JSON and binary codecs' established embedded-NUL results.
    inputs = [
        ('{"n":"7","extra":1e131072}', "22003", "22003"),
        (r'{"n":"7","extra":"\u0000"}', "22P05", "ok"),
        (r'{"n":"7","extra":"\ud800"}', "22P02", "22P02"),
        (r'{"n":"7","extra":1e131072,"extra":"\u0000"}', "22003", "22003"),
        (r'{"n":"7","extra":"\u0000","extra":1e131072}', "22P05", "22003"),
        (r'{"n":"7","extra":"\ud800\udc00"}', "ok", "ok"),
        (r'{"n":"7","extra":"\\u0000"}', "ok", "ok"),
        ('{"n":"7","extra":1e309}', "ok", "ok"),
    ]
    domains = {"smallint": "smallint", "integer": "integer", "bigint": "bigint",
               "int8": "smallint", "uint8": "smallint", "uint16": "integer", "uint32": "bigint",
               "boolean": "boolean", "uuid": "uuid", "text": "text", "varchar": "varchar(2)",
               "binary": "bytea", "json": "jsonb"}
    rows = ",".join(f"({i},'{doc}')" for i, (doc, _, _) in enumerate(inputs))
    with sqlite3.connect(":memory:") as db:
        db.execute("CREATE TABLE path_rows(doc TEXT,p TEXT)")
        for receiver in ("value", "query"):
            for kind, pgtype in domains.items():
                sql = f"""CREATE OR REPLACE FUNCTION pg_temp.check_input(d text) RETURNS text LANGUAGE plpgsql AS $$
                    BEGIN IF JSON_{receiver}(d::json,'$.missing' RETURNING {pgtype} NULL ON EMPTY NULL ON ERROR) IS NULL
                    THEN RETURN 'ok'; END IF; RETURN 'unexpected'; EXCEPTION WHEN OTHERS THEN RETURN SQLSTATE; END $$;
                    SELECT pg_temp.check_input(d) FROM (VALUES {rows}) rows(i,d) ORDER BY i;"""
                observed = run(sql).splitlines()
                assert observed == [code for _, code, _ in inputs], (receiver, kind, observed)
                rendered = (directory / f"sqlite-path-input-{receiver}-{kind}.sql").read_text()
                db.execute("CREATE TEMP VIEW selected AS " + rendered)
                for doc, source_code, text_code in inputs:
                    code = text_code if kind in ("text", "varchar", "binary", "json") else source_code
                    db.execute("DELETE FROM path_rows")
                    db.execute("INSERT INTO path_rows VALUES(?,'$.missing')", (doc,))
                    assert db.execute("SELECT v FROM selected WHERE 0").fetchall() == []
                    assert db.execute("SELECT CASE WHEN 0 THEN v ELSE 17 END FROM selected").fetchone() == (17,)
                    try:
                        result = db.execute("SELECT v FROM selected").fetchone()
                    except sqlite3.OperationalError as exc:
                        assert str(exc) == {"22003": "integer overflow", "22P05": "malformed JSON",
                                            "22P02": "malformed JSON"}.get(code), (receiver, kind, doc, code, exc)
                    else:
                        assert code == "ok" and result == (None,), (receiver, kind, doc, code, result)
                db.execute("DROP VIEW selected")
