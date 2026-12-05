"""Exercise SQL/JSON query text serialization using server-side prepared statements."""

import subprocess


def verify(client, directory, family, env):
    # PostgreSQL JSONB uses the last equivalent key, orders keys by UTF-8 byte
    # length and bytes, and prints numeric scale and JSON control escapes.
    rows = [
        (None, None, []), ('{}', None, []),
        ('{"s":null}', 'null', ['null']), ('{"s":"true"}', '"true"', ['"true"']),
        ('{"s":true}', 'true', ['true']), ('{"s":"null"}', '"null"', ['"null"']), ('{"s":-0.000}', '0.000', ['0.000']),
        ('{"s":1.2300e-5}', '0.000012300', ['0.000012300']),
        ('{"s":12345678901234567890123}', '12345678901234567890123', ['12345678901234567890123']),
        ('{"s":[]}', '[]', []),
        ('{"s":[2,1.20,true,null,{}]}', '[2, 1.20, true, null, {}]', ['2', '1.20', 'true', 'null', '{}']),
        ('{"s":"🚀"}', '"🚀"', ['"🚀"']),
        (r'{"s":{"🚀":"b","a":1,"\u0061":2,"é":"x","z":[1,{}]}}',
         '{"a": 2, "z": [1, {}], "é": "x", "🚀": "b"}',
         ['{"a": 2, "z": [1, {}], "é": "x", "🚀": "b"}']),
        (r'{"s":{"b\u001a":"c\\u000B","L":"\u000b"}}',
         r'{"L": "\u000b", "b\u001a": "c\\u000B"}', [r'{"L": "\u000b", "b\u001a": "c\\u000B"}']),
    ]
    large = ['0'] * 450
    rows.append(('{"s":[' + ','.join(large) + ']}', '[' + ', '.join(large) + ']', large))
    batches = [
        (0, "without", "fixed", "null"), (0, "conditional", "bound", "value"),
        (0, "unconditional", "array", "raise"), (2, "without", "fixed", "null"), (2, "unconditional", "array", "containers"),
        (1, "without", "fixed", "containers"), (4, "conditional", "array", "raise"),
        (12, "unconditional", "bound", "value"), (80, "without", "bound", "null"),
        (2048, "conditional", "fixed", "value"), (2048, "unconditional", "array", "null"),
    ]

    def arg(value):
        return 'NULL' if value is None else 'CONVERT(0x' + value.encode().hex() + ' USING utf8mb4)'

    cases = []
    statements = ["SET NAMES utf8mb4; SET SESSION group_concat_max_len=7;"]
    for width, wrapper, selector, policy in batches:
        name = f"{family}-varchar-query-{width}-{wrapper}-{selector}-{policy}"
        sql = (directory / (name + ".sql")).read_text()
        arguments = (directory / (name + ".arguments")).read_text()
        statements.append("SET @stmt=" + arg(sql) + "; PREPARE q FROM @stmt;")
        for path in (["$.s", "$.s[*]"] if selector == "bound" else ["$.s[*]" if selector == "array" else "$.s"]):
            for doc, value, elements in rows:
                match = elements if path.endswith("[*]") else [] if value is None else [value]
                empty = not match
                failed = len(match) > 1 and wrapper == "without"
                result = None
                if match and not failed:
                    result = ("[" + ", ".join(match) + "]" if wrapper == "unconditional" or len(match) > 1 else match[0])
                    failed = width > 0 and len(result) > width
                if empty or failed:
                    result = {"null": None, "raise": "ERROR", "containers": "[]" if empty else "{}",
                              "value": "missing" if empty else "invalid"}[policy]
                    if result is not None and width > 0 and len(result) > width:
                        result = "ERROR"
                if doc is None:
                    result = None
                statements.append(f"SELECT '#{len(cases)}'; SET @doc={arg(doc)},@path={arg(path)},@empty='missing',@invalid='invalid';")
                statements.append("EXECUTE q USING " + arguments + ";")
                cases.append((name, path, doc, result, len(statements)))
        statements.append("DEALLOCATE PREPARE q;")

    # Both engines must fail when the recursion budget cannot serialize the
    # selected value. MariaDB reports only a warning for unchecked recursion.
    depth = "cte_max_recursion_depth" if family == "MySql" else "max_recursive_iterations"
    sql = (directory / f"{family}-varchar-query-80-without-fixed-null.sql").read_text()
    statements.extend(["SET @stmt=" + arg(sql) + "; PREPARE q FROM @stmt;",
                       f"SET SESSION {depth}=2; SET @doc='{{\"s\":[[[[1]]]]}}';",
                       "EXECUTE q USING @doc;"])
    depth_line = len(statements)
    statements.extend([f"SET SESSION {depth}=DEFAULT;", "DEALLOCATE PREPARE q;"])
    run = subprocess.run([*client, "--force", "--batch", "--skip-column-names"], input="\n".join(statements),
                         env=env, text=True, capture_output=True)
    errors = [value for value in run.stderr.splitlines() if value.startswith("ERROR ")]
    depth_error = "3636" if family == "MySql" else "1242"
    depth_errors = [value for value in errors if value.startswith(f"ERROR {depth_error} ") and f"at line {depth_line}:" in value]
    assert len(depth_errors) == 1, (family, depth_line, errors[-2:])
    errors.remove(depth_errors[0])
    output = iter(run.stdout.splitlines())
    for i, (name, path, doc, expected, line) in enumerate(cases):
        assert next(output) == f"#{i}", (name, path, doc, run.stderr[:500])
        if expected == "ERROR":
            found = [value for value in errors if value.startswith("ERROR 1242 ") and f"at line {line}:" in value]
            assert len(found) == 1, (name, path, doc, errors[:2])
            errors.remove(found[0])
        else:
            value = next(output)
            actual = None if value == "NULL" else bytes.fromhex(value).decode()
            assert actual == expected, (name, path, doc, actual, expected)
    assert not errors and next(output, None) is None, (errors[:2], family)
    return len(cases) + stored_rows(client, directory, family, env)

