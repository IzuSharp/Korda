"""Run Korda's numeric JSON_VALUE renderer through the MySQL 8.4 parser and binder."""

import json
import subprocess


def verify(client, directory, env=None):
    cases = [
        ("ordinary", {"n": 19}, "19"),
        ("ordinary", {"n": 9223372036854775807}, "9223372036854775807"),
        ("nulls", {}, "NULL"),
        ("nulls", {"n": None}, "NULL"),
        ("nulls", {"n": "invalid"}, "NULL"),
        ("defaults", {}, "-9223372036854775808"),
        ("defaults", {"n": "invalid"}, "-7"),
        ("defaults", {"n": 9223372036854775808}, "-7"),
        ("defaults", {"n": None}, "NULL"),
        ("defaults", None, "NULL"),
        ("quoted", {"o'clock": 23}, "23"),
        ("single", {"n": 2.25}, "2.25"),
        ("single", {}, "-1.5"),
        ("single", {"n": None}, "NULL"),
        ("single", None, "NULL"),
        ("single", {"n": "bad"}, "-7.25"),
        ("single", {"n": "1e999"}, "-7.25"),
        ("single", {"n": 1e39}, "-7.25"),
        ("single", {"n": "-1e39"}, "-7.25"),
        ("single-null", {"n": 1e39}, "NULL"),
        ("error-single", {"n": 1e39}, "1690 (22003)"),
        ("error-on-empty", {}, "3966 (22035)"),
        ("error-on-error", {"n": "invalid"}, "1690 (22003)"),
    ]
    cases.extend([
        ("date", {"n": "1000-01-01"}, "1000-01-01"), ("date", {"n": "2024-02-29"}, "2024-02-29"),
        ("date-null", {"n": "9999-12-31"}, "9999-12-31"), ("date", {}, "1000-01-01"),
        ("date", {"n": "0000-00-00"}, "9999-12-31"), ("date", {"n": "0000-02-02"}, "9999-12-31"),
        ("date-null", {"n": "0999-12-31"}, "NULL"), ("date-null", {"n": "2024-00-02"}, "NULL"),
        ("date-null", {"n": "2024-12-00"}, "NULL"), ("date", {"n": "2023-02-29"}, "9999-12-31"),
        ("date-null", {"n": "2024-04-31"}, "NULL"), ("date", {"n": "2024-05-01abc"}, "9999-12-31"),
        ("date", {"n": []}, "9999-12-31"), ("date", {"n": None}, "NULL"), ("date", None, "NULL"),
        ("date-default-null", {}, "NULL"), ("date-default-null", {"n": "0000-00-00"}, "NULL"),
        ("date-error", {"n": "0000-00-00"}, "1690 (22003)"), ("date-error", {}, "3966 (22035)"),
    ])
    cases.extend([
        ("time", {"n": "00:00:00"}, "00:00:00.000000"), ("time", {}, "00:00:00.000001"),
        ("time", {"n": "12:34:56.123456"}, "12:34:56.123456"),
        ("time-null", {"n": "23:59:59.999999"}, "23:59:59.999999"),
        ("time", {"n": "-00:00:00.000001"}, "23:59:59.999999"),
        ("time-null", {"n": "-02:00:00"}, "NULL"), ("time-null", {"n": "24:00:00"}, "NULL"),
        ("time", {"n": "36:10:00"}, "23:59:59.999999"), ("time", {"n": "bad"}, "23:59:59.999999"),
        ("time", None, "NULL"), ("time", {"n": None}, "NULL"),
        ("time-default-null", {}, "NULL"), ("time-default-null", {"n": "24:00:00"}, "NULL"),
        ("time-error", {"n": "-00:00:00.000001"}, "1690 (22003)"), ("time-error", {}, "3966 (22035)"),
    ])
    cases.extend([
        ("stamp", {}, "1000-01-01 00:00:00.000000"), ("stamp-null", {"n": "2024-02-29 12:34:56.123456"}, "2024-02-29 12:34:56.123456"),
        ("stamp-null", {"n": "9999-12-31 23:59:59.499999"}, "9999-12-31 23:59:59.499999"),
        ("stamp-null", {"n": "9999-12-31 23:59:59.500000"}, "NULL"), ("stamp-null", {"n": "0999-12-31 23:59:59"}, "NULL"),
        ("stamp", {"n": "0000-00-00 12:34:56"}, "9999-12-31 23:59:59.499999"),
        ("stamp", {"n": "2023-02-29 01:00:00"}, "9999-12-31 23:59:59.499999"),
        ("stamp-default-null", {"n": "not a timestamp"}, "NULL"), ("stamp", {"n": None}, "NULL"), ("stamp", None, "NULL"),
        ("stamp-error", {}, "3966 (22035)"), ("stamp-error", {"n": "9999-12-31 23:59:59.500000"}, "1690 (22003)"),
    ])
    upper = (2**54 - 1) * 2**970
    cases.extend([
        ("double", {"n": str(upper - 1)}, "1.7976931348623157e308"),
        ("double", {"n": str(upper - 1) + ".999"}, "1.7976931348623157e308"),
        ("double", {"n": str(upper)}, "-7.25"), ("double", {"n": str(-upper)}, "-7.25"),
        ("double", {"n": str(upper) + ".00000000000001"}, "-7.25"),
        ("double", {"n": str(upper) + "0" * 2500 + "e-2500"}, "-7.25"),
        ("double", {"n": "1e-99999999999999"}, "0"), ("double", {"n": "-.000e999999999999"}, "-0"),
        ("double", {"n": "-1e-99999999999999"}, "-0"),
        ("double", {"n": "5e-324"}, "5e-324"), ("double", {"n": "1_5"}, "-7.25"),
        ("double", {}, "-1.5"), ("double", None, "NULL"), ("double", {"n": None}, "NULL"),
        ("double", b'{"n":1e309}', "-7.25"),
        ("double-null", {"n": str(upper)}, "NULL"), ("double-error", {"n": str(upper)}, "1690 (22003)"),
        ("double-error", {}, "3966 (22035)"), ("double-multiple", [], "3966 (22035)"),
        ("double-multiple", ["2", "3"], "3967 (22034)"), ("double-multiple", ["2"], "2"),
        ("double-multiple", [None], "NULL"), ("double-multiple", [str(upper)], "1690 (22003)"),
        ("single", {"n": str(upper)}, "-7.25"), ("error-single", {"n": str(upper)}, "1690 (22003)"),
    ])
    for target, minimum, maximum in [
            ("int8", -128, 127), ("uint8", 0, 255), ("int16", -32768, 32767),
            ("uint16", 0, 65535), ("int32", -(2**31), 2**31-1), ("uint32", 0, 2**32-1)]:
        defaults = "defaults-" + target
        cases.extend([
            (defaults, {"n": minimum}, str(minimum)), (defaults, {"n": maximum}, str(maximum)),
            (defaults, {"n": minimum-1}, "11"), (defaults, {"n": maximum+1}, "11"),
            (defaults, {"n": "invalid"}, "11"), (defaults, {}, "7"), (defaults, {"n": None}, "NULL"),
            (defaults, None, "NULL"), (defaults, {"n": 1.5}, "2"),
            ("null-" + target, {"n": maximum+1}, "NULL"),
            ("error-" + target, {"n": maximum+1}, "1690 (22003)"),
        ])
    temporal = {
        "date": ("2001-02-03", "2004-05-06", "2024-02-29", "0000-00-00"),
        "time": ("01:02:03.444555", "20:15:30.111222", "23:59:59.999999", "-00:00:00.000001"),
        "stamp": ("2001-02-03 01:02:03.444555", "2004-05-06 20:15:30.111222",
                  "2024-02-29 23:59:59.999999", "9999-12-31 23:59:59.500000")
    }
    for name, (missing, invalid, accepted, outside) in temporal.items():
        cases.extend([
            (name + "-bound", {}, missing), (name + "-bound", {"n": "bad"}, invalid),
            (name + "-bound", {"n": outside}, invalid), (name + "-bound", {"n": accepted}, accepted),
            (name + "-bound", {"n": None}, "NULL"), (name + "-bound", None, "NULL"),
            (name + "-missing-error", {}, "3966 (22035)"), (name + "-missing-error", {"n": outside}, invalid),
            (name + "-conversion-error", {}, missing), (name + "-conversion-error", {"n": outside}, "1690 (22003)"),
            (name + "-conversion-error", {"n": "bad"}, "1690 (22003)"),
            (name + "-conversion-error", {"n": None}, "NULL")])

    cases.append(("date-bound", b'{"n":', "3141 (22032)"))

    integers = {
        "int8": (-128, 127), "uint8": (0, 255), "int16": (-32768, 32767), "uint16": (0, 65535),
        "int32": (-2**31, 2**31 - 1), "uint32": (0, 2**32 - 1),
        "int64": (-2**63, 2**63 - 1), "uint64": (0, 2**64 - 1)
    }
    for name, (low, high) in integers.items():
        cases.extend([
            (name + "-bound", {}, str(low)), (name + "-bound", {"n": low}, str(low)),
            (name + "-bound", {"n": high}, str(high)), (name + "-bound", {"n": low - 1}, str(high)),
            (name + "-bound", {"n": str(high + 1)}, str(high)), (name + "-bound", {"n": 1.5}, "2"),
            (name + "-bound", {"n": "invalid"}, str(high)), (name + "-bound", {"n": None}, "NULL"),
            (name + "-bound", None, "NULL"), (name + "-missing-error", {}, "3966 (22035)"),
            (name + "-conversion-error", {"n": high + 1}, "1690 (22003)"),
            (name + "-conversion-error", {"n": "bad"}, "1690 (22003)")])

    decimals = {
        "dec5": ("1.25", "7.50", "999.99", "999.994", "999.995", "decimal(5,2)"),
        "dec28": ("1.1250", "7.2500", "999999999999999999999999.9999",
                  "999999999999999999999999.99994", "999999999999999999999999.99995", "decimal(28,4)"),
        "dec2": ("0.12", "0.57", "0.99", "0.994", "0.995", "decimal(2,2)")
    }
    for name, (missing, invalid, edge, inside, outside, _) in decimals.items():
        for suffix in ("", "-bound"):
            cases.extend([(name + suffix, {}, missing), (name + suffix, {"n": inside}, edge),
                          (name + suffix, {"n": outside}, invalid), (name + suffix, {"n": "-" + outside}, invalid),
                          (name + suffix, {"n": None}, "NULL"), (name + suffix, None, "NULL")])
        cases.extend([(name + "-null", {"n": outside}, "NULL"), (name + "-default-null", {"n": outside}, "NULL"),
                      (name + "-error", {"n": outside}, "1690 (22003)"), (name + "-error", {}, "3966 (22035)"),
                      (name + "-conversion-error", {"n": outside}, "1690 (22003)"),
                      (name + "-missing-error", {}, "3966 (22035)")])
    cases.extend([("dec5", {"n": 999.995}, "7.50"), ("dec5-bound", {"n": -999.995}, "7.50"),
                  ("dec5", {"n": 12.345}, "12.35"), ("dec28", {"n": "123456789012345678901234.5678"}, "123456789012345678901234.5678")])

    floating = {"single": ("-1.5", "-7.25"), "double": ("-1.5", "-7.25")}
    for name, (missing, invalid) in floating.items():
        cases.extend([
            (name + "-bound", {}, missing), (name + "-bound", {"n": "invalid"}, invalid),
            (name + "-bound", {"n": str(upper)}, invalid), (name + "-bound", {"n": None}, "NULL"),
            (name + "-bound", None, "NULL"), (name + "-bound", {"n": "1e-999999999999999999"}, "0"),
            (name + "-missing-error", {}, "3966 (22035)"), (name + "-missing-error", {"n": str(upper)}, invalid),
            (name + "-conversion-error", {}, missing), (name + "-conversion-error", {"n": str(upper)}, "1690 (22003)"),
            (name + "-conversion-error", {"n": "bad"}, "1690 (22003)")])
    cases.extend([("double-bound", {"n": str(upper - 1)}, "1.7976931348623157e308"),
                  ("double-bound", {"n": "5e-324"}, "5e-324"), ("double-bound", {"n": "-1e-999999999999999"}, "-0"),
                  ("single-bound", {"n": "1e39"}, "-7.25"), ("single-conversion-error", {"n": "1e39"}, "1690 (22003)"),
                  ("single-bound", {"n": "1.00000011920928955078125"}, "1.0000001192092896"),
                  ("single-bound", {"n": "1.401298464324817e-45"}, "1.401298464324817e-45"),
                  ("single-bound", {"n": "-1e-999999999999999"}, "-0")])

    # Raw JSON digits and a JSON string with the same characters have different
    # integer conversion rules. An unrelated large exponent must not prevent a hit.
    cases.extend([
        ("ordinary", b'{"n":1.5}', "2"), ("ordinary", {"n": "1.5"}, "NULL"),
        ("uint64-bound", b'{"n":18446744073709551615}', "18446744073709551615"),
        ("dec28", b'{"n":18446744073709551615}', "18446744073709551615.0000"),
        ("dec28-bound", b'{"n":1234567890123456789012.56785}', "1234567890123456789012.5679"),
        ("dec28-bound", b'{"n":-1234567890123456789012.56785}', "-1234567890123456789012.5679"),
        ("dec5-bound", b'{"n":1e-999}', "0.00"),
        ("double-bound", b'{"n":1e309}', "-7.25"), ("double-null", b'{"n":1e309}', "NULL"),
        ("double-bound", b'{"other":1e309,"n":7}', "7"), ("double-bound", {"n": "~1e309"}, "-7.25"),
        ("double-bound", b'{"n":', "3141 (22032)"),
    ])

    cases.extend([
        ("chain-member-decimal", b'{"inner":{"amount":18446744073709551615}}', "18446744073709551615.0000"),
        ("chain-member-decimal", b'{"inner":[{"amount":1234567890123456789012.56785}],"unused":1e309}', "1234567890123456789012.5679"),
        ("chain-member-float", b'{"inner":{"amount":1e309}}', "-7.25"),
        ("chain-member-float", {"inner": {"amount": "~17"}}, "-7.25"),
        ("chain-index-decimal", b'{"items":[{"amount":-1234567890123456789012.56785}]}', "-1234567890123456789012.5679"),
        ("chain-index-float", b'{"items":[{"amount":7},{"amount":1e309}]}', "7"),
        ("chain-index-float", {"items": []}, "-7.25"),
        ("chain-all-decimal", {"items": [{"amount": 7}, {"amount": 7}]}, "-7.2500"),
        ("chain-all-decimal", {"items": []}, "-5.5000"),
        ("chain-all-decimal", {"items": [{"amount": None}]}, "NULL"),
    ])

    values_by_type = temporal | integers | decimals | floating

    def parameters(label):
        name, _, suffix = label.partition("-")
        if name not in values_by_type or suffix not in {"bound", "missing-error", "conversion-error"}:
            return "", "@doc"
        missing, invalid = values_by_type[name][:2]
        setup = f"SET @e='{missing}', @r='{invalid}'; "
        values = {"bound": "@e,@r,@doc", "missing-error": "@r,@doc", "conversion-error": "@e,@doc"}
        return setup, values[suffix]

    for label, document, expected in cases:
        select = (directory / ("mysql-json-value-" + label + ".sql")).read_text()
        query = "CONVERT(0x" + select.encode().hex() + " USING utf8mb4)"
        encoded = document if isinstance(document, bytes) else json.dumps(document).encode()
        payload = "NULL" if document is None else "CONVERT(0x" + encoded.hex() + " USING utf8mb4)"
        setup, arguments = parameters(label)
        script = (setup + "SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; "
                  "SET @stmt=" + query + ", @doc=" + payload + "; PREPARE j FROM @stmt; "
                  "EXECUTE j USING " + arguments + "; DEALLOCATE PREPARE j;")
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                text=True, input=script, capture_output=True, env=env)
        if expected in {"1690 (22003)", "3141 (22032)", "3966 (22035)", "3967 (22034)"}:
            assert result.returncode and expected in result.stderr, (label, result.stderr)
        else:
            assert result.returncode == 0 and result.stdout.strip() == expected, (label, document, expected, result.stdout, result.stderr)
    wire_types = [("ordinary", "bigint"), ("single", "double"), ("double", "double"), ("date", "date"), ("time", "time(6)"), ("stamp", "datetime(6)")]
    wire_types += [("defaults-" + target, "bigint unsigned" if target.startswith("u") else "bigint")
                   for target in ("int8", "uint8", "int16", "uint16", "int32", "uint32")]
    wire_types += [("date-bound", "date"), ("time-bound", "time(6)"), ("stamp-bound", "datetime(6)")]
    wire_types += [(name + "-bound", "bigint unsigned" if name.startswith("u") else "bigint") for name in integers]
    wire_types += [(name + suffix, spec[-1]) for name, spec in decimals.items() for suffix in ("", "-bound")]
    wire_types += [(name + "-bound", "double") for name in floating]
    for label, sql_type in wire_types:
        setup, arguments = parameters(label)
        selected = (directory / ("mysql-json-value-" + label + ".sql")).read_text()
        create = "CREATE TEMPORARY TABLE korda_json_value_metadata AS " + selected + " AS extracted"
        script = (setup + "SET @cmd=CONVERT(0x" + create.encode().hex() +
                  " USING utf8mb4), @doc='{}'; PREPARE j FROM @cmd; EXECUTE j USING " + arguments + "; "
                  "SHOW COLUMNS FROM korda_json_value_metadata;")
        metadata = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], check=True,
                                  text=True, input=script, capture_output=True, env=env).stdout.strip().split("\t")
        assert metadata[:3] == ["extracted", sql_type, "YES"], metadata
    single = (directory / "mysql-json-value-single.sql").read_text()
    def prepared(sql, document):
        payload = json.dumps(document).encode().hex()
        script = ("SET @cmd=CONVERT(0x" + sql.encode().hex() + " USING utf8mb4), "
                  "@doc=CONVERT(0x" + payload + " USING utf8mb4); PREPARE j FROM @cmd; EXECUTE j USING @doc;")
        return subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], check=True,
                              text=True, input=script, capture_output=True, env=env).stdout.strip()

    assert prepared("SELECT CAST((" + single + ") AS SIGNED)", {"n": 16777217}) == "16777216"
    # Resolve the input against an enclosing relation even if its alias matches the writer's local alias.
    def outer_number(sql, reference):
        source = "CONVERT(? USING utf8mb4)"
        assert sql.count(source) == 1
        return sql.replace(source, f"CONVERT({reference} USING utf8mb4)")

    correlated = "SELECT (" + outer_number(single, "j.doc") + ") FROM (SELECT CAST(? AS JSON) AS doc) AS j"
    assert prepared(correlated, {"n": 3.5}) == "3.5"
    wide = (directory / "mysql-json-value-double.sql").read_text()
    for alias, column in (("d", "doc"), ("j", "v"), ("s", "sig")):
        parent = f"SELECT (" + outer_number(wide, f"`{alias}`.`{column}`") + f") FROM (SELECT CAST(? AS JSON) AS `{column}`) AS `{alias}`"
        value = prepared(parent, {"n": str(upper)})
        assert value == "-7.25", (alias, column, value)
    # ALLOW_INVALID_DATES is compatible with the pinned profile. A literal calendar error
    # must still select ON ERROR when the server accepts the invalid DATE value internally.
    date_sql = (directory / "mysql-json-value-date.sql").read_text()
    for token in ("2023-02-29", "2024-04-31"):
        mode_sql = "SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ALLOW_INVALID_DATES'); "
        script = mode_sql + date_sql.replace("?", "JSON_OBJECT('n','" + token + "')") + ";"
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], text=True, input=script,
                                capture_output=True, env=env, check=True)
        assert result.stdout.strip() == "9999-12-31", (token, result.stdout)
    for label, token, expected in (("date", "0000-00-00", "9999-12-31"), ("time", "-00:00:00.000001", "23:59:59.999999")):
        temporal_sql = (directory / ("mysql-json-value-" + label + ".sql")).read_text()
        correlated = "SELECT (" + temporal_sql.replace("CAST(? AS JSON)", "CAST(j.v AS JSON)", 1) + ") FROM (SELECT CAST(? AS JSON) AS v) AS j"
        assert prepared(correlated, {"n": token}) == expected
    # MySQL binary JSON rejects this syntactically valid number before reading $.n.
    # The Korda text-input conversion above assigns the requested ON ERROR outcome.
    native_doc = subprocess.run([*client, "--batch", "-e", """SELECT CAST('{"n":1e309}' AS JSON)"""],
                                text=True, capture_output=True, env=env)
    assert native_doc.returncode and "3141 (22032)" in native_doc.stderr, native_doc.stderr
    # MySQL's native FLOAT conversion silently substitutes zero at this boundary.
    native = "SELECT JSON_VALUE(CAST(? AS JSON), '$.n' RETURNING FLOAT DEFAULT '7.25' ON ERROR)"
    assert prepared(native, {"n": 1e39}) == "0"
    print(f"MySQL 8.4 returned or rejected {len(cases)} prepared numeric and temporal JSON_VALUE cases.")
