"""Check selected JSON documents and evaluation order against PostgreSQL SQL/JSON."""

import sqlite3
import struct


def verify(directory, run):
    cases = [
        (1, '{"n":9.75527957177886534878744040434e23}', '{"n":"NaN"}'),
        (0, '{"n":"NaN"}', '{"n":1.0000000596046447753906250000000000001}'),
        (1, None, '{"n":3.5}'), (0, '{"n":-2.25}', None), (0, None, None),
        (1, 'null', '{"n":7}'), (0, '{"n":1}', '{}'), (1, '{"n":[2,3]}', '{"n":4}'),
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
            for width, target, sender, fmt in [("single", "real", "float4send", ">f"),
                                               ("double", "double precision", "float8send", ">d")]:
                for suffix, receiver, path, policies in [
                    ("", "JSON_QUERY", "$.n", "NULL ON ERROR"),
                    ("-filter", "JSON_VALUE", '$.n ? (@.type() == "number")', "DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR"),
                    ("-absolute", "JSON_VALUE", "$.n.abs()", "DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR"),
                ]:
                    sql = (directory / f"sqlite-choice-{label}{suffix}-{width}.sql").read_text()
                    commands = list(setup)
                    expression = form.replace("choice_", "pg_temp.choice_")
                    for pick, left, right in cases:
                        commands.extend(["DELETE FROM choice_docs", "DELETE FROM calls",
                            f"INSERT INTO choice_docs VALUES (1,{pick},{word(left)},{word(right)})",
                            f"""SELECT coalesce(encode({sender}({receiver}({expression},'{path}' RETURNING {target} {policies})),'hex'),'null')
                                FROM choice_docs""",
                            "SELECT 'calls=' || coalesce(string_agg(role,'' ORDER BY i),'') FROM calls"])
                    observed = run(";\n".join(commands)).splitlines()
                    assert len(observed) == 2 * len(cases), observed
                    for i, (pick, left, right) in enumerate(cases):
                        db.execute("DELETE FROM choice_docs")
                        db.execute("INSERT INTO choice_docs VALUES (1,?,?,?)", (pick, left, right))
                        calls.clear()
                        value = db.execute(sql).fetchone()[0]
                        bits = "null" if value is None else struct.pack(fmt, value).hex()
                        assert [bits, "calls=" + "".join(calls)] == observed[2*i:2*i+2], (label, width, i, value, calls, observed)
                    db.execute("DELETE FROM choice_docs")
                    calls.clear()
                    assert db.execute(sql).fetchall() == [] and not calls
