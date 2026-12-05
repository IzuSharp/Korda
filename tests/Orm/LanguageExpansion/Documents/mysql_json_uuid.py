"""Compare the conditional UUID result, selected defaults and the stored path on two MySQL-family engines."""
import json
import subprocess

EMPTY = "22222222-2222-2222-2222-222222222222"
ERROR = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"
UUID = "a0eebc99-9c0b-4ef8-bb6d-6bb9bd380a11"


def cases():
    digits = UUID.replace("-", "")
    groups = [digits[i:i + 4] for i in range(0, 32, 4)]
    words = [UUID, UUID.upper(), digits, "{" + UUID + "}", "{" + digits + "}",
             "-".join(groups), groups[0] + "-" + "".join(groups[1:])]
    invalid = [UUID + " ", " " + UUID, "{ " + UUID + "}", digits + "-", "-" + digits,
               digits[:2] + "-" + digits[2:], digits[:4] + "--" + digits[4:], digits[:-1], digits + "a",
               "z" + digits[1:], "Ａ" + digits[1:], "{" + UUID, UUID + "}", UUID + "\n", UUID + "\0"]
    for value in words + invalid:
        yield json.dumps({"v": value}), UUID if value in words else ERROR, ERROR
    for value in (True, 0, {}, [], [UUID]):
        yield json.dumps({"v": value}), ERROR, ERROR
    for number, result in (("12345678901234567890123456789012", "12345678-9012-3456-7890-123456789012"),
                           ("1e31", "10000000-0000-0000-0000-000000000000"),
                           ("1.234e31", "12340000-0000-0000-0000-000000000000"),
                           ("12345678901234567890123456789012.0", ERROR), ("1e32", ERROR), ("0e31", ERROR),
                           ("-10000000000000000000000000000000", ERROR)):
        yield '{"v":' + number + '}', result, result
    yield '{"v":null}', None, ERROR
    yield '{}', EMPTY, EMPTY
    yield None, None, None


def verify(client, directory, family, env=None):
    commands = ["SET NAMES utf8mb4", "CREATE TEMPORARY TABLE uuid_rows(payload LONGTEXT,selector TEXT)",
                "SET @selector='$.v', @missing='" + EMPTY + "', @invalid='" + ERROR + "'"]
    expected = []
    for source in ("fixed", "bound", "stored"):
        for shape in ("value", "query", "conditional", "wrapped"):
            file = directory / f"{family}-uuid-{source}-{shape}"
            sql = file.with_suffix(".sql").read_text()
            arguments = file.with_suffix(".arguments").read_text()
            commands.extend(("SET @statement=CONVERT(0x" + sql.encode().hex() + " USING utf8mb4)", "PREPARE q FROM @statement"))
            for document, scalar, query in cases():
                encoded = "NULL" if document is None else "CONVERT(0x" + document.encode().hex() + " USING utf8mb4)"
                commands.append("SET @doc=" + encoded)
                if source == "stored":
                    commands.extend(("DELETE FROM uuid_rows", "INSERT INTO uuid_rows VALUES(@doc,@selector)"))
                commands.append("EXECUTE q USING " + arguments)
                result = scalar if shape == "value" else query
                if shape == "wrapped" and result not in (None, EMPTY):
                    result = ERROR
                expected.append((source, shape, document, result))
            commands.append("DEALLOCATE PREPARE q")
    answer = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], env=env, text=True,
                            input=";\n".join(commands) + ";\n", capture_output=True)
    assert answer.returncode == 0, (family, len(answer.stdout.splitlines()), answer.stderr[-1500:])
    for row, actual in zip(expected, answer.stdout.splitlines(), strict=True):
        assert actual == ("NULL" if row[3] is None else row[3]), (family, row, actual)
    return len(expected)
