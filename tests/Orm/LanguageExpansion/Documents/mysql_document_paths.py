"""Replay SQL from the native emitter using the real MySQL/MariaDB text prepare protocol."""

import json
from decimal import Decimal
import subprocess
import tempfile
from pathlib import Path


def verify(client, family, directory, env=None):
    mysql = family == "mysql"
    prefix = "MySql" if mysql else "MariaDb"
    limit = subprocess.run([*client, "--batch", "--skip-column-names"], input="SELECT @@max_allowed_packet",
                           text=True, capture_output=True, env=env, check=True)
    if int(limit.stdout.strip()) == 4096:
        return verify_packet(client, family, directory, env)
    executed = verify_column_filters(client, directory, prefix, env)
    executed += verify_constructed_wire(client, directory, prefix, env)
    executed += verify_boolean_paths(client, directory, prefix, env)
    from mysql_json_character import verify as verify_character
    executed += verify_character(client, directory, prefix, env)
    from mysql_json_query_character import verify as verify_query_character
    executed += verify_query_character(client, directory, prefix, env)
    import mysql_json_binary
    executed += mysql_json_binary.verify(client, directory, prefix, env)
    executed += mysql_json_binary.verify_query(client, directory, prefix, env)
    if int(limit.stdout.strip()) == 65536:
        executed += mysql_json_binary.verify_packet(client, directory, prefix, env)
    from mysql_json_uuid import verify as verify_uuid
    executed += verify_uuid(client, directory, prefix, env)
    from mysql_stored_paths import verify as verify_stored, wildcard_cases, item_method_cases, relative_index_cases, changing_range_cases, changing_list_cases
    executed += verify_stored(client, family, directory, env)

    # Rebind a single prepared statement to different paths. Its JSON_TABLE
    # declarations remain constant even as member names, indices and mode change.
    for shape in ("value", "wrapped"):
        selection = (directory / f"{prefix}-path-bound-{shape}.sql").read_text()
        doc = '{"items":[[{"v":"first"},{"v":"second"}],{"v":4}],"name":"old","name":"new","z":null}'
        cases = [
            (doc, "$.items[0].v", "invalid", ["first", "second"]),
            (doc, "strict $.items[0].v", "invalid", None),
            (doc, "lax $.items[1].v", "4", [4]),
            (doc, "$.items[1].v[0]", "4", [4]),
            (doc, "$.items[1].v[3]", "missing", None),
            (doc, "strict $.items[1].v[0]", "invalid", None),
            (doc, "$.name", "new", ["new"]),
            (doc, "$.z", None, [None]),
            (doc, "$.absent", "missing", None),
            ("{}", "$.items[0].v", "missing", None),
            ("{}", "strict $.items[0].v", "invalid", None),
            (doc, "strict $.absent", "invalid", None),
            ("null", "$", None, [None]),
            (None, "$.items[0].v", None, None),
            ('{"items":[[{"v":"changed"}]]}', "$.items[0].v", "changed", ["changed"]),
        ]
        labels = ["a.b[0]", 'q"r', "a\\b", "λ", "é", "é", "🚀", "", "with space"]
        labeled = json.dumps({k: i for i, k in enumerate(labels)}, ensure_ascii=False)
        for i, key in enumerate(labels):
            for spelling in sorted({json.dumps(key, ensure_ascii=False), json.dumps(key, ensure_ascii=True)}):
                cases.append((labeled, "$." + spelling, str(i), [i]))
        cases.extend([
            (labeled, "$.🚀", "6", [6]),
            (r'{"λ":4,"\u03bb":7}', r'$."\u03bb"', "7", [7]),
        ])
        cases.extend(wildcard_cases())
        cases.extend(item_method_cases())
        cases.extend(relative_index_cases())
        cases.extend(changing_range_cases())
        cases.extend(changing_list_cases())
        punctuated_case = next(i for i, row in enumerate(cases) if row[1] == '$."a.b[0]"')
        statement = ["SET NAMES utf8mb4; SET @code=CONVERT(0x" + selection.encode().hex() + " USING utf8mb4); PREPARE q FROM @code;"]
        for document, path, _, _ in cases:
            arg = "NULL" if document is None else "CONVERT(0x" + document.encode().hex() + " USING utf8mb4)"
            statement.append("SET @doc=" + arg + ", @path=CONVERT(0x" + path.encode().hex() +
                             " USING utf8mb4); EXECUTE q USING @doc,@path;")
        recursion_limit = "cte_max_recursion_depth" if mysql else "max_recursive_iterations"
        for mode in ("", "SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY';"):
            result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                    input=mode + "\n".join(statement), text=True, capture_output=True, env=env)
            assert result.returncode == 0, (prefix, shape, mode, result.stderr)
            actual = [None if v == "NULL" else json.loads(v) if shape == "wrapped" else v
                      for v in result.stdout.splitlines()]
            assert actual == [row[3 if shape == "wrapped" else 2] for row in cases], (prefix, shape, mode, actual)
            executed += len(cases)
        # Brackets and dots within the quoted key consume a single step.
        limited_key = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                     input="SET SESSION " + recursion_limit + "=2;" + statement[0] + statement[1 + punctuated_case],
                                     text=True, capture_output=True, env=env)
        assert limited_key.returncode == 0 and limited_key.stdout.strip() == ("[0]" if shape == "wrapped" else "0"), (prefix, shape, limited_key)
        executed += 1
        limited = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                 input="SET SESSION " + recursion_limit + "=1; " + statement[0] + statement[1],
                                 text=True, capture_output=True, env=env)
        assert limited.returncode and "1242" in limited.stderr, (prefix, shape, limited)
        executed += 1
        if not mysql and shape == "wrapped":
            large = """[{"n":1}""" + ',{"n":1}' * 2050 + "]"
            prepared = ("SET SESSION max_recursive_iterations=3; SET SESSION group_concat_max_len=4; " + statement[0] +
                        "SET @doc=CONVERT(0x" + large.encode().hex() + " USING utf8mb4),@path='$.n'; EXECUTE q USING @doc,@path;")
            result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                    input=prepared, text=True, capture_output=True, env=env)
            assert result.returncode == 0 and json.loads(result.stdout) == [1] * 2051, result
            wildcard = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                      input=prepared.replace("@path='$.n'", "@path='$[*].n'"),
                                      text=True, capture_output=True, env=env)
            assert wildcard.returncode == 0 and json.loads(wildcard.stdout) == [1] * 2051, wildcard
            executed += 2

    statements = {
        "text": ["invalid", "8", "missing", "NULL"],
        "query": ["NULL", "8", "NULL", "NULL"],
        "signed": ["-97", "8", "-91", "NULL"],
    }
    statements["wrapped"] = ["[1, 3]", "8", "NULL", "NULL"]
    for shape, expected in statements.items():
        selection = (directory / (prefix + "-column-chain-" + shape + ".sql")).read_text()
        fixture = ("CREATE TEMPORARY TABLE member_source(id INT PRIMARY KEY,payload JSON); "
                   """INSERT INTO member_source VALUES(1,'[{"n":{"k":1}},{"n":{"k":3}}]'),"""
                   """(2,'{"n":{"k":8}}'),(3,'{}'),(4,NULL); """)
        run = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                             input=fixture + selection, text=True, capture_output=True, env=env)
        assert run.returncode == 0 and run.stdout.splitlines() == expected, (shape, run)
        executed += 1
    physical_inputs = [(1, '{"items":[[{"v":"nested"}]]}'), (2, '{"items":[[{"v":"left"},{"v":"right"}]]}'),
                       (3, '{"items":[[{"v":"last","v":"final"}]]}'), (4, '{}'), (5, '{"items":[null]}')]
    nested = '{"items":[[{"v":[2,4]},{"v":[5]}],[{"v":[9,6]}]]}'
    for path, values in (("mixed-index", [[2, 4], [5]]), ("wildcard-member", [[2, 4], [5], [9, 6]]),
                         ("last-index", [2, 5, 9]), ("last-type", ["array", "array", "array"]),
                         ("last-size", [2, 1, 2]), ("two-wildcards", [[2, 4], [5], [9, 6]]),
                         ("strict-member", None)):
        selection = (directory / (prefix + "-column-chain-wrapped-" + path + ".sql")).read_text()
        query = ("CREATE TEMPORARY TABLE member_source(id INT,payload JSON); "
                 f"INSERT INTO member_source VALUES (1,'{nested}'); " + selection)
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                input=query, text=True, capture_output=True, env=env, check=True)
        actual = result.stdout.strip()
        assert (None if actual == "NULL" else json.loads(actual)) == values, (path, actual, values)
        executed += 1
    for shape, expected in (("indexed-text", ["nested", "invalid", "final", "missing", "missing"]),
                            ("indexed-query", ['"nested"', "NULL", '"final"', "NULL", "NULL"])):
        selection = (directory / (prefix + "-column-chain-" + shape + ".sql")).read_text()
        values = ",".join(f"({row},CONVERT(0x{doc.encode().hex()} USING utf8mb4))" for row, doc in physical_inputs)
        fixture = "CREATE TEMPORARY TABLE member_source(id INT PRIMARY KEY,payload JSON); INSERT INTO member_source VALUES " + values + "; "
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                input=fixture + selection, text=True, capture_output=True, env=env)
        assert result.returncode == 0 and result.stdout.splitlines() == expected, (shape, result)
        executed += 1
    strict_inputs = ['{"items":[]}', '{"items":[{"v":4}]}', '{"items":[null]}', '{}', '{"items":[{"v":3},{"x":1}]}']
    selection = (directory / (prefix + "-column-chain-strict-wildcard.sql")).read_text()
    values = ",".join(f"({idx},CONVERT(0x{doc.encode().hex()} USING utf8mb4))" for idx, doc in enumerate(strict_inputs))
    sql = "CREATE TEMPORARY TABLE member_source(id INT PRIMARY KEY,payload JSON); INSERT INTO member_source VALUES " + values + "; " + selection
    real = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                          input=sql, text=True, capture_output=True, env=env)
    assert real.returncode == 0 and real.stdout.splitlines() == ["missing", "4", "invalid", "invalid", "invalid"], real
    executed += 1
    if not mysql:
        executed += verify_maria_column_wrappers(client, directory, env)
        if int(limit.stdout.strip()) == 65536:
            executed += verify_maria_column_wrapper_packet(client, directory, env)
            executed += verify_maria_column_wrapper_packet(client, directory, env, stored_path=True)
            for selector in ("$.n[*].k", "$.n[0 to last].k", "$.n[0,1].k"):
                executed += verify_maria_column_wrapper_packet(client, directory, env, stored_path=True, path=selector)
        # The direct outer JSON input in a WITH definition fails to bind on MariaDB 11.8.
        sql = ("CREATE TEMPORARY TABLE member_source(payload JSON); INSERT INTO member_source VALUES('{}'); "
               "SELECT (WITH d AS (SELECT x.v FROM JSON_TABLE(j.payload,'$' COLUMNS(v JSON PATH '$')) AS x) "
               "SELECT v FROM d) FROM member_source AS j")
        run = subprocess.run([*client, "--batch"], input=sql, text=True, capture_output=True, env=env)
        assert run.returncode != 0 and "1054" in run.stderr and "j.payload" in run.stderr, run
        executed += 1

    def execute(case, document, *, metadata=False, correlated=False, raw=False, fallbacks=None, group_limit=None,
                unused=None):
        nonlocal executed
        selected = (directory / (prefix + "-path-" + case + ".sql")).read_text()
        if unused == "case":
            selected = "SELECT CASE WHEN @take THEN (" + selected + ") ELSE 7 END"
        elif unused == "no-rows":
            selected += " FROM (SELECT 1 WHERE @take) AS empty_input"
        representation = document if raw else json.dumps(document, ensure_ascii=False)
        payload = "NULL" if document is None else "CONVERT(0x" + representation.encode().hex() + " USING utf8mb4)"
        if correlated:
            marker = "FROM JSON_TABLE(?,"
            assert selected.count(marker) == 1
            selected = "SELECT (" + selected.replace(marker, "FROM JSON_TABLE(j.doc,", 1) + ") FROM (SELECT ? AS doc) AS j"
        if metadata:
            selected = "CREATE TEMPORARY TABLE korda_document_path_type AS " + selected + " AS extracted"
        values = """SET @e='{"empty":true}', @r='["error"]'; """
        if fallbacks is not None:
            def sql_value(value):
                if value is None:
                    return "NULL"
                if isinstance(value, str):
                    return "CONVERT(0x" + value.encode().hex() + " USING utf8mb4)"
                return str(value)
            missing, invalid = map(sql_value, fallbacks)
            values = f"SET @e={missing}, @r={invalid}; "
        arguments = "@e,@r,@doc" if fallbacks is not None or case == "scalar-default" else "@doc"
        if case == "serialized-default":
            arguments = "@doc,@e"
        if case in ("text-captured-missing", "chain-captured-empty", "indexed-captured-empty"):
            arguments = "@e,@doc"
        # NO_BACKSLASH_ESCAPES permits sending the actual UTF-8 statement without
        # doubling its size for the server's packet limit.
        statement = "'" + selected.replace("'", "''") + "'" if case.startswith("checked-decimal-") else (
            "CONVERT(0x" + selected.encode().hex() + " USING utf8mb4)")
        script = ("SET NAMES utf8mb4; SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; "
                  "SET @stmt=" + statement + ", @doc=" + payload + "; " +
                  values + "PREPARE j FROM @stmt; EXECUTE j USING " + arguments + "; DEALLOCATE PREPARE j;")
        if unused is not None:
            script = "SET @take=0; " + script
        if group_limit is not None:
            script = f"SET SESSION group_concat_max_len={int(group_limit)}; " + script
        if metadata:
            script += " SHOW COLUMNS FROM korda_document_path_type;"
        executed += 1
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=script, text=True, capture_output=True, env=env)

    for kind, text, expected in (("value", "0xff", Decimal(255)), ("query", "0xff", None),
                                 ("value", 7, Decimal(7)), ("query", 7, Decimal(7))):
        result = execute("checked-decimal-" + kind, {"n": text})
        assert result.returncode == 0, (kind, result.stderr)
        value = result.stdout.strip()
        assert (None if value == "NULL" else Decimal(value)) == expected, (kind, text, value)
    for kind in ("value", "query"):
        if mysql:
            # A materialized parameter used to lose the selected member after
            # byte 65,535. Both receivers must read the complete bound document.
            result = execute("checked-decimal-" + kind, {"padding": "x" * 65536, "n": 7})
            assert result.returncode == 0 and Decimal(result.stdout.strip()) == 7, (kind, result.stderr)
        for context in ("case", "no-rows"):
            result = execute("checked-decimal-" + kind, '{"n":7,"unused":1e131072}', raw=True, unused=context)
            assert result.returncode == 0, (kind, context, result.stderr)
            value = result.stdout.strip()
            expected = Decimal(7) if context == "case" else None
            assert (Decimal(value) if value else None) == expected, (kind, context, value)
    # The narrow-packet fixture cannot transmit the complete numeric input.
    # The ordinary server exercises the bound in every supported input radix.
    if int(limit.stdout.strip()) >= 1024 * 1024:
        first_unrepresentable = 10 ** 131072
        for delta, radix in ((-1, "x"), (0, "o"), (1, "b")):
            value = "0" + radix + format(first_unrepresentable + delta, radix)
            result = execute("checked-decimal-value", {"n": value})
            if delta < 0:
                # PostgreSQL NUMERIC accepts this value. The target DECIMAL cannot store it.
                assert result.returncode and "(22003)" in result.stderr, (family, radix, result.stderr)
            else:
                assert result.returncode == 0 and result.stdout.strip() == "NULL", (family, radix, result.stderr)
    verify_root_subscripts(execute)
    verify_object_members(execute, client, family, env)

    for doc, expected in (({}, "caught"), ({"nested": {"n": 17}}, "17"), (None, "NULL")):
        caught = execute("chain-captured-empty", doc, fallbacks=("caught", None))
        assert not caught.returncode and caught.stdout.strip() == expected, (family, caught)

    for doc, expected in (({}, "caught"), ({"nested": [[{"n": 17}]]}, "17"), (None, "NULL")):
        caught = execute("indexed-captured-empty", doc, fallbacks=("caught", None))
        assert not caught.returncode and caught.stdout.strip() == expected, (family, caught)

    for name, document, value, query in (
        ("member-filter", '{"items":[{"ok":false,"v":"x"},{"ok":true,"v":"a"},{"ok":[false,true],"v":"b"}]}', "invalid", '["a","b"]'),
        ("member-filter", '{"items":[{"ok":true,"ok":false,"v":"x"},{"ok":false,"ok":true,"v":"last"}]}', "last", '"last"'),
        ("member-filter-strict", '{"items":[{"ok":[true],"v":"array"},{"ok":true,"v":4}]}', "4", "4"),
        ("member-filter-strict", '{"items":[{"ok":true},{"ok":true,"v":4}]}', "invalid", "invalid"),
        ("current-boolean", '[false,{},[true,false]]', "invalid", '[true,false]'),
        ("current-not-boolean", '[true,3,null,false]', "invalid", '[null,false]'),
        ("strict-boolean", '[true]', "missing", "missing"),
        ("not-null", '[null,2,false]', "invalid", '[2,false]'),
        ("null-member", '[{},{"n":null,"v":3}]', "invalid", '{"n":null,"v":3}'),
        ("different-member", '[{"n":[false,true]}]', "invalid", '{"n":[false,true]}'),
        ("wildcard", '{"items":[[{"v":1},{"v":2}],{"v":3}]}', "invalid", "[1,2,3]"),
        ("wildcard-strict", '{"items":[]}', "missing", "missing"),
        ("wildcard-strict", '{"items":[null]}', "invalid", "invalid"),
        ("wildcard-strict", '{}', "invalid", "invalid"),
        ("double-wildcard", '[[1,2],[3],4]', "invalid", "[1,2,3,4]"),
        ("wildcard-type", '{"items":[3,[4],null]}', "invalid", '["number","array","null"]'),
        ("type", "null", "null", '"null"'),
        ("upper-type", "true", "boolean", '"boolean"'),
        ("mixed-size-method", "[1,2,3]", "3", "3"),
        ("type", "true", "boolean", '"boolean"'),
        ("type", "false", "boolean", '"boolean"'),
        ("type", "9223372036854775808", "number", '"number"'),
        ("type", '["x"]', "array", '"array"'),
        ("type", '"x"', "string", '"string"'),
        ("type", '{}', "object", '"object"'),
        ("size", '[]', "0", "0"),
        ("size", 'null', "1", "1"),
        ("size-strict", 'null', "invalid", "invalid"),
        ("size-strict", '[1,2,3]', "3", "3"),
        ("mixed-type", '{"items":[[{"v":null},{"v":"s"},{"v":true}]]}', "invalid", '["null","string","boolean"]'),
        ("mixed-size", '{"items":[{"v":[4,5]}]}', "2", "2"),
        ("mixed-size", '{"items":[{"v":4}]}', "invalid", "invalid"),
        ("subscript", '{"items":[[{"v":"nested"}]]}', "nested", '"nested"'),
        ("subscript", '{"items":[[{"v":"left"},{"v":"right"}]]}', "invalid", '["left","right"]'),
        ("subscript", '{"items":[[{"v":"first","v":"last"}]]}', "last", '"last"'),
        ("subscript", '{"items":{"v":"singleton"}}', "singleton", '"singleton"'),
        ("subscript", '{"items":[]}', "missing", "missing"),
        ("strict-subscript", '{"items":[[{"v":"nested"}]]}', "invalid", "invalid"),
        ("strict-subscript", '{"items":[{"v":null}]}', "NULL", "null"),
        ("strict-subscript", '{"items":[]}', "invalid", "invalid"),
        ("last-member", '{"items":[{"v":1},{"v":2},{"v":3}]}', "2", "2"),
        ("last-member", '{"items":{"v":1}}', "missing", "missing"),
        ("last-index", '{"items":[1,2,null]}', "NULL", "null"),
        ("last-index", '{"items":3}', "invalid", "invalid"),
        ("nested", '[{"n":{"k":1}},{"n":{"k":3}}]', "invalid", "[1,3]"),
        ("nested", '{"n":[{"k":2},{"k":4}]}', "invalid", "[2,4]"),
        ("nested", '{"n":[[{"k":8}]]}', "missing", "missing"),
        ("nested", '{"n":{"k":1},"n":{"k":3,"k":4}}', "4", "4"),
        ("nested", '{"n":{"k":null}}', "NULL", "null"),
        ("strict", '{"n":{}}', "invalid", "invalid"),
        ("strict", '[{"n":{"k":1}}]', "invalid", "invalid"),
        ("three", '{"n":{"k":[{"z":2},{"z":3}]}}', "invalid", "[2,3]"),
        ("quoted", '{"a.b":{"é":"apple"}}', "apple", '"apple"'),
    ):
        for kind, expected in (("value", value), ("query", query)):
            actual = execute(f"chain-{kind}-{name}", document, raw=True)
            assert actual.returncode == 0, (name, kind, document, actual.stderr)
            result = actual.stdout.rstrip("\n")
            if kind == "query" and expected not in ("invalid", "missing"):
                assert json.loads(result) == json.loads(expected), (name, kind, document, result, expected)
            else:
                assert result == expected, (name, kind, document, result, expected)

            nullable = execute(f"chain-{kind}-null-{name}", document, raw=True)
            throwing = execute(f"chain-{kind}-error-{name}", document, raw=True)
            if expected in ("missing", "invalid"):
                code = ("3665" if expected == "missing" else "3666") if mysql else ("4176" if expected == "missing" else "4178")
                assert nullable.returncode == 0 and nullable.stdout.strip() == "NULL", (name, document, nullable)
                assert throwing.returncode and code in throwing.stderr, (name, document, throwing)
            else:
                assert not nullable.returncode and not throwing.returncode and nullable.stdout == throwing.stdout, (name, document, nullable, throwing)

    if mysql:
        for document, expected in (({}, "from parameter"), ({"n": 12}, "12"), (None, "NULL")):
            current = execute("text-captured-missing", document, fallbacks=("from parameter", None))
            assert current.returncode == 0 and current.stdout.rstrip("\n") == expected, (document, current.stderr, current.stdout)

    for shape, rows in {
        "nested": [("{}", "-91"), ('{"n":{"k":null}}', "NULL"), ('{"n":{"k":3}}', "3"),
                   ('[{"n":{"k":3}},{"n":{"k":5}}]', "-97"), ('{"n":[{"k":8}]}', "8"),
                   ('{"n":{"k":"x"}}', "-97"), ('{"n":{"k":2147483648}}', "-97")],
        "strict": [("{}", "-97"), ('{"n":{}}', "-97"), ('{"n":{"k":42}}', "42"),
                   ('[{"n":{"k":3}}]', "-97")],
        "three": [('{"n":[{"k":{"z":3}},{"k":{"z":7}}]}', "-97"), ('{"n":{"k":{"z":9}}}', "9")],
        "quoted": [('{"a.b":{"é":35}}', "35")],
    }.items():
        for raw, wanted in rows:
            result = execute("chain-int32-" + shape, raw, raw=True)
            assert result.returncode == 0 and result.stdout.strip() == wanted, (shape, raw, result)
            hard = execute("chain-int32-error-" + shape, raw, raw=True)
            if wanted in {"-91", "-97"}:
                assert hard.returncode != 0, (shape, raw, hard)
            else:
                assert hard.returncode == 0 and hard.stdout.strip() == wanted, (shape, raw, hard)

    typed = {"int8": (12, "12"), "uint8": (12, "12"), "uint16": (12, "12"), "uint32": (12, "12"),
             "uint64": (18446744073709551615, "18446744073709551615"), "float32": (0.5, "0.5"),
             "float64": (0.5, "0.5"), "decimal": ("14.25", "14.25"), "date": ("2024-02-29", "2024-02-29")}
    for precision in range(7):
        tail = "." + "234567"[:precision] if precision else ""
        typed["time-" + str(precision)] = ("07:12:13" + tail, "07:12:13" + tail)
        typed["timestamp-" + str(precision)] = ("2024-02-29 07:12:13" + tail, "2024-02-29 07:12:13" + tail)
    for name, (value, expected) in typed.items():
        for mode in ("lax", "strict"):
            case = "member-target-" + name + "-" + mode
            for document, wanted in (({"n": {"k": value}}, expected), ({"n": {"k": None}}, "NULL"),
                                     ({"n": [{"k": value}]}, expected if mode == "lax" else None),
                                     ([{"n": {"k": value}}, {"n": {"k": value}}], None),
                                     ({}, "NULL" if mode == "lax" else None)):
                physical = execute(case, document)
                if wanted is None:
                    assert physical.returncode != 0, (name, mode, document, physical)
                else:
                    assert physical.returncode == 0 and physical.stdout.strip() == wanted, (case, document, physical)

    if not mysql:
        items = [{"n": "a" * 80}, {"n": "b" * 80}]
        large = execute("member-query-auto", items, group_limit=32)
        assert large.returncode == 0 and json.loads(large.stdout) == [item["n"] for item in items], large
        duplicates = '[{"n":1,"n":"' + "a" * 80 + '"},{"n":2,"n":"' + "b" * 80 + '"}]'
        no_array = execute("member-value-auto", duplicates, raw=True, group_limit=32)
        assert no_array.returncode == 0 and no_array.stdout.strip() == "invalid", no_array
        oversized = execute("member-query-auto", duplicates, raw=True, group_limit=32)
        assert oversized.returncode and "1242" in oversized.stderr, oversized

    for label, document, value, query in (
        ("auto", '[{"n":3},{"n":5}]', "invalid", "[3,5]"),
        ("lax", '[null,{"n":[7,8]}]', "invalid", "[7,8]"),
        ("strict", '[{"n":3}]', "invalid", "invalid"),
        ("auto", '{"n":1,"n":2}', "2", "2"),
        ("lax", '[{"n":1,"n":2},{"n":3,"n":4}]', "invalid", "[2,4]"),
        ("auto", '[{"n":true},[{"n":4}]]', "t", "true"),
        ("strict", '{"n":null,"n":3}', "3", "3"),
        ("upper", '{"n":2,"N":5}', "5", "5"),
        ("strict-upper", '{"n":2}', "invalid", "invalid"),
        ("missing", '{"n":2}', "missing", "missing"),
    ):
        for op, expected in (("value", value), ("query", query)):
            got = execute(f"member-{op}-{label}", document, raw=True)
            assert got.returncode == 0, (label, op, document, got.stderr)
            actual = got.stdout.rstrip("\n")
            if op == "query" and expected not in ("invalid", "missing"):
                assert json.loads(actual) == json.loads(expected), (label, document, expected, actual)
            else:
                assert actual == expected, (label, document, expected, actual)

    for name, key in [('empty', ''), ('dot', 'a.b'), ('quote', 'quoted"name'), ('backslash', 'reverse\\slash'), ('apostrophe', "it's"), ('accent', 'é'), ('unicode', '🙂/key'), ('punct', 'punct[0]'), ('escaped-n', 'n')]:
        token = json.dumps(key, ensure_ascii=False)
        alternate = json.dumps(key, ensure_ascii=True)
        single = "{" + token + ":13," + alternate + ":17}"
        array = "[" + single + ", {" + token + ":23}]"
        for mode in ("lax", "strict"):
            for document, value, query in ((single, "17", "17"), (array, "invalid", "[17,23]" if mode == "lax" else "invalid"),
                                           ("{}", "missing" if mode == "lax" else "invalid", "missing" if mode == "lax" else "invalid")):
                for role, expected in (("value", value), ("query", query)):
                    result = execute(f"quoted-{role}-{mode}-{name}", document, raw=True)
                    assert result.returncode == 0, (name, mode, role, result.stderr)
                    actual = result.stdout.rstrip("\n")
                    if expected.startswith("["):
                        assert json.loads(actual) == json.loads(expected), (name, mode, role, document, actual)
                    else:
                        assert actual == expected, (name, mode, role, document, actual, expected)

    for mode in ("lax", "strict"):
        for doc, value, query in [
            ('{"n":1,"n":3}', '3', '3'), ('{"n":null}', 'NULL', 'null'),
            ('{"n":[4]}', 'NULL', '[4]'), ('{}', 'NULL', 'NULL'),
            ('[{"n":1},{"n":2}]', 'NULL', '[1,2]' if mode == "lax" else 'NULL'),
            (None, 'NULL', 'NULL')
        ]:
            for role, expected in (("value", value), ("query", query)):
                got = execute(f"member-json-{role}-{mode}", doc, raw=True)
                assert got.returncode == 0, (mode, role, doc, got.stderr)
                raw = got.stdout.rstrip("\n")
                if expected == "NULL": assert raw == "NULL", (mode, role, doc, raw)
                else: assert json.loads(raw) == json.loads(expected), (mode, role, doc, raw)
                hard = execute(f"member-json-{role}-error-{mode}", doc, raw=True)
                empty = doc == '{}' and mode == 'lax'
                invalid = (doc == '{}' and mode == 'strict' or doc == '[{"n":1},{"n":2}]' or
                           role == "value" and doc == '{"n":[4]}')
                if empty or invalid:
                    code = ("3665" if empty else "3666") if mysql else ("4176" if empty else "4178")
                    assert hard.returncode and code in hard.stderr, (mode, role, doc, hard.stderr)
                else:
                    assert hard.returncode == 0 and hard.stdout == got.stdout, (mode, role, doc, hard)

    for case in ("query", "conditional", "wrapped", "serialized", "serialized-wrapped"):
        for document in (None, {}, {"n": None}, {"n": True}, {"n": "é"}, {"n": [1, 2]}, {"n": {"nested": 5}}):
            result = execute(case, document)
            assert result.returncode == 0, (case, document, result.stderr)
            text = result.stdout.rstrip("\n")
            if document is None or document == {} and case not in ("wrapped", "serialized-wrapped"):
                assert text == "NULL", (case, document, text)
            else:
                expected = {} if document == {} else ([document["n"]] if case in ("wrapped", "serialized-wrapped") else document["n"])
                value = json.loads(text)
                assert type(value) is type(expected) and value == expected, (case, document, text, expected)

    for i, role in enumerate(("plain", "conditional", "wrapped", "scalar")):
        for document, expected in (
            (None, [None] * 4), ({}, ["empty"] * 4), ({"items": []}, ["empty"] * 4),
            ({"items": None}, ["null", "null", "[null]", None]),
            ({"items": [None]}, ["null", "null", "[null]", None]),
            ({"items": "é"}, ['"é"', '"é"', '["é"]', "é"]),
            ({"items": [[1, 2]]}, ["[1,2]", "[1,2]", "[[1,2]]", "error"]),
            ({"items": [None, 12, "hi", {}]}, ["error", '[null,12,"hi",{}]', '[null,12,"hi",{}]', "error"]),
        ):
            actual = execute("sequence-" + role, document)
            assert actual.returncode == 0, (family, role, document, actual.stderr)
            got = actual.stdout.rstrip("\n")
            wanted = expected[i]
            if wanted and wanted.startswith("["):
                assert json.loads(got) == json.loads(wanted), (family, role, document, got)
            else:
                assert got == ("NULL" if wanted is None else wanted), (family, role, document, got, wanted)
    for doc, expected in (({"items": 7}, [7]), ({"items": ["s"]}, ["s"]),
                          ({"items": {"n": 3}}, [{"n": 3}]), ({"items": [None, 2]}, [[None, 2]])):
        nested = execute("sequence-nested", doc)
        assert nested.returncode == 0 and json.loads(nested.stdout) == expected, (family, doc, nested.stdout, nested.stderr)
    many = execute("sequence-error", {"items": [1, 2]})
    assert many.returncode and "1242" in many.stderr, (family, many)
    for fallback in ("raw æ text", "null", '"quoted"', None):
        for document, expected in (({}, fallback), (None, None), ({"n": None}, "null"), ({"n": "real"}, '"real"')):
            value = execute("serialized-default", document, fallbacks=(fallback, None))
            assert value.returncode == 0 and value.stdout.rstrip("\n") == ("NULL" if expected is None else expected), (document, expected, value)
    text_meta = execute("serialized", {"n": "é"}, metadata=True)
    assert text_meta.returncode == 0 and any(kind in text_meta.stdout.lower() for kind in ("char", "text")), text_meta
    error_empty = execute("serialized-error-empty", {})
    assert error_empty.returncode != 0 and "error" in error_empty.stderr.lower(), (family, error_empty)
    quoted = execute("quoted-member", {"o'clock.🍑": "preserved"})
    assert quoted.returncode == 0 and json.loads(quoted.stdout) == "preserved", (quoted.stdout, quoted.stderr)
    escaped = execute("escaped-members", {'a"b': {"slash\\key": [1, {"v": 7}]}})
    assert escaped.returncode == 0 and json.loads(escaped.stdout) == {"v": 7}, (escaped.stdout, escaped.stderr)
    encoded = execute("unicode-member", {"🙂/key": "selected", "other": "wrong"})
    assert encoded.returncode == 0 and encoded.stdout.rstrip("\n") == "selected", (encoded.stdout, encoded.stderr)
    control = execute("control-member", {"cut": 1, "cut\0\tkey": 7})
    assert control.returncode == 0 and json.loads(control.stdout) == 7, (control.stdout, control.stderr)
    for document, expected in ((None, "NULL"), ({}, "NULL"), ({"n": []}, "NULL"),
                               ({"n": [None]}, "null"), ({"n": [2, 7]}, "7"),
                               ({"n": 7}, "7")):
        result = execute("last", document)
        assert result.returncode == 0 and result.stdout.strip() == expected, (document, result.stdout, result.stderr)
    for values, expected in (([], "missing"), ([[{"x.y": "only"}]], "missing"),
                             ([[{"x.y": "other"}, {"x.y": "selected"}], [{"x.y": "last"}]], "selected")):
        result = execute("before-last", {'a".b': values})
        assert result.returncode == 0 and result.stdout.strip() == expected, (values, result.stdout, result.stderr)
    padded = execute("padded-index", {"n": [[2, 5], [9]]})
    assert padded.returncode == 0 and padded.stdout.strip() == "5", (padded.stdout, padded.stderr)
    distant = execute("large-index", {"n": [2, 5]})
    assert distant.returncode == 0 and distant.stdout.strip() == "NULL", (distant.stdout, distant.stderr)
    # Native SQL/JSON scalar text distinguishes a JSON Boolean from a string and
    # preserves the decimal scale even when the data has an explicit exponent.
    for token, expected in (
            ("false", "f"), ("true", "t"), ('"true"', "true"), ('"false"', "false"),
            ("1.20", "1.20"), ("-0.000", "0.000"), ("1e+2", "100"), ("1.2300e-5", "0.000012300"),
            ("-0.070000E+2", "-7.0000"), ("0.00000e2", "0.000"), ("0e2", "0"),
            ("9007199254740993.001000", "9007199254740993.001000"),
            ('"~1.20"', "~1.20"), ('"ends~~"', "ends~~"), ('"𐐷~"', "𐐷~"), ('""', "")):
        result = execute("text", '{"n":' + token + '}', raw=True)
        assert result.returncode == 0 and result.stdout.rstrip("\n") == expected, (token, result.stdout, result.stderr)
    for case in ("scalar", "scalar-default"):
        for doc in (None, {}, {"n": None}, {"n": False}, {"n": "x"}, {"n": 19}, {"n": [1]}, {"n": {}}):
            actual = execute(case, doc)
            assert actual.returncode == 0, (case, doc, actual.stderr)
            expected = None if doc is None else doc.get("n")
            if doc == {} and case == "scalar-default":
                expected = {"empty": True}
            elif doc and isinstance(expected, (list, dict)):
                expected = ["error"] if case == "scalar-default" else None
            text = actual.stdout.rstrip("\n")
            if expected is None:
                assert text == "NULL", (case, doc, text)
            else:
                value = json.loads(text)
                assert type(value) is type(expected) and value == expected, (case, doc, text, expected)
    cases = ([("decimal", {}, "1.1250"), ("decimal", {"n":"123456789012345678901234.1256"}, "123456789012345678901234.1256"),
              ("decimal", {"n":"1234567890123456789012345.1234"}, "NULL"), ("unsigned", {}, str(2**64-1)), ("unsigned", {"n": 2**64-1}, str(2**64-1)),
              ("unsigned", {"n": "invalid"}, "NULL"), ("double", {"n": 1.0000000000000002}, "1.0000000000000002"),
              ("double", {"n": "invalid"}, "-1.25")] if mysql else []) + (
             [("text", {"n": "é"}, "é"), ("text", {"n": True}, "t"), ("text", {"n": None}, "NULL"),
              ("text", {"n": "x" * 69000}, "x" * 69000), ("text-default", {}, "missing's"),
              ("text-default", {"n": [1]}, "bad"), ("text-default", {"n": None}, "NULL")])
    for case, doc, expected in cases:
        actual = execute(case, doc)
        assert actual.returncode == 0 and actual.stdout.rstrip("\n") == expected, (case, actual.stdout[:200], actual.stderr)

    if not mysql:
        # The wider native conversion distinguishes Single overflow before the server rounds to FLOAT.
        for doc, expected in [(None, "NULL"), ({}, "-1.5"), ({"n": None}, "NULL"), ({"n": True}, "1"), ({"n": False}, "0"),
                              ({"n": "16777217"}, "16777216"), ({"n": "1.00000011920928955078125"}, "1.0000001192092896"),
                              ({"n": "3.4028234663852886e38"}, "3.4028234663852886e38"), ({"n": "-3.4028236e38"}, "-7.25"),
                              ({"n": "1e309"}, "-7.25"), ({"n": "1.401298464324817e-45"}, "1.401298464324817e-45"),
                              ({"n": "7.006492321624086e-46"}, "0"), ({"n": "  +.125  "}, "0.125"),
                              ({"n": "0." + "0" * 3000 + "7e3001"}, "7"), ({"n": "Inf"}, "-7.25"),
                              ({"n": "1_000"}, "-7.25"), ({"n": "123x"}, "-7.25"), ({"n": "7\0x"}, "-7.25"),
                              ({"n": []}, "-7.25"), ({"n": {}}, "-7.25")]:
            result = execute("single", doc)
            assert result.returncode == 0 and result.stdout.strip() == expected, (doc, result.stdout, result.stderr)
        for doc in ({}, {"n": []}, {"n": "1e309"}, {"n": "abc"}):
            neutral = execute("single-null", doc)
            error = execute("single-error", doc)
            assert neutral.returncode == 0 and neutral.stdout.strip() == "NULL", (doc, neutral.stdout, neutral.stderr)
            assert error.returncode and "1242 (21000)" in error.stderr, (doc, error.stderr)
        # A warning can accompany the same native Double.MaxValue as a valid rounded result.
        largest_double = (2**53 - 1) * 2**971
        overflow_midpoint = (2**54 - 1) * 2**970
        max_text = "1.7976931348623157e308"
        for doc, expected in [(None, "NULL"), ({}, "-1.5"), ({"n": None}, "NULL"), ({"n": True}, "1"),
                              ({"n": "1.0000000000000002"}, "1.0000000000000002"),
                              ({"n": str(largest_double + 1)}, max_text), ({"n": str(overflow_midpoint - 1)}, max_text),
                              ({"n": str(overflow_midpoint - 1) + ".9999"}, max_text), ({"n": str(overflow_midpoint)}, "-7.25"),
                              ({"n": str(overflow_midpoint + 1)}, "-7.25"), ({"n": str(-overflow_midpoint)}, "-7.25"),
                              ({"n": str(-overflow_midpoint + 1)}, "-" + max_text), ({"n": "1.7976931348623158e308"}, max_text),
                              ({"n": "1.7976931348623159e308"}, "-7.25"), ({"n": "1e309"}, "-7.25"),
                              ({"n": "4.9406564584124654e-324"}, "5e-324"), ({"n": "2.4703282292062327e-324"}, "0"),
                              ({"n": "0e9999999999999"}, "0"), ({"n": "1_2"}, "-7.25"), ({"n": [7]}, "-7.25"),
                              ({"n": str(largest_double) + "0" * 2500 + "e-2500"}, max_text),
                              ({"n": str(overflow_midpoint) + "0" * 2500 + "e-2500"}, "-7.25")]:
            result = execute("double", doc)
            assert result.returncode == 0 and result.stdout.strip() == expected, (doc, result.stdout, result.stderr)
        for value, expected in ((overflow_midpoint - 1, max_text), (overflow_midpoint, "-7.25")):
            result = execute("double", '{"n":' + str(value) + '}', raw=True)
            assert result.returncode == 0 and result.stdout.strip() == expected, (value, result.stdout, result.stderr)
        rejected = execute("double-error", {"n": str(overflow_midpoint)})
        assert rejected.returncode and "1242 (21000)" in rejected.stderr, rejected.stderr
        neutral = execute("double-null", {"n": "1e309"})
        assert neutral.returncode == 0 and neutral.stdout.strip() == "NULL", (neutral.stdout, neutral.stderr)
        largest = "9" * 24 + ".9999"
        for name, document, expected in [
                ("28-4", None, "NULL"), ("28-4", {}, "7.1250"), ("28-4", {"n": None}, "NULL"),
                ("28-4", {"n": "x"}, "11.8750"), ("28-4", {"n": largest}, largest),
                ("28-4", {"n": largest + "49"}, largest), ("28-4", {"n": largest + "5"}, "11.8750"),
                ("28-4", {"n": "-" + largest}, "-" + largest), ("28-4", {"n": "-" + largest + "5"}, "11.8750"),
                ("28-4", {"n": "12345678901234567890123.1256"}, "12345678901234567890123.1256"),
                ("28-4", {"n": "-0.00005"}, "-0.0001"), ("28-4", {"n": "0.00004999"}, "0.0000"),
                ("28-4", {"n": "7" + "0" * 100 + "e-100"}, "7.0000"),
                ("2-2", {"n": "0.994"}, "0.99"), ("2-2", {"n": "-0.995"}, "NULL"),
                ("2-2", {"n": "0.005"}, "0.01"), ("2-2", {"n": "1.00"}, "NULL"),
                ("3-0", {"n": "999.499"}, "999"), ("3-0", {"n": "999.5"}, "NULL")]:
            result = execute("decimal-" + name, document)
            assert result.returncode == 0 and result.stdout.strip() == expected, (name, document, result.stdout, result.stderr)
        failed = execute("decimal-28-4-error", {"n": largest + "5"})
        assert failed.returncode and "1242 (21000)" in failed.stderr, failed.stderr
        for name, shape in (("28-4", "decimal(28,4)"), ("2-2", "decimal(2,2)"), ("3-0", "decimal(3,0)")):
            result = execute("decimal-" + name, {"n": 0}, metadata=True)
            assert result.returncode == 0 and result.stdout.strip().split("\t")[1:3] == [shape, "YES"], (shape, result.stdout, result.stderr)
        for target, coefficient, expected in [
                ("int32", "7" + "0" * 100 + "e-100", "7"),
                ("int32", "0." + "0" * 100 + "5e101", "5"),
                ("int64", "9223372036854775807" + "0" * 100 + "e-100", str(2**63 - 1)),
                ("uint64", "18446744073709551615" + "0" * 100 + "e-100", str(2**64 - 1)),
                ("uint64", "0e" + "9" * 30, "0"), ("uint64", "1e-" + "9" * 30, "0"),
                ("int64", "1e" + "9" * 30, "11"), ("int64", "1e" + "0" * 100 + "2", "100")]:
            for token in (coefficient, json.dumps(coefficient)):
                result = execute("integer-default-" + target, '{"n":' + token + '}', raw=True)
                assert result.returncode == 0 and result.stdout.strip() == expected, (target, token, result.stdout, result.stderr)
        forwarded = execute("integer-default-int32", {"n": 235}, correlated=True)
        assert forwarded.returncode == 0 and forwarded.stdout.strip() == "235", (forwarded.stdout, forwarded.stderr)
        for target, minimum, maximum in [
                ("int8", -128, 127), ("uint8", 0, 255), ("int16", -32768, 32767),
                ("uint16", 0, 65535), ("int32", -(2**31), 2**31 - 1), ("uint32", 0, 2**32 - 1),
                ("int64", -(2**63), 2**63 - 1), ("uint64", 0, 2**64 - 1)]:
            for policy, doc, expected in [
                    ("default", {"n": minimum}, str(minimum)), ("default", {"n": maximum}, str(maximum)),
                    ("default", {"n": minimum - 1}, "11"), ("default", {"n": maximum + 1}, "11"),
                    ("default", {"n": "1.5"}, "2"), ("default", {"n": False}, "0"),
                    ("default", {"n": str(minimum) + ".49"}, str(minimum)),
                    ("default", {"n": str(minimum) + ".5"}, "11" if minimum < 0 else "1"),
                    ("default", {"n": str(maximum) + ".49"}, str(maximum)), ("default", {"n": str(maximum) + ".5"}, "11"),
                    ("default", {"n": "1e-999"}, "0"),
                    ("default", {"n": "3tail"}, "11"), ("default", {"n": "1e200"}, "11"),
                    ("default", {"n": []}, "11"), ("default", {"n": {}}, "11"),
                    ("default", {}, "7"), ("default", None, "NULL"), ("default", {"n": None}, "NULL"),
                    ("null", {"n": maximum + 1}, "NULL"), ("error", {"n": None}, "NULL"),
                    ("error", {}, None), ("error", {"n": maximum + 1}, None), ("error", {"n": "1x"}, None)]:
                result = execute("integer-" + policy + "-" + target, doc)
                if expected is None:
                    assert result.returncode and "1242 (21000)" in result.stderr, (target, doc, result.stdout, result.stderr)
                else:
                    assert result.returncode == 0 and result.stdout.strip() == expected, (target, doc, result.stdout, result.stderr)

            for doc, values, expected in [
                    ({}, (minimum, maximum), str(minimum)), ({"n": maximum + 1}, (minimum, maximum), str(maximum)),
                    ({"n": 32}, (None, None), "32"), ({"n": None}, (minimum, maximum), "NULL"),
                    ({}, (None, maximum), "NULL"), ({"n": "bad"}, (minimum, None), "NULL")]:
                result = execute("integer-bound-" + target, doc, fallbacks=values)
                assert result.returncode == 0 and result.stdout.strip() == expected, (target, doc, result.stdout, result.stderr)
            result = execute("integer-default-" + target, {"n": 1}, metadata=True)
            assert result.returncode == 0, result.stderr
            wire, nullable = result.stdout.rstrip("\n").split("\t")[1:3]
            assert wire.split("(")[0].split()[0] == "bigint" and wire.endswith("unsigned") == target.startswith("u") and nullable == "YES", (target, wire, nullable)

    if not mysql:
        samples = {
            "date": ("date", "2001-02-03", "2004-05-06", {
                "2024-02-29": "2024-02-29", "240229": "2024-02-29", "2024/2/29": "2024-02-29",
                "2024-02-29T12:03:04": "2024-02-29", "9999-12-31": "9999-12-31",
                "2023-02-29": None, "2024-02-29junk": None, "2024-02-29 70:01:01": None,
                "0000-01-01": None, "0999-12-31": None, "2024-00-15": None, "20240229236001": None, 20240229: None}),
            "time6": ("time(6)", "01:02:03.444555", "20:15:30.111222", {
                "00:00:00.000001": "00:00:00.000001", "070809": "07:08:09.000000",
                "7:08": "07:08:00.000000", "23:59:59.999999": "23:59:59.999999",
                "2024-02-29T07:08:09": "07:08:09.000000", "07:08:09.1234568": "07:08:09.123456",
                "-00:00:00.000001": None, "24:00:00": None, "07:60:00": None, "07:01:61": None,
                "2023-02-29T07:08:09": None, "2024-02-29TT07:08:09": None, "9900": None, "139": "00:01:39.000000",
                "07:08:09junk": None, 70809: None}),
            "datetime6": ("datetime(6)", "2001-02-03 01:02:03.444555", "2004-05-06 20:15:30.111222", {
                "1000-01-01": "1000-01-01 00:00:00.000000", "20240229123456": "2024-02-29 12:34:56.000000",
                "2024-02-29T07:08:09.123456": "2024-02-29 07:08:09.123456",
                "9999-12-31 23:59:59.499999": "9999-12-31 23:59:59.499999",
                "9999-12-31 23:59:59.500000": None, "2024-02-29 00:00:00+02:00": None,
                "2024-02-29 00:00:00Z": None, "2024-02-29 12:13:14tail": None, "2023-02-29": None,
                "2024-02-29TT07:08:09": None, "20240229235561": None})
        }
        for name, (wire, missing, invalid, vectors) in samples.items():
            fixed = "temporal-default-" + name
            for document, expected in [(None, "NULL"), ({}, missing), ({"n": None}, "NULL"), ({"n": False}, invalid),
                    ({"n": []}, invalid), ({"n": {}}, invalid),
                    *(({"n": token}, value or invalid) for token, value in vectors.items())]:
                result = execute(fixed, document)
                assert result.returncode == 0 and result.stdout.strip() == expected, (name, document, result.stdout, result.stderr)
            for document, expected in [({}, missing), ({"n": "junk"}, invalid), ({"n": None}, "NULL")]:
                result = execute("temporal-bound-" + name, document, fallbacks=(missing, invalid))
                assert result.returncode == 0 and result.stdout.strip() == expected, (name, document, result.stdout, result.stderr)
            for document in ({}, {"n": "junk"}):
                result = execute("temporal-error-" + name, document)
                assert result.returncode != 0 and "1242 (21000)" in result.stderr, (name, document, result.stderr)
            null_policy = execute("temporal-null-" + name, {"n": "junk"})
            assert null_policy.returncode == 0 and null_policy.stdout.strip() == "NULL", (name, null_policy.stderr)
            info = execute(fixed, {}, metadata=True)
            assert info.returncode == 0 and info.stdout.rstrip("\n").split("\t")[1:3] == [wire, "YES"], (name, info.stdout, info.stderr)
            outer = execute(fixed, {"n": "junk"}, correlated=True)
            assert outer.returncode == 0 and outer.stdout.strip() == invalid, (name, outer.stderr)

    errors = [("query-error", {}, "3665" if mysql else "4176"), ("scalar-error", {"n":{}}, "3666" if mysql else "4178")]
    if not mysql:
        errors += [("type-error", {"n": {}}, "4178"), ("missing-error", {}, "4176")]
    for case, doc, code in errors:
        actual = execute(case, doc)
        assert actual.returncode != 0 and code in actual.stderr, (case, actual.stdout, actual.stderr)

    types = {"query": "longtext", "scalar": "json", "text":"longtext", "unsigned": "bigint unsigned", "double": "double", "decimal": "decimal(28,4)"} if mysql else {"query": "longtext", "scalar":"longtext", "text": "longtext", "single": "double", "double": "double"}
    for case, expected in types.items():
        result = execute(case, {"n": 1}, metadata=True)
        assert result.returncode == 0, result.stderr
        assert result.stdout.rstrip("\n").split("\t")[1:3] == [expected, "YES"], (case, result.stdout, expected)
    # These are engine counterexamples to the rejected representations, using the
    # same SQL mode and charset as the positive prepared statements.
    if mysql:
        boundaries = ("SELECT JSON_VALUE('{\"v\":\"0000-00-00\"}','$.v' RETURNING DATE), "
                      "JSON_VALUE('{\"v\":\"-28:00:00.123456\"}','$.v' RETURNING TIME(6)), "
                      "JSON_VALUE('{\"v\":1.2345}','$.v' RETURNING DECIMAL)")
        expected = ["0000-00-00", "-28:00:00.123456", "1"]
    else:
        boundaries = ("SELECT v FROM JSON_TABLE('{\"v\":\"not numeric\"}', '$' "
                      "COLUMNS(v BIGINT PATH '$.v' DEFAULT '7' ON ERROR)) AS j; SHOW WARNINGS")
        expected = None
    script = ("SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; " + boundaries)
    proof = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=script, text=True, capture_output=True, env=env)
    assert proof.returncode == 0, (family, proof.stderr)
    if mysql:
        assert proof.stdout.rstrip("\n").split("\t") == expected, proof.stdout
    else:
        assert proof.stdout.startswith("0\nWarning\t1366\t"), proof.stdout
    multiples = ("SELECT j.v FROM JSON_TABLE('[1,2]', '$' COLUMNS(v JSON PATH '$[*]' NULL ON ERROR)) AS j")
    proof = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=multiples, text=True, capture_output=True, env=env)
    assert proof.returncode == 0, proof.stderr
    if mysql:
        assert json.loads(proof.stdout) == [1, 2], proof.stdout
    else:
        assert proof.stdout.rstrip("\n") == "NULL", proof.stdout
    print(f"{prefix} verified {executed} prepared SQL/JSON outcome, wrapper, type and error cases.")


