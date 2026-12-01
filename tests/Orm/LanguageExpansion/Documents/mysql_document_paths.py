"""Replay SQL from the native emitter using the real MySQL/MariaDB text prepare protocol."""

import json
import subprocess


def verify(client, family, directory, env=None):
    mysql = family == "mysql"
    prefix = "MySql" if mysql else "MariaDb"
    limit = subprocess.run([*client, "--batch", "--skip-column-names"], input="SELECT @@max_allowed_packet",
                           text=True, capture_output=True, env=env, check=True)
    if int(limit.stdout.strip()) == 4096:
        return verify_packet(client, family, directory, env)
    executed = 0

    def execute(case, document, *, metadata=False):
        nonlocal executed
        selected = (directory / (prefix + "-path-" + case + ".sql")).read_text()
        payload = ("NULL" if document is None else
                   "CONVERT(0x" + json.dumps(document, ensure_ascii=False).encode().hex() + " USING utf8mb4)")
        if metadata:
            selected = "CREATE TEMPORARY TABLE korda_document_path_type AS " + selected + " AS extracted"
        script = ("SET NAMES utf8mb4; SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; "
                  "SET @stmt=CONVERT(0x" + selected.encode().hex() + " USING utf8mb4), @doc=" + payload +
                  "; SET @e='{\"empty\":true}', @r='[\"error\"]'; PREPARE j FROM @stmt; EXECUTE j USING " +
                  ("@e,@r,@doc" if case == "scalar-default" else "@doc") + "; DEALLOCATE PREPARE j;")
        if metadata:
            script += " SHOW COLUMNS FROM korda_document_path_type;"
        executed += 1
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=script, text=True, capture_output=True, env=env)

    for case in ("query", "conditional", "wrapped"):
        for document in (None, {}, {"n": None}, {"n": True}, {"n": "é"}, {"n": [1, 2]}, {"n": {"nested": 5}}):
            result = execute(case, document)
            assert result.returncode == 0, (case, document, result.stderr)
            text = result.stdout.rstrip("\n")
            if document is None or document == {} and case != "wrapped":
                assert text == "NULL", (case, document, text)
            else:
                expected = {} if document == {} else ([document["n"]] if case == "wrapped" else document["n"])
                value = json.loads(text)
                assert type(value) is type(expected) and value == expected, (case, document, text, expected)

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
                               ({"n": 7}, "7" if mysql else "NULL")):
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
             [("text", {"n": "é"}, "é"), ("text", {"n": True}, "true"), ("text", {"n": None}, "NULL"),
              ("text", {"n": "x" * 69000}, "x" * 69000), ("text-default", {}, "missing's"),
              ("text-default", {"n": [1]}, "bad"), ("text-default", {"n": None}, "NULL")])
    for case, doc, expected in cases:
        actual = execute(case, doc)
        assert actual.returncode == 0 and actual.stdout.rstrip("\n") == expected, (case, actual.stdout[:200], actual.stderr)

    errors = [("query-error", {}, "3665" if mysql else "4176"), ("scalar-error", {"n":{}}, "3666" if mysql else "4178")]
    if not mysql:
        errors += [("type-error", {"n": {}}, "4178"), ("missing-error", {}, "4176")]
    for case, doc, code in errors:
        actual = execute(case, doc)
        assert actual.returncode != 0 and code in actual.stderr, (case, actual.stdout, actual.stderr)

    types = {"query": "json", "scalar": "json", "text":"longtext", "unsigned": "bigint unsigned", "double": "double", "decimal": "decimal(28,4)"} if mysql else {"query": "longtext", "scalar":"longtext", "text": "longtext"}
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


def verify_packet(client, family, directory, env=None):
    """Replay the prepared source at the actual 4096-byte server limit."""
    prefix = "MySql" if family == "mysql" else "MariaDb"

    def run(sql):
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                              input=sql, text=True, capture_output=True, env=env)

    assert run("SELECT @@max_allowed_packet").stdout.strip() == "4096"
    forms = ["direct", "derived", "ctas"]
    checked = 0
    for n in (682, 683):
        for name, wrappers in (("query", 0), ("conditional", 0), ("wrapped", 1), ("composed", 2), ("nested", 3)):
            original = (directory / (prefix + "-path-" + name + ".sql")).read_text() + " AS result"
            for form in forms:
                selected = (original if form == "direct" else "SELECT result FROM (" + original + ") AS d"
                            if form == "derived" else "CREATE TEMPORARY TABLE path_check AS " + original)
                script = ("SET NAMES utf8mb4; SET SESSION sql_mode='STRICT_TRANS_TABLES,NO_BACKSLASH_ESCAPES,ONLY_FULL_GROUP_BY'; "
                          "SET @p=CONCAT('{\"n\":[', REPEAT('1000,'," + str(n-1) + "),'1000]}'); "
                          "SET @s=CONVERT(0x" + selected.encode().hex() + " USING utf8mb4); PREPARE p FROM @s; EXECUTE p USING @p;")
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
    fallback = (directory / (prefix + "-path-scalar-default.sql")).read_text()
    for n in (681, 683):
        for document in ({"n": 12}, {}, {"n": []}):
            script = ("SET @fallback=CONCAT('[',REPEAT('1000,'," + str(n-1) + "),'1000]'); "
                      "SET @doc=CONVERT(0x" + json.dumps(document).encode().hex() + " USING utf8mb4), "
                      "@s=CONVERT(0x" + fallback.encode().hex() + " USING utf8mb4); "
                      "PREPARE p FROM @s; EXECUTE p USING @fallback,@fallback,@doc;")
            actual = run(script)
            checked += 1
            if document == {"n": 12}:
                assert actual.returncode == 0 and actual.stdout.strip() == "12", (family, n, document, actual.stderr)
            elif n == 683 and family == "mysql":
                assert actual.returncode and ("1242" in actual.stderr or "1301" in actual.stderr), (family, n, document, actual.stderr)
            else:
                assert actual.returncode == 0 and json.loads(actual.stdout) == [1000] * n, (family, n, document, actual.stderr)
    print(f"{prefix} verified {checked} packet-boundary rows through direct SELECT, derived SELECT and CTAS.")
