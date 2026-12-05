"""Exercise stored selectors in their original relation through native prepared SQL."""
import json
import subprocess


def wildcard_cases():
    # Each tuple contains the JSON_VALUE text and the unconditional JSON_QUERY results.
    return [
        ("[]", "$[*]", "missing", None),
        ("[null]", "strict $[*]", None, [None]),
        ("null", "lax $[ * ]", None, [None]),
        ("null", "strict $[*]", "invalid", None),
        ("3", "$[*]", "3", [3]),
        ("3", "strict $[*]", "invalid", None),
        ('"one"', "lax $[*]", "one", ["one"]),
        ("{}", "$[*]", "invalid", [{}]),
        ("{}", "strict $[*]", "invalid", None),
        ("[3,2,1]", "$[*]", "invalid", [3, 2, 1]),
        ("[[3,2],[],[null],5]", "$[*][*]", "invalid", [3, 2, None, 5]),
        ("[[3,2],[],[null],5]", "strict $[*][*]", "invalid", None),
        ('[{"n":[2,1]},{"n":[4]}]', "strict $[*].n[*]", "invalid", [2, 1, 4]),
        ('{"a.b":[{"n":7}]}', '$."a.b"[*].n', "7", [7]),
        ('[{"n":3},{}]', "$[*].n[*]", "3", [3]),
        ('[{"n":3},{}]', "strict $[*].n[*]", "invalid", None),
        (None, "$[*]", None, None),
    ]


def item_method_cases():
    return [
        (None, "$.size()", None, None),
        ("null", "lax $.size()", "1", [1]),
        ("null", "strict $.size()", "invalid", None),
        ("[]", "strict $.SiZe( )", "0", [0]),
        ('[3,{"v":4}]', "$.size()", "2", [2]),
        ('{"size()":[3]}', '$."size()".size()', "1", [1]),
        ('"~27"', "$.size().type()", "number", ["number"]),
        ("[]", "$.type().size()", "1", [1]),
        ("[]", "strict $.size().size()", "invalid", None),
        ("[]", "$[*].size()", "missing", None),
        ('[[],[1,2],{},null]', "$[*].size()", "invalid", [0, 2, 1, 1]),
        ('[[],[1,2],{},null]', "strict $[*].size()", "invalid", None),
        ("null", "$.type()", "null", ["null"]),
        (None, "$.type()", None, None),
        ("12345678901234567890123", "$.TyPe()", "number", ["number"]),
        ('"~123"', "$.type()", "string", ["string"]),
        ('"ordinary"', "$.type()", "string", ["string"]),
        (json.dumps({"padding": "x" * 5150, "v": "ordinary"}), "$.v.type()", "string", ["string"]),
        ('"7~"', "$.type()", "string", ["string"]),
        ("true", "$.type()", "boolean", ["boolean"]),
        ("[]", "lax $.type()", "array", ["array"]),
        ("{}", "strict $.type()", "object", ["object"]),
        ('{"type()":3}', '$."type()"', "3", [3]),
        ('{"type()":[2]}', '$."type()".type()', "array", ["array"]),
        ("[]", "$.type().type()", "string", ["string"]),
        ('{"v":[1]}', "$.v.type( )", "array", ["array"]),
        ('{"v":true}', "$.v. TYPE ()", "boolean", ["boolean"]),
        ('{}', "$.v.type()", "missing", None),
        ('{}', "strict $.v.type()", "invalid", None),
        ('[3,null,[],{},true,"~3"]', "strict $[*].type()", "invalid",
         ["number", "null", "array", "object", "boolean", "string"]),
    ]