def constructed_wire_expected():
    texts = ["", "é", "Ａ", "🙂", "a ", "  ", "ab  ", "ab c", "x/y", 'q"e', "a\tb", "a\\b"]
    cases = [(label + str(i), value, width) for label, width in (("text", 2), ("long", 16))
             for i, value in enumerate(texts)]
    cases += [("text-bytes" + str(i), value, None) for i, value in enumerate(texts[:9])]
    cases += [("integer", -12, 2), ("integer-bytes", -(1 << 63), None), ("true", True, 4),
              ("false", False, 4), ("boolean-bytes", False, None), ("null", None, 3)]
    for label, value, width in cases:
        for operation in ("value", "query", "conditional", "wrapped"):
            if operation == "value":
                result = (value if value is None or isinstance(value, str) else
                          ("t" if value else "f") if isinstance(value, bool) else str(value))
            else:
                result = json.dumps([value] if operation == "wrapped" else value, ensure_ascii=False)
            if result is not None and width is not None:
                result = None if len(result.rstrip(" ")) > width else result[:width]
            yield label, operation, value, width, result


def boolean_cases():
    # Role codes give distinct observable defaults for an empty match and a conversion error.
    # Each fixture is checked against the original SQL/JSON functions on PostgreSQL.
    rows = [
        (None, "$.n", "null", "null"), ("{}", "$.n", "empty", "empty"),
        ('{"n":null}', "$.n", "null", "error"), ('{"n":true}', "$.n", "1", "1"),
        ('{"n":false}', "$.n", "0", "0"), ('{"n":1e0}', "$.n", "1", "1"),
        ('{"n":1.0}', "$.n", "error", "error"), ('{"n":0.000}', "$.n", "error", "error"),
        ('{"n":-0e2}', "$.n", "0", "0"), ('{"n":10e-1}', "$.n", "error", "error"),
        ('{"n":0.1e1}', "$.n", "1", "1"), ('{"n":10000000000000000000001}', "$.n", "error", "error"),
        ('{"n":" tRu "}', "$.n", "1", "error"), ('{"n":"off"}', "$.n", "0", "error"),
        ('{"n":"o"}', "$.n", "error", "error"), ('{"n":"~1"}', "$.n", "error", "error"),
        ('{"n":"１"}', "$.n", "error", "error"), ('{"n":"\\u0074rue"}', "$.n", "1", "error"),
        ('{"n":{}}', "$.n", "error", "error"), ('[0,1]', "$[*]", "error", "error"),
        ('[1]', "$[*]", "1", "1"), ('[]', "$[*]", "empty", "empty"),
        ('[]', "strict $.n", "error", "error"), ('[1,0]', "$[last]", "0", "0"),
        ('[true]', "$.size()", "1", "1"), ('{"a.b":"yes"}', '$."a.b"', "1", "error"),
    ]
    return rows


