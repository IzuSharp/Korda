"""Exercise narrowed temporal JSON results and their physical column types on both engines."""

import json
import mysql_json_query_temporals
import subprocess


def verify(client, family, directory, env=None):
    mysql = family == "mysql"
    prefix = "MySql" if mysql else "MariaDb"
    missing_error = "3966 (22035)" if mysql else "1242 (21000)"
    conversion_error = "1690 (22003)" if mysql else "1242 (21000)"
    count = 0

    def encoded(value):
        return "NULL" if value is None else "CONVERT(0x" + value.encode().hex() + " USING utf8mb4)"

    for precision in range(6):
        for kind in ("time", "datetime"):
            date = kind == "datetime"
            missing = ("2001-02-03 " if date else "") + "01:02:03"
            invalid = ("2004-05-06 " if date else "") + "20:15:30"
            def fraction(digits):
                return "." + digits[:precision] if precision else ""

            valid = ("2024-02-29 " if date else "") + "12:34:56"
            edge = "9999-12-31 23:59:59" if date else "23:59:59"
            edge_fraction = "499999" if date else "999999"
            outside = "9999-12-31 23:59:59.500000" if date else "-00:00:00.000001"
            wire = kind + (f"({precision})" if precision else "")

            def execute(policy, document, expected, *, defaults=(None, None), metadata=False, error=False, mode=None):
                nonlocal count
                source = (directory / f"{prefix}-precision-{kind}{precision}-{policy}.sql").read_text()
                if metadata:
                    source = "CREATE TEMPORARY TABLE korda_temporal AS " + source + " AS v"
                payload = encoded(None if document is None else json.dumps(document))
                arguments = "@e,@r,@doc" if policy == "bound" else "@doc"
                modes = "NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY" + ("," + mode if mode else "")
                statements = (f"SET SESSION sql_mode='{modes}'; "
                              f"SET @e={encoded(defaults[0])}, @r={encoded(defaults[1])}, @doc={payload}, @q={encoded(source)}; "
                              f"PREPARE q FROM @q; EXECUTE q USING {arguments}; DEALLOCATE PREPARE q;")
                if metadata:
                    statements += " SHOW COLUMNS FROM korda_temporal;"
                actual = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=statements,
                                        text=True, capture_output=True, env=env)
                count += 1
                if error:
                    assert actual.returncode and expected in actual.stderr, (policy, document, actual.stderr)
                else:
                    assert actual.returncode == 0, (policy, document, actual.stderr)
                    result = actual.stdout.strip()
                    if metadata:
                        assert result.split("\t")[:3] == ["v", expected, "YES"], result
                    else:
                        assert result == expected, (family, kind, precision, policy, document, expected, result)

            zero = fraction("000000")
            for policy in ("fixed", "bound"):
                defaults = (missing, invalid)
                for document, expected in (({}, missing + zero), ({"n": outside}, invalid + zero),
                    ({"n": valid + ".123456"}, valid + fraction("123456")),
                    ({"n": edge + "." + edge_fraction}, edge + fraction(edge_fraction)),
                    ({"n": None}, "NULL"), (None, "NULL")):
                    execute(policy, document, expected, defaults=defaults)
                execute(policy, {}, wire, defaults=defaults, metadata=True)
            execute("bound", {}, "NULL", defaults=(None, invalid))
            execute("bound", {"n": outside}, "NULL", defaults=(missing, None))
            execute("null", {"n": outside}, "NULL")
            execute("strict", {}, missing_error, error=True)
            execute("strict", {"n": outside}, conversion_error, error=True)
            execute("strict", {"n": valid + "junk"}, conversion_error, error=True)
            execute("strict", {"n": "0000-00-00 12:34:56" if date else "24:00:00"}, conversion_error, error=True)

            if precision in (0, 3, 5):
                mode = "TIME_TRUNCATE_FRACTIONAL" if mysql else "TIME_ROUND_FRACTIONAL"
                digits = "123460" if not mysql and precision == 5 else "123456"
                execute("fixed", {"n": valid + ".123456"}, valid + fraction(digits), mode=mode)
                # MariaDB can round a valid result across the day or maximum supported instant.
                overflow = not mysql and (not date or precision != 0)
                execute("fixed", {"n": edge + "." + edge_fraction},
                        invalid + zero if overflow else edge + fraction(edge_fraction), mode=mode)
                execute("fixed", {"n": outside}, invalid + zero, mode=mode)
    if mysql:
        source = (directory / "mysql-json-value-time-bound.sql").read_text()
        script = (f"SET @e='01:02:03', @r='20:15:30', @doc='{{}}', @q={encoded(source)}; "
                  "PREPARE q FROM @q; EXECUTE q USING @e,@r,@doc;")
        actual = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input=script,
                                text=True, capture_output=True, env=env, check=True)
        assert actual.stdout.strip() == "01:02:03.000000", actual.stdout
        count += 1
    mysql_json_query_temporals.verify(client, family, directory, env)
    print(f"{prefix} verified {count} prepared temporal precision, policy and physical-column cases.")