def relative_index_cases():
    return [
        ("[]", "$[last]", "missing", None),
        ("[]", "strict $[last]", "invalid", None),
        ("[null]", "$[last]", None, [None]),
        ("[1,2,3]", "$[last]", "3", [3]),
        ("[1,2,3]", "strict $[last-1]", "2", [2]),
        ("[1,2,3]", "$[ LAST\t-\n2 ]", "1", [1]),
        ("[1,2,3]", "$[LaSt-2147483647]", "missing", None),
        ("[1,2,3]", "strict $[last - 3]", "invalid", None),
        ("3", "lax $[last-0]", "3", [3]),
        ("3", "$[last-1]", "missing", None),
        ("3", "strict $[last]", "invalid", None),
        ("null", "$[last]", None, [None]),
        ('{"a.b":[{"x":1},{"x":3}]}', '$."a.b"[last].x', "3", [3]),
        ("[[1,2],[],[3,4]]", "$[*][last]", "invalid", [2, 4]),
        ("[[1,2],[],[3,4]]", "strict $[*][last-1]", "invalid", None),
        ("[[1,2],[]]", "$[last].size()", "0", [0]),
        ("[[1,2],[]]", "$[last-1].size()", "2", [2]),
        ("[3]", "strict $[last].size()", "invalid", None),
        ('["x",{}]', "$[last].type()", "object", ["object"]),
        ('{"last":[null,true]}', '$."last"[last].type()', "boolean", ["boolean"]),
        ("[2,1,3]", "$.size()[last]", "3", [3]),
        ("[[],[2,3],[]]", "$[*].size()[last]", "invalid", [0, 2, 0]),
        ("[[1,3],null,[]]", "strict $[*][last].type()", "invalid", None),
        (None, "$[last]", None, None),
    ]


def changing_range_cases():
    return [
        ("[]", "$[0 to last]", "missing", None),
        ("[]", "strict $[0 to last]", "invalid", None),
        ("[null]", "strict $[last to last]", None, [None]),
        ("[3,2,1]", "$[last - 1 to last]", "invalid", [2, 1]),
        ("[3,2,1]", "$[LAST\t-\n1 To\r last-1]", "2", [2]),
        ("[3,2,1]", "$[last-2147483647 to 0]", "3", [3]),
        ("[3,2,1]", "$[1 to 2147483647]", "invalid", [2, 1]),
        ("[3,2,1]", "$[-2 to +0]", "3", [3]),
        ("[3,2,1]", "$[0 to+1]", "invalid", [3, 2]),
        ("[3,2,1]", "$[last to- 0]", "missing", None),
        ("[3,2,1]", "$[2 to 0]", "missing", None),
        ("[3,2,1]", "strict $[2 to 0]", "invalid", None),
        ("[3,2,1]", "strict $[-1 to 0]", "invalid", None),
        ("[3,2,1]", "strict $[0 to 3]", "invalid", None),
        ("3", "$[0 to 2]", "3", [3]),
        ("3", "strict $[0 to 0]", "invalid", None),
        ("null", "$[last to last]", None, [None]),
        ('{"a.b":[{"x":3},{"x":2}]}', '$."a.b"[0 to last].x', "invalid", [3, 2]),
        ("[[3,2],[],[1]]", "$[*][0 to last]", "invalid", [3, 2, 1]),
        ("[[3,2],[],[1]]", "strict $[*][0 to last]", "invalid", None),
        (None, "strict $[0 to last]", None, None),
    ]


def changing_list_cases():
    return [
        ("[]", "$[1,0,1]", "missing", None),
        ("[]", "strict $[0,2147483647]", "invalid", None),
        ("[null]", "$[0,0].type()", "invalid", ['null', 'null']),
        ("[3,2,1]", "$[1,0,1]", "invalid", [2, 3, 2]),
        ("[3,2,1]", "$[0 to 1,1 to last]", "invalid", [3, 2, 2, 1]),
        ("[3,2,1]", "strict $[0,2147483647]", "invalid", None),
        ("[3,2,1]", "$[0,2147483647]", "3", [3]),
        ("[3,2,1]", "$[last,last-1,0]", "invalid", [1, 2, 3]),
        ("[3,2,1]", "$[last,2 to 0]", "1", [1]),
        ("[3,2,1]", "strict $[last,2 to 0]", "invalid", None),
        ("3", "$[-1,0,0]", "invalid", [3, 3]),
        ("null", "strict $[-1,0,0]", "invalid", None),
        ("[null]", "$[0 to last,1]", None, [None]),
        ("[[1,2],[],[3,4]]", "$[*][1,0]", "invalid", [2, 1, 4, 3]),
        ("[[1,2],[],[3,4]]", "strict $[*][1,0]", "invalid", None),
        ("{\"a\":[{\"v\":1},{\"v\":3},{\"v\":2}]}", "$.a[2,0].v", "invalid", [2, 1]),
        (None, "strict $[0,1]", None, None),
    ]