def boolean_expected(row, shape, invalid):
    document, _, scalar, query = row
    role = scalar if shape == "value" else query
    if shape == "array" and document is not None and role != "empty":
        role = "error"
    return {"null": None, "empty": str(1-invalid), "error": str(invalid), "0": "0", "1": "1"}[role]


def verify_boolean_postgres(psql, env=None):
    cases = boolean_cases()
    def literal(text):
        return "NULL" if text is None else "convert_from(decode('" + text.encode().hex() + "','hex'),'UTF8')"
    data = ",".join(f"({i},{literal(d)}::json,{literal(p)}::jsonpath)" for i,(d,p,_,_) in enumerate(cases))
    calls, expected = [], []
    for shape, wrap in [("value", ""), ("query", "WITHOUT WRAPPER"), ("conditional", "WITH CONDITIONAL WRAPPER"),
                        ("array", "WITH UNCONDITIONAL WRAPPER")]:
        op = "JSON_VALUE" if shape == "value" else "JSON_QUERY"
        for invalid in (0, 1):
            calls.append(f"{op}(d,p RETURNING boolean {wrap} DEFAULT {not invalid} ON EMPTY DEFAULT {bool(invalid)} ON ERROR)")
            expected.append([boolean_expected(row, shape, invalid) for row in cases])
    statement = "SELECT json_build_array(" + ",".join(calls) + ") FROM (VALUES " + data + ") v(i,d,p) ORDER BY i"
    output = subprocess.run([*psql, "-XqAt", "-v", "ON_ERROR_STOP=1"], input=statement, text=True, capture_output=True, check=True, env=env)
    for i,row in enumerate(output.stdout.splitlines()):
        observed = [None if value is None else str(int(value)) for value in json.loads(row)]
        assert observed == [column[i] for column in expected], (cases[i], observed, [column[i] for column in expected])
    assert len(output.stdout.splitlines()) == len(cases)


