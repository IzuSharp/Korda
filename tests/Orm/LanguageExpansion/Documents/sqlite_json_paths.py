"""Execute the SQL/JSON path options emitted by the Native AOT document consumer."""
import json
import sqlite3


def bound_path_view(sql, path):
    # The template's one selector occupies this projection. Other '?' characters
    # belong to SQLite GLOB patterns or to the serialized document.
    slot = "? AS bound_path"
    assert sql.count(slot) == 1
    return sql.replace(slot, "'" + path.replace("'", "''") + "' AS bound_path")


def verify(db, directory):
    # SQLite converts a bound IEEE NaN into SQL NULL. An unrestricted floating
    # JSON_VALUE target cannot preserve the two results in a REAL projection.
    assert db.execute("SELECT typeof(?1), ?1 IS NULL", (float("nan"),)).fetchone() == ("null", 1)
    calls = []
    for name in ("doc", "empty", "error", "first", "next", "inner"):
        def tick(value, label=name):
            calls.append(label)
            if label in ("empty", "error") and value == "raise in selected fallback":
                raise ValueError("The selected SQL function raised")
            return value
        db.create_function("tick_" + name, 1, tick)

    def sql(case):
        return (directory / ("sqlite-path-" + case + ".sql")).read_text()

    def check(case, params, wanted, expected_calls=("doc",)):
        calls.clear()
        value = db.execute(sql(case), params).fetchone()[0]
        assert value == wanted and (value is None or type(value) is type(wanted)), (case, params, value, wanted)
        assert calls == list(expected_calls), (case, params, calls, expected_calls)

    try:
        db.execute((directory / "sqlite-constructor-on-empty.sql").read_text()).fetchone()
    except sqlite3.OperationalError as error:
        assert "malformed JSON" in str(error), error
    else:
        raise AssertionError("A missing member of a fixed constructor must select ERROR ON EMPTY.")

    for receiver in ("value", "query"):
        for state in ("present", "missing", "error"):
            for policy in ("null-empty", "error-empty", "null-error", "error-error"):
                name = f"independent-constructor-{receiver}-{state}-{policy}"
                if (state,policy) in (("missing","error-empty"),("error","error-error")):
                    try:
                        db.execute(sql(name)).fetchone()
                    except sqlite3.OperationalError as error:
                        assert "malformed JSON" in str(error), (name,error)
                    else:
                        raise AssertionError(name)
                else:
                    check(name, (), "7" if state == "present" else None, ())
    for receiver in ("value", "query"):
        for policy, selecting in (("empty", "{}"), ("error", "invalid")):
            case = "getter-" + receiver + "-" + policy
            check(case, (selecting, '{"fallback":7}'), "7", ("doc", "empty"))
            check(case, (selecting, '{"fallback":null}'), "null", ("doc", "empty"))
            check(case, (selecting, '{}'), None, ("doc", "empty"))
            check(case, (None, "invalid"), None)
            check(case, ('{"n":5}', "invalid"), "5")
            calls.clear()
            try:
                db.execute(sql(case), (selecting, "invalid")).fetchone()
            except sqlite3.OperationalError as error:
                assert "malformed JSON" in str(error) and calls == ["doc", "empty"], (case, error, calls)
            else:
                raise AssertionError("A selected malformed JSON getter must fail: " + case)
    db.executescript("CREATE TABLE policy_groups(n INTEGER); INSERT INTO policy_groups VALUES(7),(9)")
    check("independent-array-query", (), "7", ())
    check("independent-ordered-array-query", (), "9", ())
    observed = []
    def group_value(item):
        observed.append(item)
        return item
    db.create_function("tick_group", 1, group_value)
    assert db.execute(sql("independent-grouped-array") + " FROM policy_groups").fetchall() == [("7",)]
    assert observed == [7, 9], observed
    observed.clear()
    assert db.execute(sql("independent-grouped-array") + " FROM policy_groups WHERE 0").fetchall() == [(None,)]
    assert not observed
    # Moving a window or an independent aggregate into this barrier would
    # calculate it over one row and change the outer result or cardinality.
    for expr, direct, moved in (
        ("json_group_array(n) OVER ()", ["[7,9]", "[7,9]"], ["[7]", "[9]"]),
        ("json_group_array(7)", ["[7,7]"], ["[7]", "[7]"]),
    ):
        assert [r[0] for r in db.execute("SELECT " + expr + " FROM policy_groups")] == direct
        assert [r[0] for r in db.execute("SELECT (SELECT d FROM (SELECT " + expr +
                                         " AS d LIMIT 1 OFFSET 0)) FROM policy_groups")] == moved
    check("independent-getter-input", ('{"nested":{"n":7}}',), "7", ())
    for document, integer, token, with_default in (
        ('{"n":7}', 7, "7", 7), ('{}', None, None, 13), ('{"n":null}', None, "null", None),
        ('{"n":[1,2]}', None, "[1,2]", -7), (None, None, None, None),
    ):
        check("required-int64", (document,), integer, ())
        check("required-json", (document,), token, ())
        check("required-int64-default", (document,), with_default, ())
    check("constructor-observed", ("7",), "7")
    for number in (0, 1, -1, 9007199254740993, -(2**63), 2**63-1, None):
        # A REAL fallback of 0 or 1 must remain distinct from the null/error markers.
        for fallback in (None, 0.0, -0.0, 1.0, -0.25, 1.0000000000000002, float("-inf"), float("inf")):
            result = float(number) if number is not None else None
            check("independent-float-value", (number, fallback), result, ())
            check("independent-float-query", (number, fallback), result if number is not None else fallback, ())
            check("independent-float-wrapped", (number, fallback), fallback, ())
            check("independent-float-absent", (fallback,), fallback, ())
    for receiver in ("value", "query"):
        for width in ("float32", "float64"):
            for method, expected in (("abs", 2.5), ("floor", -3.0), ("ceiling", -2.0), ("size", 1.0),
                                     ("integer", -3.0), ("bigint", -3.0)):
                case = f"independent-numeric-item-{receiver}-{method}-{width}"
                check(case, ('{"v":-2.5}', -17.0), expected, ())
                check(case, ('{"v":"NaN"}', -17.0), 1.0 if method == "size" else -17.0, ())
                check(case, ("{}", -17.0), None, ())
    check("independent-float-literal", (), 0.5, ())

    # Compare actual returned bits at finite rounding boundaries, including a
    # sticky digit beyond the longest possible binary64 midpoint.
    import struct
    halfway = "1.00000000000000011102230246251565404236316680908203125"
    for word, expected in [
        ("9.75527957177886534878744040434e23", "44e9d26f3fb094fd"),
        ("-2.622081572949530126873054674e-297", "825b6ff51a7c8243"),
        (halfway, "3ff0000000000000"), (halfway + "0"*800 + "1", "3ff0000000000001"),
        ("4.9406564584124654e-324", "0000000000000001"),
        ("-1.7976931348623157e308", "ffefffffffffffff"),
        (" \n-3.5\t ", "c00c000000000000"), ("-0.0e-7", "0000000000000000"),
    ]:
        value = struct.unpack(">d", bytes.fromhex(expected))[0]
        check("float-stored", ('{"n":'+word+'}', -19.5), value)
        check("independent-float-root", (word, -19.5), value, ())
        check("float-stored-wrapped", ('{"n":'+word+'}', -19.5), -19.5)
    for word in ('1e309', '1e-324', '"NaN"', '"12"', 'null', '[]', '{}'):
        check("float-stored", ('{"n":'+word+'}', -19.5), -19.5)
    check("float-stored", ('{}', -19.5), None)
    check("float-stored", (None, -19.5), None)

    single_half = "1.000000059604644775390625"
    for word, bits in [(single_half, "3f800000"), (single_half+"0"*64+"1", "3f800001"),
                       ("4611686293305294849", "5e800001"), ("-1.401298464324817e-45", "80000001"),
                       ("3.40282346638528859811704183484516925440e38", "7f7fffff"), ("-0", "00000000")]:
        want = struct.unpack(">f", bytes.fromhex(bits))[0]
        check("float-single-stored", ('{"n":'+word+'}', -19.5), want)
        check("independent-float-single-root", (word, -19.5), want, ())
    for integer, bits in [(4611686293305294849, "5e800001"), (16777217, "4b800000"), (-(2**63), "df000000")]:
        check("independent-single-constructed", (integer, -19.5), struct.unpack(">f", bytes.fromhex(bits))[0], ())
    check("independent-single-constructed", (None, -19.5), None, ())
    check("independent-single-missing", (float("inf"),), float("inf"), ())

    for word in ('3.4028236e38', '1e-46', '"NaN"', 'true'):
        check("float-single-stored", ('{"n":'+word+'}', -19.5), -19.5)

    for shape in ("index", "last", "query-index", "query-last"):
        for raw, expected in ((None, None), ("2024-02-29T23:59:59.999999", "2024-03-01T00:00:00.000000"),
                              ("2024-01-01T01:02:03.123499", "2024-01-01T01:02:03.123000"),
                              ("1999-12-31T23:59:59.999499", "1999-12-31T23:59:59.999000"),
                              ("1999-12-31T23:59:59.999500", "1999-12-31T23:59:59.999000"),
                              ("1999-12-31T23:59:59.999501", "2000-01-01T00:00:00.000000"),
                              ("2000-01-01T00:00:00.000500", "2000-01-01T00:00:00.001000")):
            check("temporal-" + shape, (raw,), expected, ())

    for precision in range(7):
        fraction = "5" + "0" * 5 if precision else "000000"
        for year, rounded in (("1999", "00"), ("2000", "01" if precision else "00")):
            raw = f"{year}-01-02T00:00:00.{fraction}Z"
            check(f"utc-widen-{precision}", (raw,), raw, ())
            check(f"utc-round-{precision}", (raw,), f"{year}-01-02T00:00:{rounded}.000000Z", ())
        for raw, expected in utc_midpoints(precision):
            for receiver in ("value", "query"):
                case = f"utc-{receiver}-{precision}"
                check(case, (raw, "2024-02-29T23:59:59.000000Z"), expected, ())
                check(case, (None, expected), expected, ())
                check(case, (None, None), None, ())

    for path, document, value, wrapped in (
        ("$.items[0]", '{"items":["abc"]}', "abc", '"abc"'),
        ("$", 'null', None, 'null'),
        ("$.items[0]", '{"items":9}', "9", "9"),
        ("$.items[1]", '{"items":9}', "empty", None),
        ("STRict\t$.items[0]", '{"items":9}', "error", None),
        ("lax $.items[0].v", '[{"items":[{"v":3}]},{"items":{"v":7}}]', "error", '[3,7]'),
        ("strict $.items[0].v", '{"items":[{}]}', "error", None),
        ("$.items[0]", '{"items":[1],"i\\u0074ems":[9007199254740993123456789]}',
         "9007199254740993123456789", "9007199254740993123456789"),
        ("$[0].n", '[{"n":null}]', None, "null"),
        ("$[2147483647]", '[]', "empty", None),
        ("$.n", '[[],{}]', "empty", None),
        ("$.n", None, None, None),
    ):
        check("parameter-value", (document, path), value)
        check("parameter-query", (document, path), wrapped)

    check("word-fallbacks", ('{}', "  empty ", "xx!"), "empty", ("doc", "empty"))
    check("word-fallbacks", ('{"n":[]}', "  empty ", "xx!"), "!", ("doc", "error"))
    check("word-fallbacks", ('{"n":"actual"}', "  empty ", "xx!"), "actual")
    check("word-fallbacks", ('{"n":null}', "  empty ", "xx!"), None)
    for document, left, right, expected, visited in (
        ('{}', "é😀a", "other", "😀a", ("doc", "empty")),
        ('{}', None, "other", None, ("doc", "empty")),
        ('invalid', "other", "é😀a", "😀", ("doc", "error")),
        ('{"n":[]}', "other", "", "", ("doc", "error")),
        ('{"n":"actual"}', "unused", "unused", "actual", ("doc",)),
        ('{"n":null}', "unused", "unused", None, ("doc",)),
        (None, "unused", "unused", None, ("doc",)),
    ):
        check("slice-fallbacks", (document, left, right), expected, visited)
    failing_word = "raise in selected fallback"
    check("slice-fallbacks", ('{"n":"actual"}', failing_word, failing_word), "actual")
    for document, label in (('{}', 'empty'), ('invalid', 'error')):
        calls.clear()
        try:
            db.execute(sql("slice-fallbacks"), (document, failing_word, failing_word)).fetchone()
        except sqlite3.OperationalError as error:
            assert "user-defined function raised exception" in str(error) and calls == ["doc", label], (error, calls)
        else:
            raise AssertionError((document, "expected the selected SQL function to raise"))
    check("length-fallbacks", ('{}', "é😀", None), 2, ("doc", "empty"))
    check("length-fallbacks", ('{}', "", None), 0, ("doc", "empty"))
    check("length-fallbacks", ('{"n":[]}', "é😀", None), None, ("doc", "error"))
    check("length-fallbacks", ('{"n":17}', "é😀", None), 17)
    check("composed-case", ('{}', 1, "left", "right", "bad"), "left", ("doc", "first"))
    check("composed-case", ('{}', 0, "left", "right", "bad"), "right", ("doc", "next"))
    check("composed-case", ('{"n":"present"}', 0, "left", "right", "bad"), "present")
    check("composed-case", ('invalid', 0, "left", "right", "bad"), "bad", ("doc", "error"))
    check("composed-coalesce", ('{}', "left", "right"), "left", ("doc", "first"))
    check("composed-coalesce", ('{}', None, "right"), "right", ("doc", "first", "next"))
    check("composed-coalesce", ('{"n":null}', None, "right"), None)
    check("nested-volatile", ('{"n":"outer"}',), "outer", ("inner", "doc"))

    for case in ("boolean", "boolean-sequence"):
        sequence = case.endswith("sequence")

        def document(token):
            return '{"n":' + ('[' + token + ']' if sequence else token) + '}'

        for token, value in (("true", 1), ("false", 0), ("1", 1), ("-0", 0), ("1e0", 1), ("0.01e2", 1),
                             ("0.0e99", 0), ('"  TRue\\t"', 1), ('"of"', 0), ('"Y"', 1), ('"N"', 0), ("null", None)):
            check(case + "-defaults", (document(token), 1, 0), value)
        for token in ("2", "-1", "1.0e0", "10e-1", "0e-99", "0.9999999999999999999",
                      "9007199254740993", "9e999", '"o"', '"1.0"', '"TRUE\\u0000"',
                      '""', "[]", "{}"):
            check(case + "-defaults", (document(token), 0, 1), 1, ("doc", "error"))
        for fallback in (0, 1, None):
            check(case + "-defaults", ('{}', fallback, 1), fallback, ("doc", "empty"))
            check(case + "-defaults", ('broken', 1, fallback), fallback, ("doc", "error"))
        check(case + "-defaults", (None, 1, 1), None)
        if sequence:
            check(case + "-defaults", ('{"n":[]}', 0, 1), 0, ("doc", "empty"))
            check(case + "-defaults", ('{"n":[false,true]}', 0, 1), 1, ("doc", "error"))
            check(case + "-defaults", ('{"n":true}', 0, 0), 1)
        for label, value in (("-error-empty", '{}'), ("-error-error", document('"bad"'))):
            calls.clear()
            try:
                db.execute(sql(case + label), (value,)).fetchone()
            except sqlite3.OperationalError as error:
                assert str(error) == "malformed JSON" and calls == ["doc"], (case, error, calls)
            else:
                raise AssertionError((case, label, value))
        check(case + "-error-empty", (document('"bad"'),), None)
        check(case + "-error-error", ('{}',), None)

    uuid = "12345678-90ab-cdef-abcd-ef1234567890"
    compact = uuid.replace("-", "")
    for sequence in (False, True):
        case = "uuid-sequence" if sequence else "uuid"

        def document(token):
            return '{"n":' + ('[' + token + ']' if sequence else token) + '}'

        for value in (uuid, compact, "{" + compact.upper() + "}", "-".join(compact[i:i+4] for i in range(0, 32, 4))):
            check(case + "-defaults", (document(json.dumps(value)), None, None), uuid)
        for value in (compact[:-1], compact + "-", compact[:3] + "-" + compact[3:], " " + compact, compact + "\0", "g" * 32):
            check(case + "-defaults", (document(json.dumps(value)), None, uuid), uuid, ("doc", "error"))
        check(case + "-defaults", (document("null"), uuid, uuid), None)
        check(case + "-defaults", ("{}", uuid, None), uuid, ("doc", "empty"))
        check(case + "-defaults", (document("false"), uuid, None), None, ("doc", "error"))
        if sequence:
            check(case + "-defaults", ('{"n":[]}', uuid, None), uuid, ("doc", "empty"))
            check(case + "-defaults", ('{"n":[null,null]}', None, uuid), uuid, ("doc", "error"))

        # A 32-digit integral JSON number is valid UUID input even near a binary-float
        # rounding boundary. JSON_QUERY serializes quoted UUID strings with their quotes.
        numeric = (("12345678901234567890123456789012", "12345678-9012-3456-7890-123456789012"),
                   ("1.23e31", "12300000-0000-0000-0000-000000000000"),
                   ("0.001e34", "10000000-0000-0000-0000-000000000000"),
                   ("90071992547409939999999999999999", "90071992-5474-0993-9999-999999999999"))
        for token, expected in numeric:
            check(case + "-defaults", (document(token), uuid, None), expected)
            for wrapper in ("plain", "conditional"):
                check("query-" + case + "-" + wrapper, (document(token), uuid, None), expected)
            check("query-" + case + "-unconditional", (document(token), uuid, None), None, ("doc", "error"))
        for token in ("-1e31", "1e32", "10000000000000000000000000000000.0", "0e2500"):
            check(case + "-defaults", (document(token), None, uuid), uuid, ("doc", "error"))
        for wrapper in ("plain", "conditional", "unconditional"):
            q = "query-" + case + "-" + wrapper
            check(q, (document(json.dumps(uuid)), uuid, None), None, ("doc", "error"))
            check(q, (document("null"), None, uuid), uuid, ("doc", "error"))
            check(q, ('{}', uuid, None), uuid, ("doc", "empty"))
            check(q, (None, uuid, uuid), None)
            if sequence:
                check(q, ('{"n":[]}', uuid, None), uuid, ("doc", "empty"))
                check(q, ('{"n":[0,1]}', None, uuid), uuid, ("doc", "error"))

    integer_types = (("int8", -128, 127), ("uint8", 0, 255), ("uint16", 0, 65535), ("uint32", 0, 4294967295),
                     ("int16", -32768, 32767), ("int32", -(2**31), 2**31-1), ("int64", -(2**63), 2**63-1))
    for kind, lower, upper in integer_types:
        for sequence in (False, True):
            case = kind + ("-sequence" if sequence else "")

            def document(token):
                return '{"n":' + ('[' + token + ']' if sequence else token) + '}'

            for token, value in ((str(lower), lower), (str(upper), upper), (json.dumps(hex(lower)), lower),
                                 (json.dumps(bin(upper)), upper), ('"0O_17"', 15), ('" +0X_fF "', 255),
                                 ('"01_02"', 102), ("0.01e2", 1), ("10.0e1", 100), ("0e999", 0), ("null", None)):
                if value is None or lower <= value <= upper:
                    check(case + "-defaults", (document(token), 2, 3), value)
                else:
                    check(case + "-defaults", (document(token), 2, 3), 3, ("doc", "error"))
            for token in (str(lower - 1), str(upper + 1), json.dumps(hex(upper + 1)), "0e-1", "10e-1", "true",
                          "false", "9e999", "[]", "{}", '"1__0"', '"1_"', '"_1"', '"0b_2"', '"+ 1"', '"1e0"', '"1.0"'):
                check(case + "-defaults", (document(token), 2, 3), 3, ("doc", "error"))
            for value in (lower, 0, upper, None):
                check(case + "-defaults", ("{}", value, 3), value, ("doc", "empty"))
                check(case + "-defaults", ("invalid", 2, value), value, ("doc", "error"))
            check(case + "-defaults", (None, 2, 3), None)
            if sequence:
                check(case + "-defaults", ('{"n":[]}', 2, 3), 2, ("doc", "empty"))
                check(case + "-defaults", ('{"n":[1,2]}', 2, 3), 3, ("doc", "error"))
            calls.clear()
            try:
                db.execute(sql(case + "-error"), (document(str(upper + 1)),)).fetchone()
            except sqlite3.OperationalError as error:
                assert str(error) == "malformed JSON" and calls == ["doc"], (case, error, calls)
            else:
                raise AssertionError((case, upper + 1))

    for kind in ("boolean", *(t[0] for t in integer_types)):
        boolean = kind == "boolean"
        for sequence in (False, True):
            base = "query-" + kind + ("-sequence" if sequence else "")
            def document(token):
                return '{"n":' + ('[' + token + ']' if sequence else token) + '}'

            for wrapper in ("plain", "conditional", "unconditional"):
                case = base + "-" + wrapper
                for token, value in (("1", 1), ("0", 0), ("0.01e2", 1), ("true", 1 if boolean else None),
                                     ("false", 0 if boolean else None), ("10.0e1", None if boolean else 100),
                                     ("null", None), ('"1"', None), ('"true"', None), ("1.0", None), ("{}", None), ("[]", None)):
                    error = wrapper == "unconditional" or value is None
                    check(case, (document(token), 0, 1), 1 if error else value, ("doc", "error") if error else ("doc",))
                check(case, ('{}', 0, 1), 0, ("doc", "empty"))
                check(case, (None, 0, 1), None)
                if sequence:
                    check(case, ('{"n":[]}', 0, 1), 0, ("doc", "empty"))
                    check(case, ('{"n":[0,1]}', 0, 1), 1, ("doc", "error"))
            check(base + "-containers", (document("1"),), 1)
            for invalid in ("{}", document("null")):
                calls.clear()
                try:
                    db.execute(sql(base + "-containers"), (invalid,)).fetchone()
                except sqlite3.OperationalError as error:
                    assert str(error) == "malformed JSON" and calls == ["doc"], (base, error, calls)
                else:
                    raise AssertionError((base, invalid, "selected incompatible container outcome"))

    for label, document, serialized, scalar in (
        ("members", '[{"n":4},{"n":3}]', "[4,3]", 19),
        ("members", '[{},{"n":null}]', "null", None),
        ("members", '[[{"n":7}]]', None, 17),
        ("members", '{"n":1,"\\u006e":3.200e1}', "3.200e1", 19),
        ("members", '{"n":1,"n":2,"n":null}', "null", None),
        ("wildcard-members", '[{"n":1.200e+2},{"n":9007199254740993001}]', "[1.200e+2,9007199254740993001]", 19),
        ("nested-member", '[{"n":[{"v":5}]},{"n":{"v":7}}]', "[5,7]", 19),
        ("first", '{"n":"37"}', '"37"', 37),
        ("last", '{"n":null}', 'null', None),
        ("prior", '{"n":1}', None, 17),
        ("mixed", '{"n":[{"v":7},{"v":1},{"z":0}]}', "[7,1]", 19),
        ("nested-arrays", '{"n":[[{"v":2},{"v":1}],[{"v":3}]]}', "[2,1,3]", 19),
    ):
        check("lax-" + label, (document,), serialized)
        check("lax-scalar-" + label, (document,), scalar)

    many = list(range(12, -1, -1))
    grouped = json.dumps([{"n": value} for value in many])
    check("lax-wildcard-members", (grouped,), json.dumps(many, separators=(",", ":")))
    check("lax-scalar-wildcard-members", (grouped,), 19)

    for label, document, sequence, value in (
        ("first", "[9,8,7,6]", "[9,8,7]", -17),
        ("tail", "[9,8,7,6]", "[7,6]", -17),
        ("tail", "9", "9", 9),
        ("clipped", "[3,1]", "[3,1]", -17),
        ("reversed", "[3,1]", None, -19),
        ("duplicates", "7", "[7,7]", -17),
        ("list", "[3,2,1,0]", "[1,3,2,1]", -17),
        ("negative", "[null,4,7]", "[null,4]", -17),
        ("overflow-edge", "[3,1]", None, -19),
        ("member", '{"n":[[1],2]}', "[[1],2]", -17),
        ("nested", '{"n":[{"v":3},{"v":1}]}', "[3,1]", -17),
    ):
        check("range-" + label, (document,), sequence)
        check("range-scalar-" + label, (document,), value)

    for label, document, wrapped, value in (
        ("member", '{"n":null}', "[null]", None),
        ("member", '{"n":1,"n":17}', "[17]", 17),
        ("member", '{"other":1}', "{}", -17),
        ("mixed", '[{"n":1},{"n":3},{}]', "{}", -17),
        ("mixed", '[{"n":7},{"n":1}]', "[7,1]", -17),
        ("element", "8", "{}", -17),
        ("element", "[8]", "[8]", 8),
        ("array", "[]", "[]", -19),
        ("array", "null", "{}", -17),
        ("range", "[9,3]", "[9,3]", -17),
        ("range", "[]", "{}", -17),
        ("invalid-range", "[9,4,2]", "{}", -17),
        ("list", "[8,2,3]", "[8,3,8]", -17),
        ("list", "[8]", "{}", -17),
        ("nested", '{"n":[{},{"v":3}]}', "{}", -17),
        ("nested", '{"n":[]}', "[]", -19),
        ("item-types", '[22,true,false,null,"x",[],{}]', '["number","boolean","boolean","null","string","array","object"]', -17),
        ("strict-item-sizes", "[[],[0,1]]", "[0,2]", -17),
        ("strict-item-sizes", "[[],1]", "{}", -17),
        ("item-size", "null", "[1]", 1),
        ("item-size", "[1,2]", "[2]", 2),
        ("item-size-type", "[2,3]", '["number"]', -17),
        ("item-type-key", '{"type()":32}', "[32]", 32),
        ("object-members", '{"ab":3,"a":9,"ab":2,"z":12345678901234567890123}', "[9,12345678901234567890123,2]", -17),
        ("object-members", '[{"long":4,"s":7},null,{"k":3}]', "[7,4,3]", -17),
        ("strict-object-members", '[]', "{}", -17),
        ("strict-object-members", '{}', "[]", -19),
        ("names-in-arrays", '{"n":[{"a":4},{"b":5},8]}', "[4,5]", -17),
        ("strict-names-in-arrays", '{"n":[{"a":4},{"b":5},8]}', "{}", -17),
        ("absolute", "[-1.20,3]", "[1.20,3]", -17),
        ("absolute", "[]", "[]", -19),
        ("floor", "-99999999999999999999.0001", "[-100000000000000000000]", -17),
        ("ceiling", "9007199254740993.000000004", "[9007199254740994]", -17),
        ("ceiling", "[1.25]", "{}", -17),
        ("numeric-members", '{"n":{"short":2.7,"z":-0.1}}', "[-1,2]", -17),
        ("numeric-failure", '[4,5,"bad"]', "{}", -17),
        ("floor", "1e131072", "{}", -17),
        ("floor", "-0e1073741823", "[0]", 0),
        ("floor", "0e1073741824", "{}", -17),
        ("to-string-lax", "null", "{}", -17),
        ("to-string-lax", "33", '["33"]', 33),
        ("to-string", "-4.50", '["-4.50"]', -17),
        ("to-string", "true", '["true"]', -17),
        ("to-boolean", "81", "[true]", -17),
        ("to-boolean", '"off"', "[false]", -17),
        ("to-boolean", '" of "', "{}", -17),
        ("to-boolean", "1.0", "{}", -17),
        ("to-boolean", "2147483648", "{}", -17),
        ("to-int", "-4.50", "[-5]", -5),
        ("to-int", '"0x2a"', "[42]", 42),
        ("to-int", "2147483647.50", "{}", -17),
        ("to-bigint", "9223372036854775807", "[9223372036854775807]", -17),
        ("to-bigint", "-9223372036854775809", "{}", -17),
        ("array-int", '[2.5,"0b_10"]', "[3,2]", -17),
        ("array-int", '[2.5,"bad"]', "{}", -17),
        ("mixed-methods", "[2.7,-3.3]", '["2","-4"]', -17),
        ("has-a", '[{"a":null},3,{"b":1}]', '[{"a":null}]', -17),
        ("has-a", '[[{"a":7}],[]]', '[[{"a":7}]]', -17),
        ("missing-a", '[{"a":null},3,{"b":1}]', '[3,{"b":1}]', -17),
        ("strict-has-a", '{"a":null}', '[{"a":null}]', -17),
        ("strict-missing-a", '{}', '[]', -19),
        ("filtered-value", '[{"a.b":19},{}]', '[19]', 19),
        ("numeric-filter", '[3,true,[7]]', '[3]', 3),
        ("numeric-filter", '[-0.0300,true,999999999999999999999.50]', '[-0.0300,999999999999999999999.50]', -17),
        ("filter-chain", '[{"a":null},3,{"b":1}]', '[{"a":null}]', -17),
        ("filter-null", '[null,false,{}]', '[null]', None),
        ("filter-present", '[null,false,{}]', '[false,{}]', -17),
        ("filter-true", '[[true,false],[false,null],7]', '[[true,false]]', -17),
        ("filter-unequal", '[[true,false],[false,null],7]', '[[true,false],[false,null]]', -17),
        ("filter-negated", '[[],[true,false],[false,null],7]', '[[],[false,null]]', -17),
        ("filter-unknown", '[true,false,7,"word",null]', '[7,"word"]', -17),
        ("known-bool", '[true,false,7,null]', '[true,false,null]', -17),
        ("decimal-equal", '[9007199254740993.000000004,9007199254740993.000000005]', '[9007199254740993.000000004]', -17),
        ("decimal-order", '[-0.030001,-0.0300,-0.029999]', '[-0.029999]', -17),
        ("text-before", '["é","é","z","😀"]', '["é","z"]', -17),
        ("text-after", '["😀","😁","🀄"]', '["😁"]', -17),
        ("unknown-number", '[12,"x",null,{},[12,"s"]]', '["x",{}]', -17),
        ("known-word", '[true,null,"a",{},1]', '[null,"a"]', -17),
        ("number-after-null", '[null,1.2500,2,"z",true]', '[1.2500,2]', -17),
        ("member-number", '[{"n":1.25},{"n":4},{"n":"pear"}]', '[{"n":4}]', -17),
        ("member-number", '{"n":0,"n":2.500}', '[{"n":0,"n":2.500}]', -17),
        ("strict-member-number", '{"n":[7]}', '[]', -19),
        ("member-text", '{"n":[1,"pear"]}', '[{"n":[1,"pear"]}]', -17),
        ("member-bool", '[{"n":null},{"n":true},{"n":"false"}]', '[{"n":null}]', -17),
        ("member-null", '[{},{"n":null},{"n":[null,9]}]', '[{"n":null},{"n":[null,9]}]', -17),
        ("member-negative", '[{},{"n":[0,"wrong"]},{"n":null}]', '[{},{"n":null}]', -17),
        ("strict-member-unknown", '{}', '[{}]', -17),
        ("strict-member-unknown", '{"n":[]}', '[{"n":[]}]', -17),
        ("member-quoted", '{"q\\"name":17}', '[{"q\\"name":17}]', -17),
        ("member-type-name", '{"type":"word"}', '[{"type":"word"}]', -17),
        ("nested-member-filter", '{"n":[{"score":9007199254740993.000000004},{"score":9007199254740993.000000002}]}',
         '[{"score":9007199254740993.000000004}]', -17),
        ("member-and-item", '[null,3,{"n":-2},{"n":1.500}]', '[{"n":1.500}]', -17),
        ("strict-known-member", '{"a":null}', '[{"a":null}]', -17),
        ("unknown-negated", '{}', '[{}]', -17),
        ("strict-filter-unknown", '[]', '[[]]', -17),
        ("strict-unknown-member", '42', '[42]', 42),
        ("strict-unknown-member", '{"a":null}', '[]', -19),
        ("filter-int", '[{"a":1},{"b":9},{"a":"wrong"}]', '{}', -17),
        ("filter-int", '[{"a":1},{"b":9}]', '[1]', 1),
        ("strict-array-filter", '[1,2]', '[[1,2]]', -17),
    ):
        check("strict-" + label, (document,), wrapped)
        check("strict-scalar-" + label, (document,), value)

    # The existing root floor conversion handles its own numeric error. In
    # a container the same out-of-range number fails initial input validation,
    # even when no member can match the path.
    for label in ("absolute", "floor", "ceiling", "to-string", "to-boolean", "to-int", "to-bigint"):
        for prefix, fallback in (("strict-", "{}"), ("strict-scalar-", -17)):
            name = prefix + label
            check(name, ("1e131072",), fallback)
            calls.clear()
            try:
                db.execute(sql(name), ('{"hidden":1e131072}',)).fetchone()
            except sqlite3.OperationalError as error:
                assert str(error) == "integer overflow" and calls == ["doc"], (name, error, calls)
            else:
                raise AssertionError((name, "an out-of-range nested numeric was accepted"))

    check("absolute-number-spelling", ("-0.0300",), "0.0300")
    check("absolute-number-spelling", ("1.2e60",), "12" + "0" * 59)

    # The reference JSONB key order and duplicate resolution must also hold when
    # SQLite stores its text in UTF-16. Keep the original large-number lexeme.
    for encoding in ("UTF-8", "UTF-16le", "UTF-16be"):
        with sqlite3.connect(":memory:") as encoded:
            encoded.execute(f"PRAGMA encoding='{encoding}'")
            encoded.execute("CREATE TABLE storage(k TEXT)")
            encoded.create_function("tick_doc", 1, lambda value: value)
            value = '["é","é","😁","😀","","🀄"]'
            assert encoded.execute(sql("strict-text-before"), (value,)).fetchone()[0] == '["é"]'
            assert encoded.execute(sql("strict-text-after"), (value,)).fetchone()[0] == '["😁"]'
            members = '{"𐀀":1,"aa":2,"α":3,"â":4,"z":5,"aa":20,"aé":6,"x\\u0000":7,"x":8}'
            assert encoded.execute(sql("strict-object-members"), (members,)).fetchone()[0] == "[8,5,20,7,4,3,6,1]"

    for label, results in (
        ("plain", ("\"hi\"", "null", "[1, 2]", "error")),
        ("conditional", ("\"hi\"", "null", "[1, 2]", "[null, 12, \"λ\", {}]")),
        ("unconditional", ("[\"hi\"]", "[null]", "[[1, 2]]", "[null, 12, \"λ\", {}]")),
        ("scalar", ("hi", None, "error", "error")),
    ):
        case = "sequence-" + label
        for doc, wanted in zip(('{"items":"hi"}', '{"items":[null]}', '{"items":[[1,2]]}',
                                '{"items":[null,12,"λ",{}]}'), results):
            check(case, (doc, "empty", "error"), wanted, ("doc", "error") if wanted == "error" else ("doc",))
        check(case, ('{"items":[]}', "empty", "error"), "empty", ("doc", "empty"))
        check(case, ('{}', "empty", "error"), "empty", ("doc", "empty"))
        check(case, ('invalid', "empty", "error"), "error", ("doc", "error"))
        check(case, (None, "empty", "error"), None)
    check("sequence-root", ("[123456789012345678901234567890]",), "123456789012345678901234567890")
    check("sequence-json", ('{"items":[1.20e29,{"a":1}]}',), '[1.20e29,{"a":1}]')
    calls.clear()
    try:
        db.execute(sql("sequence-error"), ('{"items":[1,2]}',)).fetchone()
    except sqlite3.OperationalError as error:
        assert str(error) == "malformed JSON" and calls == ["doc"]
    else:
        raise AssertionError("JSON_QUERY WITHOUT WRAPPER accepted multiple results under ERROR ON ERROR")

    for kind in ("value", "query", "serialized"):
        case = kind + "-defaults"
        empty, error = '"was empty"', '"was invalid"'
        check(case, (None, empty, error), None)
        check(case, ('{}', empty, error), empty, ("doc", "empty"))
        check(case, ('{}', None, error), None, ("doc", "empty"))
        check(case, ('{}', 'null', error), 'null', ("doc", "empty"))
        check(case, ('invalid', empty, error), error, ("doc", "error"))
        check(case, ('invalid', empty, None), None, ("doc", "error"))
        check(case, ('{"n":1}\0trailing bytes', empty, error), error, ("doc", "error"))
        check(case, (b'{"n":1}', empty, error), error, ("doc", "error"))
        check(case, ('{"n":null}', empty, error), None if kind == "value" else 'null')
        for token in ('true', 'false', '1.200e28', '12345678901234567890123456789', '""', '"!"', '"λ"', '"a\\u0000b"'):
            expected = "12" + "0" * 27 if kind == "serialized" and token == "1.200e28" else token
            check(case, ('{"n":' + token + '}', empty, error), expected)
        for token in ("[]", '{"a":2}'):
            expected = '{"a": 2}' if kind == "serialized" and token.startswith("{") else token
            check(case, ('{"n":' + token + '}', empty, error), expected if kind != "value" else error,
                  ("doc",) if kind != "value" else ("doc", "error"))
        for label, document in (("-error-empty", "{}"), ("-error-error", "broken")):
            calls.clear()
            try:
                db.execute(sql(kind + label), (document,)).fetchone()
            except sqlite3.OperationalError as exc:
                assert str(exc) == "malformed JSON" and calls == ["doc"], (exc, calls)
            else:
                raise AssertionError((kind, label, document))
        check(kind + "-error-empty", ("broken",), None)
        check(kind + "-error-error", ("{}",), None)
        check(kind + "-error-empty", (None,), None)
        check(kind + "-error-error", ('{"n":null}',), None if kind == "value" else 'null')
    # JSON_QUERY returning SQL text retains JSON string quotes. Its SQL defaults are
    # ordinary text and do not require valid JSON or conversion through a JSON codec.
    for fallback in ('', 'not JSON', '0', '1', 'null', 'a\0b', None):
        check("serialized-defaults", ('{}', fallback, 'unused'), fallback, ("doc", "empty"))
        check("serialized-defaults", ('invalid', 'unused', fallback), fallback, ("doc", "error"))
    # SQL text exposes PostgreSQL's JSONB serialization, including decimal scale
    # and the last value of a duplicate key. The JSON result keeps its source spelling.
    document = r'{"n":{"duplicate":1,"\u0064uplicate":2.500e-2,"a":[-0.00e1,true]}}'
    check("serialized-defaults", (document, "empty", "error"), '{"a": [0.0, true], "duplicate": 0.02500}')
    check("serialized-wrapped", (document,), '[{"a": [0.0, true], "duplicate": 0.02500}]')
    check("serialized-wrapped", ('{"n":"λ"}',), '["λ"]')
    check("serialized-wrapped", ('{"n":null}',), '[null]')
    text = "text-defaults"
    for token, wanted in ((r'"a\u0000b"', "a\0b"), ('""', ''), ('"!"', '!'), ('"0"', '0'), ('"1"', '1'),
                          (r'"\ud83d\ude00"', '😀'), ('true', 't'), ('false', 'f'), ('null', None),
                          ('"t"', 't'), ('"true"', 'true'), ('1.20', '1.20'), ('1.2300e-5', '0.000012300'),
                          ('-0.00e1', '0.0'), ('1.2e4', '12000'), ('1e-9', '0.000000001'),
                          ('12345678901234567890123456789', '12345678901234567890123456789'), ('1.20e29', '12' + '0' * 28)):
        check(text, ('{"n":' + token + '}', 'unused', 'unused'), wanted)
    for fallback in ('', '!', '1', 'null', 'a\0b', None):
        check(text, ('{}', fallback, 'wrong'), fallback, ("doc", "empty"))
        check(text, ('invalid', 'wrong', fallback), fallback, ("doc", "error"))
    check(text, (None, 'wrong', 'wrong'), None)
    check(text, ('{"n":[]}', 'wrong', 'bad array'), 'bad array', ("doc", "error"))
    check(text, ('{"n":{}}', 'wrong', 'bad object'), 'bad object', ("doc", "error"))
    for kind, document in (("text-error-empty", "{}"), ("text-error-error", "invalid")):
        calls.clear()
        try:
            db.execute(sql(kind), (document,)).fetchone()
        except sqlite3.OperationalError as exc:
            assert str(exc) == "malformed JSON" and calls == ["doc"], (kind, exc, calls)
        else:
            raise AssertionError((kind, document))
    for token in ('null', 'false', '"a"', '[1]', '{}', '1000000000000000000000002'):
        check("without", ('{"n":' + token + '}',), token)
        check("conditional", ('{"n":' + token + '}',), token)
        check("wrapped", ('{"n":' + token + '}',), '[' + token + ']')
    check("wrapped", ("{}",), None)
    check("query-containers", ("{}",), "[]")
    check("query-containers", ("bad document",), "{}")
    check("query-containers", (None,), None)
    check("index", ('{"items":[{"x":17},{"x":21}]}',), '17')
    check("padded-index", ('{"items":[["x",true]]}',), 'true')
    check("last", ('{"items":[false,null,{"x":2}]}',), '{"x":2}')
    check("last", ('{"items":[null]}',), 'null')
    check("last", ('{"items":[]}',), None)
    check("before-last", ('{"items":[[0,{"a.b":"penultimate"}],[1]]}',), "penultimate")
    check("before-last", ('{"items":[[{"a.b":"only"}]]}',), "missing")
    check("before-last", ('{"items":[]}',), "missing")
    check("before-last", (None,), None)
    for ascii_only in (True, False):
        nested = {'a.b': [{'x"y': {'雪': {"O'Reilly": {'': 'quoted'}}}}]}
        check("quoted", (json.dumps(nested, ensure_ascii=ascii_only),), 'quoted')
    check("quoted", ('{"a":{"b":[]}}',), None)
    check("quoted-star", ('{"other":[1],"*":[2]}',), '[2]')
    check("quoted-star", ('{"other":[1]}',), None)
    check("root", ('"root"',), '"root"')
    check("root", ('{}',), None)
    check("bound", ('{"n":"bound"}',), '["bound"]', ())
    calls.clear()
    db.execute("CREATE TABLE outer_rows(d TEXT,j TEXT)")
    db.executemany("INSERT INTO outer_rows VALUES(?,?)", [('{"n":3}', '"unused"'), ('{}', '"row two"'), ('{}', '"row three"'), (None, '"unused"')])
    result = db.execute(sql("correlated") + " FROM outer_rows ORDER BY rowid").fetchall()
    assert result == [('3',), ('"row two"',), ('"row three"',), (None,)], result
    assert calls == ["doc", "doc", "empty", "doc", "empty", "doc"], calls
    calls.clear()
    result = db.execute(sql("correlated-nested") + " FROM outer_rows ORDER BY rowid").fetchall()
    assert result == [('3',), ('"row two"',), ('"row three"',), (None,)], result
    assert calls == ["inner", "doc", "inner", "doc", "empty", "inner", "doc", "empty", "inner", "doc"], calls

    calls.clear()
    db.create_function("tick_child", 1, lambda word: calls.append(word) or word)
    db.execute("CREATE TABLE default_parent(parent_key INTEGER,parent_doc TEXT)")
    db.execute("CREATE TABLE default_child(child_key INTEGER NOT NULL,child_word TEXT)")
    db.executemany("INSERT INTO default_parent VALUES (?,?)", [
        (0, '{}'), (1, '{}'), (3, '{}'), (0, '{"n":"actual"}'),
        (0, '{"n":null}'), (0, '{"n":[]}'), (0, None)])
    db.executemany("INSERT INTO default_child VALUES (?,?)", [(1, 'first'), (2, 'next')])
    db.execute("CREATE UNIQUE INDEX child_key_order ON default_child(child_key)")
    rows = db.execute(sql("correlated-scalar") + " FROM default_parent ORDER BY rowid").fetchall()
    assert rows == [('first',), ('next',), (None,), ('actual',), (None,), ('invalid',), (None,)], rows
    assert calls == ['first', 'next'], calls

    db.execute("ALTER TABLE default_child ADD COLUMN child_doc TEXT")
    db.execute("""UPDATE default_child SET child_doc=CASE child_key WHEN 1 THEN '{"n":1}' ELSE '{}' END""")
    seen = []
    def json_child(document):
        seen.append(document)
        return document
    db.create_function("tick_json_child", 1, json_child)
    assert db.execute(sql("independent-source-document")).fetchone() == ("1",)
    expected = [row[0] for row in db.execute("SELECT c.child_doc FROM default_parent p JOIN default_child c ON c.child_key=p.parent_key ORDER BY p.rowid")]
    rows = db.execute(sql("independent-row-document") + " FROM default_parent ORDER BY rowid").fetchall()
    assert seen == expected, (seen, expected)
    control = """SELECT c.child_doc -> '$.n' FROM default_parent p LEFT JOIN default_child c
                 ON c.child_key=p.parent_key ORDER BY p.rowid"""
    assert rows == db.execute(control).fetchall(), rows
    seen.clear()
    assert db.execute(sql("independent-row-document") + " FROM default_parent WHERE 0").fetchall() == [] and not seen

    stable = " FROM default_parent ORDER BY rowid"
    cases = (("independent-empty", ("captured",), ["captured", "captured", "captured", "actual", None, "next", None]),
             ("independent-empty", (None,), [None, None, None, "actual", None, "next", None]),
             ("independent-error", (), [None, None, None, "actual", None, "first", None]),
             ("independent-query", ("bad",), ["next", "next", "next", '"actual"', "null", "[]", None]))
    for case, args, expected in cases:
        assert [row[0] for row in db.execute(sql(case) + stable, args)] == expected, (case, args)
    db.execute("UPDATE default_child SET child_word='changed' WHERE child_key=2")
    assert db.execute(sql("independent-empty") + " FROM default_parent WHERE parent_key=0 AND parent_doc=?", ("x", '{"n":[]}')).fetchone() == ("changed",)

    db.execute("CREATE TABLE default_ties(word TEXT COLLATE NOCASE NOT NULL,result TEXT)")
    db.execute("CREATE UNIQUE INDEX default_spelling ON default_ties(word COLLATE BINARY)")
    db.executemany("INSERT INTO default_ties VALUES (?,?)", [("a", "lower"), ("A", "upper")])
    rows = db.execute("SELECT rank() OVER (ORDER BY word),result FROM default_ties ORDER BY result").fetchall()
    assert rows == [(1, "lower"), (1, "upper")], rows
    assert db.execute("SELECT count(*) FROM default_ties WHERE word='a'").fetchone() == (2,)

    db.execute("DROP TABLE default_child")
    db.execute("CREATE TABLE default_child(child_key INTEGER COLLATE NOCASE NOT NULL,child_word TEXT)")
    db.execute("CREATE UNIQUE INDEX child_key_order ON default_child(child_key COLLATE BINARY)")
    db.executemany("INSERT INTO default_child VALUES (?,?)",
                   [(1, "first"), (2, "changed"), ("a", "lower"), ("A", "upper"), (b"a", "blob")])
    ranks = db.execute("SELECT rank() OVER (ORDER BY child_key), child_word FROM default_child "
                       "WHERE child_key >= 0 ORDER BY child_key, child_word").fetchall()
    assert ranks == [(1, "first"), (2, "changed"), (3, "lower"), (3, "upper"), (5, "blob")], ranks
    db.execute("DELETE FROM default_child WHERE typeof(child_key) = 'integer'")
    # Non-numeric values cannot win the bounded numeric selection, even if they are the only remaining rows.
    assert db.execute(sql("independent-error") + " FROM default_parent WHERE parent_doc=?", ('{"n":[]}',)).fetchone() == (None,)


