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
    for label, document, expected in cases:
        select = (directory / ("mysql-json-value-" + label + ".sql")).read_text()
        query = "CONVERT(0x" + select.encode().hex() + " USING utf8mb4)"
        payload = "NULL" if document is None else "CONVERT(0x" + json.dumps(document).encode().hex() + " USING utf8mb4)"
        script = ("SET SESSION sql_mode='NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY'; "
                  "SET @stmt=" + query + ", @doc=" + payload + "; PREPARE j FROM @stmt; "
                  "EXECUTE j USING @doc; DEALLOCATE PREPARE j;")
        result = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"],
                                text=True, input=script, capture_output=True, env=env)
        if label.startswith("error-"):
            assert result.returncode and expected in result.stderr, (label, result.stderr)
        else:
            assert result.returncode == 0 and result.stdout.strip() == expected, (label, result.stdout, result.stderr)
    wire_types = [("ordinary", "bigint"), ("single", "double")]
    wire_types += [("defaults-" + target, "bigint unsigned" if target.startswith("u") else "bigint")
                   for target in ("int8", "uint8", "int16", "uint16", "int32", "uint32")]
    for label, sql_type in wire_types:
        selected = (directory / ("mysql-json-value-" + label + ".sql")).read_text()
        create = "CREATE TEMPORARY TABLE korda_json_value_metadata AS " + selected + " AS extracted"
        script = ("SET @cmd=CONVERT(0x" + create.encode().hex() +
                  " USING utf8mb4), @doc='{}'; PREPARE j FROM @cmd; EXECUTE j USING @doc; "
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
    correlated = "SELECT (" + single.replace("?", "j.doc") + ") FROM (SELECT CAST(? AS JSON) AS doc) AS j"
    assert prepared(correlated, {"n": 3.5}) == "3.5"
    # MySQL's native FLOAT conversion silently substitutes zero at this boundary.
    native = "SELECT JSON_VALUE(CAST(? AS JSON), '$.n' RETURNING FLOAT DEFAULT '7.25' ON ERROR)"
    assert prepared(native, {"n": 1e39}) == "0"
    print(f"MySQL 8.4 returned or rejected {len(cases)} prepared integer and FLOAT JSON_VALUE cases.")