def verify_postgres(psql, env=None):
    from mysql_document_paths import verify_boolean_postgres
    verify_boolean_postgres(psql, env)
    def text(value):
        if value is None:
            return "NULL"
        return "convert_from(decode('" + value.encode().hex() + "','hex'),'UTF8')"

    cases = wildcard_cases() + item_method_cases() + relative_index_cases() + changing_range_cases() + changing_list_cases()
    # PostgreSQL 18.0 can reuse the previous ON ERROR result for the next row's SQL NULL.
    # Execute each reference expression independently in one psql session.
    expression = ("SELECT JSON_BUILD_ARRAY(JSON_VALUE(d,p RETURNING text DEFAULT 'missing' ON EMPTY DEFAULT 'invalid' ON ERROR),"
                  "JSON_QUERY(d,p WITH UNCONDITIONAL ARRAY WRAPPER NULL ON EMPTY NULL ON ERROR))")
    query = ";".join(f"{expression} FROM (VALUES ({text(doc)}::json,{text(path)}::jsonpath)) AS inputs(d,p)"
                     for doc, path, _, _ in cases)
    result = subprocess.run([*psql, "-XqAt", "-v", "ON_ERROR_STOP=1"], input=query + ";",
                            text=True, capture_output=True, check=True, env=env)
    assert [json.loads(row) for row in result.stdout.splitlines()] == [[scalar, wrapped] for _, _, scalar, wrapped in cases]