def verify_boolean_paths(client, directory, prefix, env):
    cases = boolean_cases()
    def literal(text):
        return "NULL" if text is None else "CONVERT(0x" + text.encode().hex() + " USING utf8mb4)"
    statements = ["SET NAMES utf8mb4"]
    expected = []
    for shape in ("value", "query", "conditional", "array", "literal"):
        for invalid in (0, 1):
            label = ("bound-boolean-" + shape if shape != "literal" else "boolean-literal") + "-" + str(invalid)
            sql = (directory / f"{prefix}-path-{label}.sql").read_text()
            statements += ["SET @q=" + literal(sql), "PREPARE boolstmt FROM @q"]
            for row in cases:
                if shape == "literal" and row[1] != "$.n":
                    continue
                statements += ["SET @d=" + literal(row[0]) + ", @p=" + literal(row[1]),
                               "EXECUTE boolstmt USING @d" + ("" if shape == "literal" else ",@p")]
                expected.append((row, shape, boolean_expected(row, "value" if shape == "literal" else shape, invalid)))
    control = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=";\n".join(statements)+";\n",
                             text=True, capture_output=True, env=env)
    assert control.returncode == 0, (len(control.stdout.splitlines()), control.stderr[-2600:])
    for (row, shape, wanted), actual in zip(expected, control.stdout.splitlines(), strict=True):
        assert actual == ("NULL" if wanted is None else wanted), (prefix, row, shape, actual, wanted)
    # Use a physical text column for the document to retain its original spelling on both servers.
    # The database's JSON column type may already have normalized a fractional number.
    stored = [r for r in cases if r[0] in (None, "{}", '{"n":null}', '{"n":true}', '{"n":false}',
              '{"n":" tRu "}', '{"n":"off"}', '{"n":"o"}', '[0,1]', '[1]', '[]', '[1,0]')]
    rows = ",".join(f"({i},{literal(d)},{literal(path)})" for i,(d,path,_,_) in enumerate(stored))
    script = ["SET NAMES utf8mb4", "CREATE TEMPORARY TABLE member_source(id INT,payload LONGTEXT,selector VARCHAR(100))",
              "INSERT INTO member_source VALUES " + rows]
    answers = []
    for invalid in (0, 1):
        for shape in ("value", "query"):
            statement = (directory / f"{prefix}-column-chain-row-boolean-{shape}-{invalid}.sql").read_text()
            script.append(statement)
            answers.extend(boolean_expected(row, shape, invalid) for row in stored)
    actual = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=";\n".join(script)+";\n",
                            text=True, capture_output=True, env=env)
    assert actual.returncode == 0, actual.stderr
    assert actual.stdout.splitlines() == ["NULL" if r is None else r for r in answers], (prefix, actual.stdout, answers)
    for name in ("array", "object"):
        for clause, selected in (("empty", "{}"), ("error", '{"n":"off"}')):
            statement = (directory / f"{prefix}-path-boolean-fallback-{clause}-{name}.sql").read_text()
            prepared = "SET @q=" + literal(statement) + "; PREPARE p FROM @q; SET @d=" + literal('{"n":true}') + "; EXECUTE p USING @d;"
            prepared += "SET @d=" + literal(selected) + "; EXECUTE p USING @d;"
            outcome = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=prepared,
                                     text=True, capture_output=True, env=env)
            assert outcome.stdout.splitlines() == ["1"] and outcome.returncode and "1242 (21000)" in outcome.stderr, (prefix, outcome)
    return len(expected) + len(answers) + 8


