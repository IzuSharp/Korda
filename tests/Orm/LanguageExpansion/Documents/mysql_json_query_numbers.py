"""Execute fixed JSON_QUERY numeric result shapes and wrappers against the two MySQL-family servers."""
from decimal import Decimal, ROUND_HALF_UP, localcontext
import subprocess

RANGES = {
    "int8": (-128, 127), "uint8": (0, 255), "int16": (-32768, 32767), "uint16": (0, 65535),
    "int32": (-(2**31), 2**31 - 1), "uint32": (0, 2**32 - 1), "int64": (-(2**63), 2**63 - 1),
    "uint64": (0, 2**64 - 1), "decimal": (Decimal("-99999.99"), Decimal("99999.99"))
}
# An explicit form separates a missing item, a present JSON null, and an SQL NULL document.
ITEMS = ("7", "-7", "0", "1.5", "-1.5", "7e0", "7.0", "1.000e3", "1.000e2", "100e-1", "7.00e1",
         "9.995", "-9.995", "99999.995", "1e309", "0e-99", "18446744073709551615", '"7"', '"~7"',
         "true", "false", "null", "[]", "[7]", "{}")


def expected(target, token, mode):
    if mode == "unconditional" or token.startswith(('"', "{", "[")) or token in ("true", "false", "null"):
        return Decimal(19)
    number = Decimal(token)
    if target != "decimal" and number.as_tuple().exponent < 0:
        return Decimal(19)
    with localcontext() as ctx:
        ctx.prec = max(len(number.as_tuple().digits), number.adjusted() + 3, 40)
        if target == "decimal":
            number = number.quantize(Decimal(".01"), rounding=ROUND_HALF_UP)
    lo, hi = RANGES[target]
    return number if lo <= number <= hi else Decimal(19)


def prepared(client, sql, inputs, family, label, env):
    commands = [f"SET @statement=CONVERT(0x{sql.encode().hex()} USING utf8mb4); PREPARE q FROM @statement;"]
    for document, _ in inputs:
        raw = "NULL" if document is None else "CONVERT(0x" + document.encode().hex() + " USING utf8mb4)"
        commands.append(f"SET @d={raw}; EXECUTE q USING @d;")
    run = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input="\n".join(commands),
                         text=True, capture_output=True, env=env)
    if run.returncode:
        raise AssertionError((family, label, run.stderr.splitlines()[-1]))
    for (document, want), result in zip(inputs, run.stdout.splitlines(), strict=True):
        value = None if result == "NULL" else Decimal(result)
        assert value == want, (family, label, document, value, want)
    return len(inputs)


def verify(client, family, directory, env=None):
    count = 0
    label = "MySql" if family == "mysql" else "MariaDb"
    for target in RANGES:
        for mode in ("default", "without", "conditional", "unconditional"):
            source = directory / f"{label}-query-number-{target}-{mode}.sql"
            inputs = [('{"n":' + t + "}", expected(target, t, mode)) for t in ITEMS]
            low, high = RANGES[target]
            for t in (str(low - 1), str(low), str(high), str(high + 1)):
                inputs.append(('{"n":' + t + "}", expected(target, t, mode)))
            inputs.extend([("{}", Decimal(17)), (None, None), ('[{"n":7},{"n":8}]', Decimal(19)),
                           ('[{"x":1},{"n":7}]', Decimal(19 if mode == "unconditional" else 7))])
            count += prepared(client, source.read_text(), inputs, family, target + "/" + mode, env)
    for selector, samples in {
        "root": [("7", 7), ("7.0", 19), ("null", 19), ("[7]", 19), (None, None)],
        "first": [("[7,8]", 7), ("[]", 17), ("7", 7), ("[7.0]", 19)],
        "wild": [("[7]", 7), ("[7,8]", 19), ("[]", 17), ("7", 7)],
        "nested": [('{"n":[{"v":8}]}', 8), ('{"n":[]}', 17), ('{"n":[{"v":"8"}]}', 19)],
        "strict": [('{"n":7}', 7), ("{}", 19), ("[7]", 19), (None, None)],
        "terminal-wild": [('{"n":[7]}', 7), ('{"n":[7,8]}', 19), ('{"n":[]}', 17)],
    }.items():
        sql = (directory / f"{label}-query-number-path-{selector}.sql").read_text()
        count += prepared(client, sql, samples, family, selector, env)
    print(f"{label} verified {count} numeric JSON_QUERY values, wrappers and outcome branches.")