def verify(client, family, directory, env):
    mysql = family == "mysql"
    prefix = "MySql" if mysql else "MariaDb"
    execute = [*client, "--batch", "--raw", "--skip-column-names"]
    source = '{"items":[[{"v":"first"},{"v":"second"}],{"v":4}],"Name":"upper","name":"old","name":"new","z":null}'
    # Identical documents with different selectors, identical selectors with different
    # documents, and duplicate complete pairs must remain independent outer rows.
    cases = [
        (source, "$.items[0].v", "invalid", ["first", "second"]),
        (source, "strict $.items[0].v", "invalid", None),
        (source, "lax $.items[1].v", "4", [4]),
        (source, "$.items[1].v[0]", "4", [4]),
        (source, "$.items[1].v[3]", "missing", None),
        (source, "strict $.items[1].v[0]", "invalid", None),
        (source, "$.name", "new", ["new"]),
        (source, "$.Name", "upper", ["upper"]),
        (source, "$.z", None, [None]),
        (source, "$.absent", "missing", None),
        ("{}", "$.items[0].v", "missing", None),
        ("{}", "strict $.items[0].v", "invalid", None),
        ("null", "$", None, [None]),
        (None, "$.items[0].v", None, None),
        ('{"items":[[{"v":"changed"}]]}', "$.items[0].v", "changed", ["changed"]),
        (source, "$.items[0].v", "invalid", ["first", "second"]),
        (source, None, None, None),
        ('{"_9":[42]}', "\tStRiCt$._9[0]\n", "42", [42]),
        (source, "$[2147483647]", "missing", None),
    ]
    markers = ['a.b', 'a[0]', 'quote"', 'slash\\', '', 'λ', 'ключ', '😀', '\n', 'é', 'é', 'with space']
    values = {label: i + 1 for i, label in enumerate(markers)}
    spelling = json.dumps(values, ensure_ascii=False)
    for label in markers:
        for token in {json.dumps(label, ensure_ascii=False), json.dumps(label, ensure_ascii=True)}:
            cases.append((spelling, '$.' + token, str(values[label]), [values[label]]))
    cases += [
        (spelling, "$.λ", str(values["λ"]), [values["λ"]]),
        (r'{"λ":"first","\u03bb":"last"}', r'$."\u03bb"', "last", ["last"]),
        (r'{"a.b":[{"q\"r":{"🚀":7}}]}', r'strict $."a.b"[0]."q\"r".🚀', "7", [7]),
    ]
    cases.extend(wildcard_cases())
    cases.extend(item_method_cases())
    cases.extend(relative_index_cases())
    cases.extend(changing_range_cases())
    cases.extend(changing_list_cases())
    invalid = ["$.items[**]", "$.x ? (@.n)", "$.name()", '$."unfinished', '$."x"junk', "$.n\0tail",
               "$[000]", "$[2147483648]", "$.a\nBAD", "X\n$.a", r'$."\u0000"', r'$."\ud800"',
               r'$."\udc00"', r'$."\ud800\u0041"', r'$."bad\x"', "$[last+1]", "$[last--1]", "$[last-01]", "$[last-2147483648]", "$[last to last,,0]", "$[0,]", "$[,1]", "$[1,01]", "$[*,0]", "$[0 to]", "$[last to last+1]", "$[0too1]", "$[1to-2]", "$[0 to2]"]
    def literal(value):
        return "NULL" if value is None else "CONVERT(0x" + value.encode().hex() + " USING utf8mb4)"

    rows = [f"({i},{literal(doc)},{literal(path)})" for i, (doc, path, _, _) in enumerate(cases)]
    rows.extend(f"({i + len(cases)},NULL,{literal(path)})" for i, path in enumerate(invalid))
    setup = ("SET NAMES utf8mb4; CREATE TEMPORARY TABLE member_source(id INT PRIMARY KEY,payload JSON,selector TEXT); "
             "INSERT INTO member_source VALUES " + ",".join(rows) + "; ")
    def prepared(sql):
        return "SET @sql=" + literal(sql) + "; PREPARE p FROM @sql; EXECUTE p;"
    def run(statement):
        return subprocess.run(execute, input=setup + statement, capture_output=True, text=True, env=env)
    executed = 0
    for shape in ("value", "wrapped"):
        query = (directory / f"{prefix}-column-chain-row-path-{shape}.sql").read_text()
        order = query.rindex(" ORDER BY ")
        def selected(test):
            return query[:order] + " WHERE " + test + query[order:]
        for mode in ("", "SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY';"):
            result = run(mode + prepared(selected("id<" + str(len(cases)))))
            assert result.returncode == 0, (prefix, shape, mode, result.stderr)
            rows = [None if line == "NULL" else json.loads(line) if shape == "wrapped" else line
                    for line in result.stdout.splitlines()]
            assert rows == [c[3 if shape == "wrapped" else 2] for c in cases], (prefix, shape, mode, rows)
            executed += len(cases)
        for i, path in enumerate(invalid, len(cases)):
            result = run(prepared(selected("id=" + str(i))))
            assert result.returncode and ("3665" if mysql else "4176") in result.stderr and "KORDA_JSON_COLUMN_PATH" in result.stderr, (prefix, shape, path, result)
            executed += 1
        limit = "cte_max_recursion_depth" if mysql else "max_recursive_iterations"
        result = run("SET SESSION " + limit + "=1;" + prepared(selected("id=0")))
        assert result.returncode and "1242" in result.stderr, (prefix, shape, result)
        executed += 1
        punctuated = json.dumps({"a.b[0].[4]": 7}, separators=(",", ":"))
        selection = prepared(selected("id=401"))
        result = run("SET SESSION " + limit + "=2; INSERT INTO member_source VALUES (401," +
                     literal(punctuated) + "," + literal('$."a.b[0].[4]"') + "); " + selection)
        assert result.returncode == 0 and result.stdout.strip() == ("[7]" if shape == "wrapped" else "7"), (prefix, shape, result)
        executed += 1
        # MariaDB must re-read the named table within the statement. Invalid text
        # from a filtered-out row cannot fail a different valid row's selection.
        # A selected malformed document still produces the engine's original error.
        damaged = ("CREATE TEMPORARY TABLE member_source(id INT,payload LONGTEXT,selector TEXT); "
                   """INSERT INTO member_source VALUES (1,'{"n":7}','$.n'),(2,'invalid','$.n'),"""
                   """(3,'invalid','$.n[**]'),(4,'invalid',NULL); """)
        for key in (1, 2, 3, 4):
            result = subprocess.run(execute, input=damaged + prepared(selected("id=" + str(key))),
                                    capture_output=True, text=True, env=env)
            if key == 1:
                assert result.returncode == 0 and result.stdout.strip() == ("[7]" if shape == "wrapped" else "7"), result
            elif key == 2:
                error = "3141 (22032)" if mysql else "4038 (HY000)"
                assert result.returncode and error in result.stderr, (prefix, shape, result)
            elif key == 3:
                error = "3665 (22035)" if mysql else "4176 (HY000)"
                assert result.returncode and error in result.stderr and "KORDA_JSON_COLUMN_PATH" in result.stderr, result
            else:
                assert result.returncode == 0 and result.stdout.strip() == "NULL", result
            executed += 1
        if not mysql and shape == "wrapped":
            many = json.dumps([{"n": i} for i in range(2051)], separators=(",", ":"))
            for selector, ordered in (("$.n", range(2051)), ("$[*].n", range(2051)), ("$[1 to last-1].n", range(1, 2050)),
                                      ("$[256,1,32,0,256,255].n", [256, 1, 32, 0, 256, 255])):
                result = run("SET SESSION group_concat_max_len=4, max_recursive_iterations=3; " +
                             "INSERT INTO member_source VALUES (400," + literal(many) + "," + literal(selector) + "); " +
                             prepared(selected("id=400")))
                assert result.returncode == 0 and json.loads(result.stdout) == list(ordered), (prefix, selector, result)
                executed += 1
    # Recursive list ordinals can share a longer prefix than MariaDB uses
    # for sorting a BLOB. Distinct final branches must keep their input order.
    deep = "$" + "[9,0]" * 310
    ordinal_cases = [
        ('{"n":[3,1,2]}', deep + ".n[*]", "wrapped", [3, 1, 2]),
        ('{"n":[3,1,2]}', deep + "[0,0].n[*]", "wrapped", [3, 1, 2, 3, 1, 2]),
        ("[1]", "$[" + ",".join(["0"] * 2047) + "]", "value", "invalid"),
    ]
    for doc, path, shape, expected in ordinal_cases:
        for stored in (False, True):
            suffix = "-column-chain-row-path-" if stored else "-path-bound-"
            sql = (directory / (prefix + suffix + shape + ".sql")).read_text()
            script = ("SET SESSION max_sort_length=4,sql_mode='STRICT_TRANS_TABLES'; SET @doc=" + literal(doc) +
                      ",@path=" + literal(path) + ";")
            if stored:
                script += ("CREATE TEMPORARY TABLE member_source(id INT,payload JSON,selector TEXT); "
                           "INSERT INTO member_source VALUES (1,@doc,@path);")
            script += "SET @query=" + literal(sql) + "; PREPARE p FROM @query; "
            script += "EXECUTE p;" if stored else "EXECUTE p USING @doc,@path;"
            result = subprocess.run(execute, input=script, capture_output=True, text=True, env=env)
            assert result.returncode == 0, (prefix, shape, stored, result.stderr)
            observed = json.loads(result.stdout) if shape == "wrapped" else result.stdout.strip()
            assert observed == expected, (prefix, shape, stored, observed, expected)
            executed += 1
    for capture_path in (False, True):
        shape = "path" if capture_path else "document"
        query = (directory / f"{prefix}-row-with-{shape}.sql").read_text()
        order = query.rindex(" ORDER BY ")
        query = query[:order] + " WHERE id IN (6,7,10)" + query[order:]
        # Bind the same captured handle to all physical occurrences in statement order.
        bind = "SET @sql=" + literal(query) + "; PREPARE p FROM @sql;"
        using = " EXECUTE p USING " + ",".join("@input" for _ in range(int((directory / f"{prefix}-row-with-{shape}.parameters").read_text()))) + ";"
        inputs = [("$.Name", ["upper", "upper", "missing"]), ("$.name", ["new", "new", "missing"]),
                  ("$.items[*].v", ["invalid", "invalid", "missing"])] if capture_path else [
            ('{"Name":"A","name":"B","items":[{"v":7}]}', ["B", "A", "7"]),
            ('{"Name":"C","name":"D"}', ["D", "C", "missing"]), (None, ["NULL"] * 3)]
        for value, expected in inputs:
            bind += "SET @input=" + literal(value) + ";" + using
        result = run(bind)
        assert result.returncode == 0 and result.stdout.splitlines() == [
            line for _, expected in inputs for line in expected], (prefix, shape, result)
        executed += len(inputs) * 3
    return executed