def verify_constructed_wire(client, directory, prefix, env):
    cases = list(constructed_wire_expected())
    queries = [(directory / (prefix + "-wire-" + label + "-" + op + ".sql")).read_text()
               for label, op, value, width, expected in cases]
    control = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                             input="SET SESSION sql_mode='NO_BACKSLASH_ESCAPES';\n"+";\n".join(queries)+";\n",
                             text=True, capture_output=True, env=env, check=True)
    observed = control.stdout.splitlines()
    assert len(observed) == len(cases), (len(observed), len(cases))
    for actual, (label, operation, _, _, expected) in zip(observed, cases):
        assert actual == ("NULL" if expected is None else expected.encode().hex().upper()), (prefix,label,operation,actual,expected)
    # PostgreSQL boolean input accepts unambiguous prefixes and ASCII whitespace.
    # JSON_QUERY keeps the quotes around strings. A wrapped array cannot convert.
    words = ["1", "1", "1", "1", "1", "0", "0", "0", None, None, None, None, "1", None]
    boolean_cases = [("boolean-word" + str(i), value, None) for i, value in enumerate(words)]
    boolean_cases += [("boolean-one", "1", "1"), ("boolean-zero", "0", "0"), ("boolean-two", None, None),
                      ("boolean-native-true", "1", "1"), ("boolean-native-false", "0", "0"), ("boolean-null", None, None)]
    expectations = [(label, op, value if op == "value" else None if op == "wrapped" else query)
                    for label, value, query in boolean_cases for op in ("value", "query", "conditional", "wrapped")]
    statements = [(directory / f"{prefix}-wire-{label}-{op}.sql").read_text() for label, op, _ in expectations]
    with_booleans = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                   input="SET NAMES utf8mb4; SET SESSION sql_mode='NO_BACKSLASH_ESCAPES';\n" +
                                   ";\n".join(statements) + ";\n", text=True, capture_output=True, env=env, check=True)
    for (label, op, expected), actual in zip(expectations, with_booleans.stdout.splitlines(), strict=True):
        assert actual == ("NULL" if expected is None else expected), (prefix, label, op, actual, expected)
    return len(cases) + len(expectations)


