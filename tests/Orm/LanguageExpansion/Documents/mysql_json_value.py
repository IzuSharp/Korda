"""Run Korda's signed JSON_VALUE renderer through the MySQL 8.4 parser and binder."""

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
        ("error-on-empty", {}, "3966 (22035)"),
        ("error-on-error", {"n": "invalid"}, "1690 (22003)"),
    ]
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
    selected = (directory / "mysql-json-value-ordinary.sql").read_text()
    create = "CREATE TEMPORARY TABLE korda_json_value_metadata AS " + selected + " AS extracted"
    script = ("SET @cmd=CONVERT(0x" + create.encode().hex() +
              " USING utf8mb4), @doc='{}'; PREPARE j FROM @cmd; EXECUTE j USING @doc; "
              "SHOW COLUMNS FROM korda_json_value_metadata;")
    metadata = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], check=True,
                              text=True, input=script, capture_output=True, env=env).stdout.strip().split("\t")
    assert metadata[:3] == ["extracted", "bigint", "YES"], metadata
    print(f"MySQL 8.4 returned or rejected {len(cases)} prepared signed JSON_VALUE cases.")