def utc_midpoints(precision):
    from datetime import datetime, timedelta
    epoch = datetime(2000, 1, 1)
    unit = 10 ** (6 - precision)
    # PostgreSQL rounds the signed interval from its epoch, including an exact
    # half on either side of midnight. Exercise the adjacent microseconds too.
    distances = sorted({0, max(0, unit // 2 - 1), unit // 2, unit // 2 + 1, 3 * unit // 2})
    for sign in (-1, 1):
        for distance in distances:
            raw = epoch + timedelta(microseconds=sign * distance)
            rounded = epoch + timedelta(microseconds=sign * ((distance + unit // 2) // unit) * unit)
            yield raw.isoformat(timespec="microseconds") + "Z", rounded.isoformat(timespec="microseconds") + "Z"


def verify_utc_oracle(run):
    for precision in range(7):
        rows = ",".join(f"('{raw}'::timestamptz,'{expected}'::timestamptz)" for raw, expected in utc_midpoints(precision))
        target = f"timestamptz({precision})"
        for zone in ("UTC", "Asia/Kathmandu"):
            sql = f"""SET TIME ZONE '{zone}';
                SELECT count(*) FROM (VALUES {rows}) input(raw,expected)
                WHERE JSON_VALUE(json_build_array(raw),'$[0]' RETURNING {target}) IS DISTINCT FROM expected
                   OR JSON_QUERY(json_build_array(raw),'$[0]' RETURNING {target}) IS DISTINCT FROM expected"""
            assert run(sql) == "0", (zone, precision)

def verify_narrow_oracle(directory, run):
    # PostgreSQL's base integer types have wider physical ranges. A checked
    # domain supplies the precise common CLR range before the ON ERROR branch.
    with sqlite3.connect(":memory:") as db:
        for name in ("tick_doc", "tick_empty", "tick_error"):
            db.create_function(name, 1, lambda value: value)
        for kind, pgtype, lower, upper in (("int8", "smallint", -128, 127), ("uint8", "smallint", 0, 255),
                                         ("uint16", "integer", 0, 65535), ("uint32", "bigint", 0, 4294967295)):
            tokens = [str(x) for x in (lower-1, lower, -1, 0, 1, upper, upper+1)]
            tokens += [json.dumps(hex(lower)), json.dumps(hex(upper)), '"-0"', '" 0b_101 "', '"01_02"',
                       '"1__2"', '"1.0"', "1.0", "10e-1", "0.01e2", "1e99", "true", "false", "null", "[]", "{}"]
            documents = ['{"n":' + word + '}' for word in tokens] + ["{}", None]
            terms = ["(%d,%s)" % (i, "NULL" if doc is None else "'" + doc + "'") for i, doc in enumerate(documents)]
            target = "pg_temp." + kind
            pg = json.loads(run(f"""
                CREATE TEMP TABLE domain_scope(n integer);
                CREATE DOMAIN {target} AS {pgtype} CHECK (VALUE BETWEEN {lower} AND {upper});
                SELECT json_agg(json_build_array(
                    JSON_VALUE(d::json, '$.n' RETURNING {target} DEFAULT 2 ON EMPTY DEFAULT 3 ON ERROR),
                    JSON_QUERY(d::json, '$.n' RETURNING {target} DEFAULT 2 ON EMPTY DEFAULT 3 ON ERROR)) ORDER BY i)
                FROM (VALUES {','.join(terms)}) input(i,d)"""))
            value = (directory / f"sqlite-path-{kind}-defaults.sql").read_text()
            query = (directory / f"sqlite-path-query-{kind}-plain.sql").read_text()
            for doc, expected in zip(documents, pg, strict=True):
                results = [db.execute(sql, (doc, 2, 3)).fetchone()[0] for sql in (value, query)]
                assert results == expected, (kind, doc, results, expected)


def verify_floating_query_paths(directory, run):
    import struct

    documents = [None, "{}", '{"v":null}', '{"v":true}', '{"v":"NaN"}', '{"v":"12"}',
                 '{"v":"false"}', '{"v":[]}', '{"v":[1,2]}', '{"v":{}}',
                 '{"v":9.75527957177886534878744040434e23}', '{"v":1.0000000596046447753906250000000000001}',
                 '{"v":1e309}', '{"v":1e-324}', '{"v":[0,1.25]}', '{"v":[1.25,2.5]}',
                 '{"rows":[{"keep":true,"v":3.5},{"keep":false,"v":"bad"}]}',
                 '{"rows":[{"keep":true,"v":"NaN"}]}', '{"rows":[{"keep":false,"v":23}]}']
    inputs = json.dumps(documents).replace("'", "''")
    paths = {"item": "$.v ? (@ != null)", "member": "$.rows[*] ? (@.keep == true).v",
             "strict": "strict $.v[*] ? (@ > 0)", "type": "$.v.type()", "string": "$.v.string()",
             "boolean": "$.v.boolean()", "regex": '$.v ? (@ like_regex "^NaN$")'}
    with sqlite3.connect(":memory:") as db:
        for label, path in paths.items():
            for target, name, sender, fmt in (("real", "float32", "float4send", ">f"),
                                              ("double precision", "float64", "float8send", ">d")):
                reference = run(f"""SELECT coalesce(encode({sender}(JSON_QUERY(d::jsonb,'{path}' RETURNING {target}
                    DEFAULT 19 ON EMPTY DEFAULT -17 ON ERROR)),'hex'),'null')
                    FROM jsonb_array_elements_text('{inputs}'::jsonb) WITH ORDINALITY source(d,i) ORDER BY i""").splitlines()
                sql = (directory / f"sqlite-path-independent-float-path-{label}-{name}.sql").read_text()
                for doc, expected in zip(documents, reference, strict=True):
                    value = db.execute(sql, (doc, 19.0, -17.0)).fetchone()[0]
                    bits = "null" if value is None else struct.pack(fmt, value).hex()
                    assert bits == expected, (path, name, doc, bits, expected)