def verify_column_filters(client, directory, prefix, env):
    # Each expected array was selected by PostgreSQL 18.7 JSON_QUERY over these same rows.
    documents = [
        None,
        'null',
        '{}',
        '{"items":[]}',
        '{"items":{"ok":true,"v":0}}',
        '{"items":[{"ok":true,"v":1},{"ok":false,"v":2},{"ok":null,"v":3},{"v":4}]}',
        '{"items":[{"ok":[false,true],"v":"pair"},{"ok":[true],"v":"one"}]}',
        '{"items":[[{"ok":true,"v":"a"},{"ok":true,"v":"b"}]]}',
        '{"items":[{"ok":true},{"ok":true,"v":8}]}',
        '{"items":[{"ok":"true","v":"string"},{"ok":1,"v":"number"}]}',
        '{"items":[{"ok":null,"v":null},{"ok":false,"v":[]}]}',
        '{"items":[{"ok":false,"ok":true,"v":0},{"ok":false,"v":1}]}',
        '{"items":[{"ok":true,"v":1},{"ok":false,"v":2},{"ok":null,"v":3},{"v":4}]}',
    ]
    expected = {
        'lax': [None, None, None, None, [0], [1], ['pair', 'one'], ['a', 'b'], [8], None, None, [0], [1]],
        'strict': [None, None, None, None, None, [1], None, None, None, None, None, [0], [1]],
        'negated': [None, None, None, None, None, [2, 3], ['pair'], None, None, None, [None, []], [1], [2, 3]],
        'null': [None, None, None, None, None, [3], None, None, None, None, [None], None, [3]],
    }
    def literal(raw):
        return "NULL" if raw is None else "CONVERT(0x" + raw.encode().hex() + " USING utf8mb4)"
    rows = ",".join(f"({i},{literal(doc)})" for i, doc in enumerate(documents))
    setup = ("CREATE TEMPORARY TABLE member_source(id INT PRIMARY KEY,payload JSON); "
             "INSERT INTO member_source VALUES " + rows + "; ")
    for shape, values in expected.items():
        sql = (directory / (prefix + "-column-chain-filter-" + shape + ".sql")).read_text()
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                input=setup + sql, text=True, capture_output=True, env=env, check=True)
        actual = [None if line == "NULL" else json.loads(line) for line in result.stdout.splitlines()]
        assert actual == values, (prefix, shape, actual, values)
    return len(expected) * len(documents)


def verify_object_members(execute, client, family, env):
    source = '{"n":12345678901234567890123}'
    physical = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
        input=("CREATE TEMPORARY TABLE wildcard_number(j JSON NOT NULL); INSERT INTO wildcard_number VALUES('" +
               source + "'); SELECT JSON_TYPE(JSON_EXTRACT(j,'$.n')),JSON_UNQUOTE(JSON_EXTRACT(j,'$.n')) FROM wildcard_number;"),
        capture_output=True, text=True, check=True, env=env).stdout.rstrip("\n").split("\t")
    # MySQL stores this number as a binary JSON double before the path is evaluated.
    # MariaDB retains its decimal digits in the JSON column.
    expected_number = "1.2345678901234568e22" if family == "mysql" else "12345678901234567890123"
    assert physical == ["DOUBLE" if family == "mysql" else "INTEGER", expected_number], physical
    # A captured JSON document has its full decimal coefficient before storage.
    # Exercise the JSON-typed result separately from the explicit text conversion.
    for value in ("12345678901234567890123", "1.2300e-5", "0.123456789012345678901234567890",
                  '{"~1":[12345678901234567890123,"~1","tail~"]}'):
        result = execute("query", '{"n":' + value + '}', raw=True)
        assert result.returncode == 0, result.stderr
        actual = json.loads(result.stdout, parse_int=Decimal, parse_float=Decimal)
        assert actual == json.loads(value, parse_int=Decimal, parse_float=Decimal), (value, actual)
    if family == "mysql":
        # Buffer-sized documents need no recursive step per fractional token.
        # The selected value still keeps its original decimal coefficient.
        crowded = '{"siblings":[' + '1.20,' * 2000 + '0.33],"n":12345678901234567890123}'
        dense = execute("query", crowded, raw=True)
        assert dense.returncode == 0 and dense.stdout.strip() == "12345678901234567890123", dense
    for mode in ("lax", "strict"):
        on_non_object = "missing" if mode == "lax" else "invalid"
        for document, value, query in (
            ("{}", "missing", "missing"),
            (source, "12345678901234567890123", "12345678901234567890123"),
            ("null", on_non_object, on_non_object),
            ('{"n":null}', "NULL", "null"),
            ('{"n":[3]}', "invalid", "[3]"),
            ('{"bb":2,"z":1,"ab":3}', "invalid", "[1, 3, 2]"),
            ('{"ab":7,"aa":1,"ab":18,"z":2}', "invalid", "[2, 1, 18]"),
            (r'{"q":1,"q":7,"\u0071":9,"é":16,"ab":15,"z":14}', "invalid", "[9, 14, 15, 16]"),
            ('[{"bb":2,"z":1},{"b":4,"a":5},true,[{"n":100}]]', "invalid", "[1, 2, 5, 4]" if mode == "lax" else "invalid"),
            ('[null,{"n":7},[]]', "7" if mode == "lax" else "invalid", "7" if mode == "lax" else "invalid"),
        ):
            for name, expected in (("values", value), ("members", query)):
                result = execute("object-" + name + "-" + mode, document, raw=True)
                assert result.returncode == 0, (mode, document, result.stderr)
                actual = result.stdout.rstrip("\n")
                assert actual == expected, (mode, document, expected, actual)