def stored_rows(client, directory, family, env):
    # Use a physical table so the MariaDB recursive CTE's scope, a filtered
    # malformed document, and each duplicate row's own fallback are observable.
    documents = [
        (None, "$.s", "nil"), ("{}", "$.s", "missing"),
        ('{"s":{"b":2,"a":1,"b":1.20}}', "$.s", "a"),
        ('{"s":{"b":2,"a":1,"b":1.20}}', "$.s", "b"),
        ('{"s":true}', "$.s", "bool"), ('{"s":null}', "$.s", "null"),
        ('{"s":12345678901234567890123}', "$.s", "number"),
        ('{"s":[1,1.2300e-5]}', "$.s[*]", "array"),
        ('{"s":"z"}', "$.missing", "first"), ('{"s":"z"}', "$.missing", "second"),
        ("invalid", "$.s", "excluded"),
    ]
    def literal(text):
        return "NULL" if text is None else "CONVERT(0x" + text.encode().hex() + " USING utf8mb4)"

    setup = ("CREATE TEMPORARY TABLE member_source(id INT PRIMARY KEY,payload LONGTEXT,selector VARCHAR(120),fallback VARCHAR(25)); "
             "INSERT INTO member_source VALUES " + ",".join(
                 "(" + str(i) + "," + ",".join(literal(a) for a in doc) + ")" for i, doc in enumerate(documents)) + "; ")
    number = "12345678901234567890123"
    obj = '{"a": 1, "b": 1.20}'
    base = ["NULL", "missing", obj, obj, "true", "null", number, "NULL", "first", "second"]
    expected = {
        "query-serialized": base,
        "query-serialized-wrapped": ["NULL", "NULL", "["+obj+"]", "["+obj+"]", "[true]", "[null]",
                                     "["+number+"]", "[1, 0.000012300]", "NULL", "NULL"],
        "query-serialized-fixed": base[:7] + ["[1, 0.000012300]", '"z"', '"z"'],
    }
    for name in [*expected, "query-serialized-invalid", "query-serialized-fixed-invalid"]:
        stmt = (directory / f"{family}-column-chain-{name}.sql").read_text()
        sql = setup + "SET @stmt=" + literal(stmt) + "; PREPARE statement FROM @stmt; EXECUTE statement;"
        result = subprocess.run([*client,"--batch","--raw","--skip-column-names"],input=sql,
                                text=True,capture_output=True,env=env)
        if name in expected:
            assert not result.returncode and result.stdout.splitlines() == expected[name], (family, name, result)
        else:
            code = "3141" if family == "MySql" else "4038"
            assert result.returncode and ("ERROR " + code + " ") in result.stderr, (family, name, result)
    bound_doc = r'{"s":{"a":1,"\u0061":1.20,"z":12345678901234567890123}}'
    canonical = '{"a": 1.20, "z": 12345678901234567890123}'
    for name, value, want in [
        ("path", "$.s", expected["query-serialized-fixed"]),
        ("document", bound_doc, [canonical] * 8 + ["first", "second"]),
    ]:
        file = directory / f"{family}-query-row-with-{name}"
        arguments = ",".join(["@bound"] * int(file.with_suffix(".parameters").read_text()))
        sql = (setup + "SET @stmt=" + literal(file.with_suffix(".sql").read_text()) + ",@bound=" + literal(value) +
               "; PREPARE statement FROM @stmt; EXECUTE statement USING " + arguments + ";")
        run = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=sql,
                             text=True, capture_output=True, env=env)
        assert not run.returncode and run.stdout.splitlines() == want, (family, name, run)
    return sum(map(len, expected.values())) + 2 + 20
