"""Run prepared JSON_VALUE varchar assignments against the PostgreSQL character semantics."""

import subprocess


def verify(client, directory, family, env):
    # Source scalars are written in their PostgreSQL text representation.
    # A missing member, a non-scalar, JSON null and SQL NULL have separate outcomes.
    documents = [
        ('{"s":"abc"}', "abc"), ('{"s":"abc  "}', "abc  "), ('{"s":"ab "}', "ab "),
        ('{"s":"ab  "}', "ab  "), ('{"s":"abcx"}', "abcx"), ('{"s":"x🚀ab"}', "x🚀ab"),
        ('{"s":"🚀🚀 "}', "🚀🚀 "), ('{"s":"ab\u00a0 "}', "ab\u00a0 "), ('{"s":"  "}', "  "),
        ('{"s":true}', "t"), ('{"s":"true"}', "true"), ('{"s":false}', "f"),
        ('{"s":null}', None), ('{"s":[1]}', None), ('{"s":1.20}', "1.20"),
        ('{"s":1.2300e-5}', "0.000012300"), ('{}', None), (None, None),
    ]
    outcomes = [("null", None, None), ("value", "a", "cd"), ("value", "long", "wide"),
                ("value", "xy   ", "pq   "), ("value", None, None), ("raise", None, None)]
    expected = []
    statements = ["SET NAMES utf8mb4;", "SET @path='$.s';"]

    def arg(value):
        return "NULL" if value is None else "CONVERT(0x" + value.encode().hex() + " USING utf8mb4)"

    for width in (1, 2, 3, 8):
        for path in ("bound", "fixed"):
            for policy, missing, invalid in outcomes:
                name = f"{family}-varchar-{width}-{path}-{policy}"
                sql = (directory / (name + ".sql")).read_text()
                arguments = (directory / (name + ".arguments")).read_text()
                statements.append(f"SET @stmt={arg(sql)}; PREPARE q FROM @stmt;")
                for document, raw in documents:
                    fallback = document == "{}" or document == '{"s":[1]}' or raw is not None and len(raw.rstrip(" ")) > width
                    value = (missing if document == "{}" else invalid) if fallback else raw
                    throws = fallback and policy == "raise" or value is not None and len(value.rstrip(" ")) > width
                    result = "ERROR" if throws else "NULL" if value is None else value[:width].encode().hex().upper()
                    case = str(len(expected))
                    statements.append(f"SELECT '#{case}'; SET @doc={arg(document)}, @missing={arg(missing)}, @invalid={arg(invalid)};")
                    statements.append(f"EXECUTE q USING {arguments};")
                    expected.append((name, document, result, len(statements)))
                statements.append("DEALLOCATE PREPARE q;")

    proc = subprocess.run([*client, "--force", "--batch", "--skip-column-names"], input="\n".join(statements),
                          text=True, capture_output=True, env=env)
    rows = proc.stdout.splitlines()
    pos = 0
    errors = [line for line in proc.stderr.splitlines() if line.startswith("ERROR ")]
    for i, (name, doc, value, line) in enumerate(expected):
        assert rows[pos] == f"#{i}", (family, name, doc, rows[pos:pos + 2], proc.stderr[-800:])
        pos += 1
        if value == "ERROR":
            matches = [error for error in errors if f"at line {line}:" in error]
            # Explicit ERROR raises the native missing/non-scalar diagnostic or
            # cardinality error. A failing varchar assignment raises the latter.
            code = "1242"
            if name.endswith("-raise"):
                if family == "MySql":
                    code = "3665" if doc == "{}" else "3666"
                else:
                    code = "4176" if doc == "{}" else "4178"
            assert len(matches) == 1 and matches[0].split()[1] == code, (family, name, doc, code, matches)
            errors.remove(matches[0])
        else:
            assert pos < len(rows) and rows[pos] == value, (family, name, doc, value, rows[pos:pos + 1], proc.stderr[:300])
            pos += 1
    assert not errors and pos == len(rows), (errors[:2], rows[pos:pos + 2])
    return len(expected)