def verify_root_subscripts(execute):
    # Orders from the matching PostgreSQL 18 SQL/JSON paths. Each entry gives selected
    # positions for a four-element input and the number of repetitions of a scalar.
    paths = {"first": ([0, 1, 2], 1), "tail": ([1, 2, 3], 0), "last-two": ([2, 3], 1),
             "clipped": ([0, 1, 2], 1), "before": ([], 0), "descending": ([], 0),
             "last-first": ([], 1), "repeat": ([0, 0, 1], 2), "mixed": ([2, 0, 1, 2], 1),
             "empty-middle": ([0, 0], 2), "negative": ([0, 1], 1), "negative-first": ([0, 1], 1)}
    array = [None, True, {"k": "v"}, [7]]
    for name, (indices, copies) in paths.items():
        for document, matches in (([], []), (array, [array[i] for i in indices]), (3, [3] * copies),
                                  ({"k": 4}, [{"k": 4}] * copies), ("null", [None] * copies)):
            for operation in ("value", "query"):
                result = execute(f"range-{operation}-{name}", document, raw=document == "null")
                assert result.returncode == 0, (name, document, result.stderr)
                actual = result.stdout.rstrip("\n")
                if not matches:
                    assert actual == "missing", (name, operation, document, actual)
                elif operation == "query":
                    expected = matches if len(matches) > 1 else matches[0]
                    assert json.loads(actual) == expected, (name, document, actual, expected)
                elif len(matches) != 1 or isinstance(matches[0], (list, dict)):
                    assert actual == "invalid", (name, document, actual)
                elif matches[0] is None:
                    assert actual == "NULL", (name, document, actual)
                else:
                    assert actual == json.dumps(matches[0]), (name, document, actual)
            for role in ("value", "query"):
                result = execute(f"range-json-{role}-{name}", document, raw=document == "null")
                assert result.returncode == 0, (name, role, document, result.stderr)
                text = result.stdout.rstrip("\n")
                if not matches or role == "value" and (len(matches) != 1 or matches[0] is None or isinstance(matches[0], (dict, list))):
                    assert text == "NULL", (name, role, document, text)
                else:
                    expected = matches[0] if len(matches) == 1 else matches
                    assert json.loads(text) == expected, (name, role, document, text, expected)
                strict = execute(f"range-json-{role}-error-{name}", document, raw=document == "null")
                if len(matches) != 1 or role == "value" and isinstance(matches[0], (dict, list)):
                    assert strict.returncode and "1242" in strict.stderr, (name, role, document, strict.stderr)
                else:
                    assert strict.returncode == 0 and strict.stdout == result.stdout, (name, role, document, strict.stderr)
        assert execute("range-query-" + name, None).stdout.strip() == "NULL", name

    # Strict wildcard yields an empty stream for an empty array. A numeric
    # subscript, reversed range or an invalid list element is a structural error.
    strict = {"first": [0], "last": [2], "full": [0, 1, 2], "descending": None,
              "beyond": None, "negative": None, "repeat": [0, 0], "mixed": [0, 2, 0], "wildcard": [0, 1, 2]}
    for label, indices in strict.items():
        for doc, matches in (([2, 4, 6], None if indices is None else [[2, 4, 6][i] for i in indices]),
                             ([], [] if label == "wildcard" else None), ("null", None), (3, None), ({"v": 2}, None)):
            for role in ("value", "query"):
                result = execute(f"range-{role}-strict-{label}", doc, raw=doc == "null")
                assert result.returncode == 0, (label, role, doc, result.stderr)
                text = result.stdout.rstrip("\n")
                if matches is None or role == "value" and len(matches) > 1:
                    assert text == "invalid", (label, role, doc, text)
                elif not matches:
                    assert text == "missing", (label, role, doc, text)
                else:
                    assert json.loads(text) == (matches[0] if len(matches) == 1 else matches), (label, role, doc, text)
        assert execute(f"range-query-strict-{label}", None).stdout.strip() == "NULL"


def _verify_numeric_radix_carries():
    """Certify the single carry used for each of the six fixed SQL coefficient squares."""
    base = 1 << 96
    number = 5 ** 2048
    for _ in range(6):
        # Isolate each convolution coefficient in a 256-bit lane. At most
        # 3,200 products of two 96-bit limbs contribute to any coefficient.
        raw = number.to_bytes((number.bit_length() + 7) // 8, "little")
        expanded = b"".join(raw[i:i + 12].ljust(32, b"\0") for i in range(0, len(raw), 12))
        square = int.from_bytes(expanded, "little") ** 2
        packed = square.to_bytes((square.bit_length() + 7) // 8, "little")
        coefficients = [int.from_bytes(packed[i:i + 32], "little") for i in range(0, len(packed), 32)] + [0, 0]
        carry = 0
        normalized = bytearray()
        for i, value in enumerate(coefficients):
            digit = value % base
            if i >= 1:
                digit += coefficients[i - 1] // base % base
            if i >= 2:
                digit += coefficients[i - 2] // (base * base)
            assert digit <= 2 * base - 2
            carry, low = divmod(digit + carry, base)
            normalized.extend(low.to_bytes(12, "little"))
        number *= number
        assert carry == 0 and int.from_bytes(normalized, "little") == number
    assert number << 131072 == 10 ** 131072


def verify_packet(client, family, directory, env=None):
    """Replay the prepared source at the actual 4096-byte server limit."""
    prefix = "MySql" if family == "mysql" else "MariaDb"

    def quoted(statement):
        # NO_BACKSLASH_ESCAPES is part of this profile. Sending SQL as a hex
        # literal would double the fixture's PREPARE command on the wire.
        return "'" + statement.replace("'", "''") + "'"

    def run(sql):
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                              input=sql, text=True, capture_output=True, env=env)

    assert run("SELECT @@max_allowed_packet").stdout.strip() == "4096"
    oversized = run("SELECT OCTET_LENGTH('" + "x" * 65536 + "')")
    packet_errors = ("ERROR 1153 ", "ERROR 2006 ") if family == "mariadb" else ("ERROR 1153 ",)
    assert oversized.returncode and any(line.startswith(packet_errors) for line in oversized.stderr.splitlines()), family
    _verify_numeric_radix_carries()
    forms = ["direct", "derived", "ctas"]
    checked = 0
    if family == "mariadb":
        from mysql_json_utc_literals import verify_stored_packet
        checked += verify_stored_packet(client, directory, env)
    for receiver in ("value", "query"):
        query = (directory / f"{prefix}-path-checked-decimal-{receiver}.sql").read_text()
        result = run("SET SESSION sql_mode='STRICT_TRANS_TABLES,NO_BACKSLASH_ESCAPES,ONLY_FULL_GROUP_BY'; "
                     "SET @q=" + quoted(query) + "; PREPARE q FROM @q; "
                     """SET @doc='{"n":7}'; EXECUTE q USING @doc;""")
        assert result.returncode == 0 and Decimal(result.stdout.strip()) == 7, (receiver, result.stderr, result.stdout)
        checked += 1
    if family == "mysql":
        # A small selected value can live beyond ICU's 2 KiB UTF-16 scratch
        # buffer on a connection that accepts a full 4 KiB document.
        # Also serialize a large selected subtree containing marked strings.
        query = (directory / "MySql-path-query.sql").read_text()
        statement = "SET @q=" + quoted(query) + "; PREPARE q FROM @q; "
        for padding in (16, 2050, 3000):
            for lexeme in ("12345678901234567890123", "1.2300", '"~12"'):
                document = ("""CONCAT('{"skip":"',REPEAT('x',""" + str(padding) +
                            """),'","n":""" + lexeme + """}')""")
                result = run(statement + "SET @doc=" + document + "; EXECUTE q USING @doc;")
                assert result.returncode == 0 and result.stdout.strip() == lexeme, (padding, lexeme, result.stderr, result.stdout)
                checked += 1
        for leading, trailing in (
            ('{"skip":"', '","n":12345678901234567890123}'),
            ('{"n":12345678901234567890123,"skip":"', '"}'),
            ('{"nested":{"n":1},"n":12345678901234567890123,"skip":"', '"}'),
            ('{"n":1,"skip":"', '","nested":{"n":2},"\\u006e":12345678901234567890123}'),
        ):
            parts = ["CONVERT(0x" + piece.encode().hex() + " USING utf8mb4)" for piece in (leading, trailing)]
            padding = 4096 - len(leading.encode()) - len(trailing.encode())
            doc = "CONCAT(" + parts[0] + ",REPEAT('x'," + str(padding) + ")," + parts[1] + ")"
            result = run(statement + "SET @doc=" + doc + "; SELECT OCTET_LENGTH(@doc); EXECUTE q USING @doc;")
            assert result.returncode == 0 and result.stdout.splitlines() == ["4096", "12345678901234567890123"], result
            checked += 1
        for shape, expects in (
            ("value", ("12345678901234567890123", "7", "object")),
            ("wrapped", ("[12345678901234567890123]", "[7]", '["object"]')),
        ):
            bound = (directory / f"MySql-path-bound-{shape}.sql").read_text()
            prepare = ("SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES'; " +
                       "SET @s='" + bound.replace("'", "''") + "'; PREPARE b FROM @s; ")
            begin, end = '{"p":"', '","n":12345678901234567890123,"a":{"v":7}}'
            doc = "CONCAT('" + begin + "',REPEAT('x'," + str(4096-len(begin)-len(end)) + "),'" + end + "')"
            for path, expected in zip(('$."n"', '$.a.v', '$.type()'), expects):
                result = run(prepare + "SET @d=" + doc + ",@path='" + path +
                             "'; SELECT OCTET_LENGTH(@d); EXECUTE b USING @d,@path;")
                assert result.returncode == 0 and result.stdout.splitlines() == ["4096", expected], (shape, path, result)
                checked += 1
            array = """CONCAT('["',REPEAT('x',4068),'",12345678901234567890123]')"""
            result = run(prepare + "SET @d=" + array + ",@path='$.type()'; SELECT OCTET_LENGTH(@d); EXECUTE b USING @d,@path;")
            expected = "array" if shape == "value" else '["array"]'
            assert result.returncode == 0 and result.stdout.splitlines() == ["4096", expected], (shape, result)
            checked += 1
        tree = run(statement + """SET @doc=CONCAT('{"n":{"large":"',REPEAT('x',2600),
            '","number":12345678901234567890123,"number~":"~1.230","fraction":1.2300}}'); EXECUTE q USING @doc;""")
        assert tree.returncode == 0, tree.stderr
        assert json.loads(tree.stdout, parse_float=str) == {
            "large": "x" * 2600, "number": 12345678901234567890123, "number~": "~1.230", "fraction": "1.2300",
        }
        checked += 1
    for n in (682, 683):
        for name, wrappers in (("query", 0), ("conditional", 0), ("wrapped", 1), ("composed", 2), ("nested", 3)):
            original = (directory / (prefix + "-path-" + name + ".sql")).read_text() + " AS result"
            for form in forms:
                selected = (original if form == "direct" else "SELECT result FROM (" + original + ") AS d"
                            if form == "derived" else "CREATE TEMPORARY TABLE path_check AS " + original)
                script = ("SET NAMES utf8mb4; SET SESSION sql_mode='STRICT_TRANS_TABLES,NO_BACKSLASH_ESCAPES,ONLY_FULL_GROUP_BY'; "
                          "SET @p=CONCAT('{\"n\":[', REPEAT('1000,'," + str(n-1) + "),'1000]}'); "
                          "SET @s=" + quoted(selected) + "; PREPARE p FROM @s; EXECUTE p USING @p;")
                if form == "ctas":
                    script += " SELECT result FROM path_check;"
                actual = run(script)
                checked += 1
                fits = n * 6 + wrappers * 2 <= 4096 or (family == "mariadb" and wrappers == 0)
                if not fits:
                    assert actual.returncode and ("1242" in actual.stderr or "1301" in actual.stderr), (family, n, name, form, actual.stdout[:150], actual.stderr)
                    continue
                assert actual.returncode == 0, (family, n, name, form, actual.stderr)
                value = json.loads(actual.stdout)
                for _ in range(wrappers):
                    assert len(value) == 1
                    value = value[0]
                assert value == [1000] * n, (family, n, name, form)
    for n in (682, 683):
        for name, depth in (("sequence-conditional", 0), ("sequence-nested", 1)):
            selected = (directory / (prefix + "-path-" + name + ".sql")).read_text()
            script = ("SET @doc=CONCAT('{\"items\":[',REPEAT('1000,'," + str(n - 1) + "),'1000]}'); "
                      "SET @s=" + quoted(selected) + "; "
                      "PREPARE p FROM @s; EXECUTE p USING @doc;")
            actual = run(script)
            checked += 1
            # Both engines serialize RETURNING text with a comma and space.
            if len(json.dumps([1000] * n)) + 2 * depth > 4096:
                assert actual.returncode and ("1242" in actual.stderr or "1301" in actual.stderr), (family, name, n, actual)
            else:
                assert actual.returncode == 0, (family, name, n, actual.stderr)
                value = json.loads(actual.stdout)
                assert value == ([[1000] * n] if depth else [1000] * n), (family, name, n)
                if depth == 0:
                    assert actual.stdout.rstrip("\n") == json.dumps(value), (family, name, n)
    fallback = (directory / (prefix + "-path-scalar-default.sql")).read_text()
    for n in (681, 683):
        for document in ({"n": 12}, {}, {"n": []}):
            script = ("SET @fallback=CONCAT('[',REPEAT('1000,'," + str(n-1) + "),'1000]'); "
                      "SET @doc=CONVERT(0x" + json.dumps(document).encode().hex() + " USING utf8mb4), "
                      "@s=" + quoted(fallback) + "; "
                      "PREPARE p FROM @s; EXECUTE p USING @fallback,@fallback,@doc;")
            actual = run(script)
            checked += 1
            if document == {"n": 12}:
                assert actual.returncode == 0 and actual.stdout.strip() == "12", (family, n, document, actual.stderr)
            elif n == 683 and family == "mysql":
                assert actual.returncode and ("1242" in actual.stderr or "1301" in actual.stderr), (family, n, document, actual.stderr)
            else:
                assert actual.returncode == 0 and json.loads(actual.stdout) == [1000] * n, (family, n, document, actual.stderr)
    for role in ("value", "query"):
        selected = (directory / (prefix + "-path-range-" + role + "-repeat.sql")).read_text()
        script = ("SET SESSION sql_mode='STRICT_TRANS_TABLES,NO_BACKSLASH_ESCAPES,ONLY_FULL_GROUP_BY'; "
                  "SET @d=JSON_ARRAY(REPEAT('x',2500)); SET @s='" + selected.replace("'", "''") +
                  "'; PREPARE p FROM @s; EXECUTE p USING @d;")
        result = run(script)
        checked += 1
        if role == "value":
            assert result.returncode == 0 and result.stdout.strip() == "invalid", (family, role, result.stderr)
        else:
            assert result.returncode and ("1242" in result.stderr or "1301" in result.stderr), (family, role, result.stderr)
    chain = (directory / (prefix + "-path-chain-query-nested.sql")).read_text()
    for n in (682, 683):
        for form in forms:
            original = chain + " AS result"
            statement = (original if form == "direct" else "SELECT result FROM (" + original + ") AS d"
                         if form == "derived" else "CREATE TEMPORARY TABLE chain_packet AS " + original)
            script = ("SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; "
                      "SET @doc=CONCAT('{\"n\":{\"k\":[',REPEAT('1000,'," + str(n - 1) + "),'1000]}}'); " +
                      "SET @s='" + statement.replace("'", "''") + "'; PREPARE p FROM @s; EXECUTE p USING @doc;")
            if form == "ctas":
                script += " SELECT result FROM chain_packet;"
            result = run(script)
            checked += 1
            if len(json.dumps([1000] * n)) > 4096:
                assert result.returncode and ("1242" in result.stderr or "1301" in result.stderr), (family, n, form, result)
            else:
                assert result.returncode == 0 and result.stdout.rstrip("\n") == json.dumps([1000] * n), (family, n, form, result)
    selected = (directory / (prefix + "-path-object-members-lax.sql")).read_text()
    for doc, expected in (
        ("JSON_OBJECT('zz',REPEAT('x',80),'a',REPEAT('y',80))", ["y" * 80, "x" * 80]),
        ("""CONCAT('{"a":0,"a":"',REPEAT('x',80),'","b":323}')""", ["x" * 80, 323]),
        ("""CONCAT('{"n":[',REPEAT('1000,',681),'1000]}')""", [1000] * 682),
        ("""CONCAT('{"n":[',REPEAT('1000,',682),'1000]}')""", [1000] * 683),
    ):
        original = selected + " AS result"
        for form in forms:
            statement = (original if form == "direct" else "SELECT result FROM (" + original + ") AS d"
                         if form == "derived" else "CREATE TEMPORARY TABLE path_check AS " + original)
            script = ("SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; "
                      "SET SESSION group_concat_max_len=32; SET @doc=" + doc + "; SET @s='" +
                      statement.replace("'", "''") + "'; PREPARE p FROM @s; EXECUTE p USING @doc;")
            if form == "ctas":
                script += " SELECT result FROM path_check;"
            result = run(script)
            checked += 1
            if len(json.dumps(expected).encode()) > 4096:
                assert result.returncode and ("1242" in result.stderr or "1301" in result.stderr), (form, result)
            else:
                assert result.returncode == 0 and result.stdout.rstrip("\n") == json.dumps(expected), (family, form, result)
    if family == "mariadb":
        # The coefficient fits one packet. Its shortened scientific form must stay bounded too.
        for case in ("integer-default-int64", "single", "double"):
            selected = (directory / ("MariaDb-path-" + case + ".sql")).read_text()
            script = ("SET @d=CONCAT('{\"n\":\"7',REPEAT('0',3000),'e-3000\"}'); "
                      "SET @s=" + quoted(selected) + "; "
                      "PREPARE p FROM @s; EXECUTE p USING @d;")
            actual = run(script)
            checked += 1
            assert actual.returncode == 0 and actual.stdout.strip() == "7", (actual.stdout, actual.stderr)
    print(f"{prefix} verified {checked} packet-boundary rows through direct SELECT, derived SELECT and CTAS.")

def verify_maria_column_wrappers(client, directory, env):
    selection = (directory / "MariaDb-column-chain-wrapped.sql").read_text()
    inputs = [
        ('{"n":[{"k":null},{"k":[7]}]}', [None, [7]]),
        ('[{"n":{"k":1}},{"n":[{"k":3},{"k":9}]}]', [1, 3, 9]),
        (r'{"n":[{"k":1,"k":2},{"\u006b":3}]}', [2, 3]),
        ('{"n":{"k":"single"}}', "single"),
        ('{"unknown":1}', None),
    ]
    for value in ("left", "right", "left"):
        inputs.append((json.dumps({"prefix": "x"*2048, "n": {"k": value}}), value))
    prefix = "CREATE TEMPORARY TABLE member_source(id INT, payload LONGTEXT); INSERT INTO member_source VALUES "
    clean = ",".join(f"({i},CONVERT(0x{doc.encode().hex()} USING utf8mb4))" for i, (doc, _) in enumerate(inputs))
    def rows(sql):
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                input=sql, text=True, capture_output=True, env=env, check=True)
        return result.stdout.splitlines()
    for limit in ("DEFAULT", 4, 5):
        values = rows(f"SET group_concat_max_len={limit};SET max_sort_length=64;" + prefix + clean + ";" + selection)
        assert [None if v == "NULL" else json.loads(v) for v in values] == [v for _, v in inputs]
    setup = ("SET group_concat_max_len=4; SET max_recursive_iterations=1; "
             "CREATE TEMPORARY TABLE member_source(id INT,payload LONGTEXT); ")
    many = """INSERT INTO member_source VALUES(1,CONCAT('{"n":[',REPEAT('{"k":1},',2050),'{"k":2}]}'));"""
    array, = rows(setup + many + selection)
    assert json.loads(array) == [1] * 2050 + [2]
    return 4

def verify_maria_column_wrapper_packet(client, directory, env, stored_path=False, path="$.n.k"):
    # Run on the isolated 64 KiB packet profile. The stored source documents are
    # larger than the connection packet, including when their selected values fit.
    packet = 65536
    name = "row-path-wrapped" if stored_path else "wrapped"
    selection = (directory / f"MariaDb-column-chain-{name}.sql").read_text()
    order = " ORDER BY `j`.`id` ASC"
    assert selection.endswith(order)
    with tempfile.TemporaryDirectory() as temp:
        data = Path(temp) / "documents"
        with data.open("w") as stream:
            for delta in (-1, 0, 1):
                stream.write(f'{delta}\t{{"n":[{{"k":"' + "x" * (packet - 7 + delta) + '"},{"k":7}]}\n')
        file = str(data).replace("'", "''")
        selector = f",selector VARCHAR(255) DEFAULT '{path}'" if stored_path else ""
        setup = (f"SET group_concat_max_len=4; CREATE TEMPORARY TABLE member_source(id INT,payload LONGTEXT{selector}); "
                 f"LOAD DATA LOCAL INFILE '{file}' INTO TABLE member_source FIELDS TERMINATED BY 0x09 "
                 "ESCAPED BY '' LINES TERMINATED BY 0x0A (id,payload); ")
        def execute(sql):
            return subprocess.run([*client, "--local-infile=1", "--batch", "--skip-column-names"],
                                  input=setup + sql, env=env, text=True, capture_output=True)
        sizes = execute("SELECT @@max_allowed_packet,id,OCTET_LENGTH(payload),"
                        "OCTET_LENGTH(JSON_VALUE(payload,'$.n[0].k')) FROM member_source ORDER BY id")
        sizes.check_returncode()
        assert [r.split("\t") for r in sizes.stdout.splitlines()] == [
            [str(packet), str(d), str(packet + 17 + d), str(packet - 7 + d)] for d in (-1, 0, 1)]
        for delta in (-1, 0, 1):
            selected = selection[:-len(order)] + f" WHERE `j`.`id`={delta}" + order
            result = execute("SELECT OCTET_LENGTH(q.Value1),JSON_LENGTH(q.Value1),"
                             "OCTET_LENGTH(JSON_VALUE(q.Value1,'$[0]')),JSON_VALUE(q.Value1,'$[1]') "
                             f"FROM ({selected}) AS q")
            if delta > 0:
                assert result.returncode and "1242 (21000)" in result.stderr, result
            else:
                result.check_returncode()
                assert result.stdout.strip().split("\t") == [str(packet + delta), "2", str(packet - 7 + delta), "7"]
    return 3
