"""Execute fixed JSON_QUERY numeric result shapes and wrappers against the two MySQL-family servers."""
from decimal import Decimal, ROUND_HALF_UP, localcontext
from fractions import Fraction
import math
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


def prepared(client, sql, inputs, family, label, env, decode=Decimal):
    commands = [f"SET @statement=CONVERT(0x{sql.encode().hex()} USING utf8mb4); PREPARE q FROM @statement;"]
    for document, _ in inputs:
        raw = "NULL" if document is None else "CONVERT(0x" + document.encode().hex() + " USING utf8mb4)"
        commands.append(f"SET @d={raw}; EXECUTE q USING @d;")
    run = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input="\n".join(commands),
                         text=True, capture_output=True, env=env)
    if run.returncode:
        raise AssertionError((family, label, run.stderr.splitlines()[-1]))
    for (document, want), result in zip(inputs, run.stdout.splitlines(), strict=True):
        value = None if result == "NULL" else decode(result)
        assert value == want, (family, label, document, value, want)
    return len(inputs)


def binary_value(token, precision):
    decimal = Decimal(token)
    magnitude = abs(Fraction(decimal))
    if not magnitude:
        return 0.0
    minimum, maximum = (-149, 104) if precision == 24 else (-1074, 971)
    exponent = magnitude.numerator.bit_length() - magnitude.denominator.bit_length()
    if magnitude < Fraction(2) ** exponent:
        exponent -= 1
    quantum = max(minimum, min(maximum, exponent - precision + 1))
    significand = round(magnitude / Fraction(2) ** quantum)
    if not significand or quantum == maximum and significand >= 2**precision:
        return 19.0
    return math.ldexp(float(-significand if decimal < 0 else significand), quantum)


def floating_samples(bits):
    minimum, maximum = (-149, 104) if bits == 24 else (-1074, 971)
    with localcontext() as context:
        context.prec = 1500
        numbers = ["0", "-0.0", "1.25", "1e309", "1e-1000"]
        # Test the smallest subnormal, a binade transition, and the last finite
        # binary value, including ties whose deciding digit lies beyond position 800.
        for exponent in (minimum, minimum + 1, -bits + 1, -5, maximum):
            for mantissa in (0, 1, 2**(bits - 1) - 1, 2**(bits - 1), 2**bits - 1):
                halfway = Decimal(2 * mantissa + 1) * Decimal(2) ** (exponent - 1)
                for direction in (-1, 0, 1):
                    neighbor = halfway * (1 + direction * Decimal("1e-810"))
                    numbers.extend((str(neighbor), str(-neighbor)))
    samples = [('{"n":' + token + "}", binary_value(token, bits)) for token in numbers]
    samples.extend([("{}", 17.0), (None, None), ('{"n":null}', 19.0), ('{"n":"7"}', 19.0)])
    return samples


def verify_postgres(run):
    for target, bits in (("real", 24), ("double precision", 53)):
        samples = floating_samples(bits)
        rows = [f"({i},'{doc}'::jsonb)" if doc is not None else f"({i},NULL::jsonb)" for i, (doc, _) in enumerate(samples)]
        sql = ("SELECT i,CAST(json_query(d,'$.n' RETURNING " + target +
               " DEFAULT 17 ON EMPTY DEFAULT 19 ON ERROR) AS double precision) FROM (VALUES " +
               ",".join(rows) + ") AS sample(i,d) ORDER BY i")
        results = run(sql).splitlines()
        for index, ((doc, expected), line) in enumerate(zip(samples, results, strict=True)):
            i, value = line.split("|")
            actual = float(value) if value else None
            assert int(i) == index and actual == expected, (target, doc, actual, expected)
        print(f"PostgreSQL checked {len(samples)} native JSON_QUERY {target} outcomes.")


def floating(client, label, directory, env):
    count = 0
    for target, bits in (("float32", 24), ("float64", 53)):
        samples = floating_samples(bits)
        count += prepared(client, (directory / f"{label}-query-number-{target}-default.sql").read_text(),
                          samples, label, target, env, decode=float)
        for mode in ("without", "conditional", "unconditional"):
            samples = [('{"n":1.25}', 19.0 if mode == "unconditional" else 1.25), ("{}", 17.0), (None, None)]
            count += prepared(client, (directory / f"{label}-query-number-{target}-{mode}.sql").read_text(),
                              samples, label, target + "/" + mode, env, decode=float)
    return count


def error_outcomes(client, family, directory, env):
    total = 0
    for policy, samples in {
        "errors": [("{}", "empty"), ('{"n":"x"}', "invalid"), ('{"n":7}', 7), (None, None)],
        "empty-array": [("{}", "invalid"), ('{"n":7}', 7), ('{"n":"7"}', None)],
        "error-object": [('{"n":null}', "invalid"), ('{"n":7}', 7), ("{}", None)],
    }.items():
        sql = (directory / f"{family}-query-number-outcome-{policy}.sql").read_text()
        for document, want in samples:
            if want not in ("empty", "invalid"):
                total += prepared(client, sql, [(document, want)], family, policy, env, decode=float)
                continue
            raw = document.encode().hex()
            bind = f"SET @d=CONVERT(0x{raw} USING utf8mb4);"
            statement = f"SET @statement=CONVERT(0x{sql.encode().hex()} USING utf8mb4); PREPARE q FROM @statement;"
            run = subprocess.run([*client, "--batch", "--skip-column-names"], input=statement + bind + "EXECUTE q USING @d;",
                                 text=True, capture_output=True, env=env)
            code = "3966" if want == "empty" and family == "MySql" else "1690"
            if not run.returncode or ("ERROR " + code + " ") not in run.stderr:
                raise AssertionError((family, policy, document, run.returncode, run.stderr.splitlines()[-1:]))
            total += 1
    variable = "cte_max_recursion_depth" if family == "MySql" else "max_recursive_iterations"
    sql = (directory / f"{family}-query-number-float64-default.sql").read_text()
    command = (f"SET SESSION {variable}=3; SET @q=CONVERT(0x{sql.encode().hex()} USING utf8mb4);"
               "PREPARE q FROM @q; SET @d='{\"n\":1.25}'; EXECUTE q USING @d;")
    run = subprocess.run([*client, "--batch", "--skip-column-names"], input=command, text=True,
                         capture_output=True, env=env)
    markers = ("3636 (HY000)",) if family == "MySql" else ("1242 (21000)", "1931 (HY000)")
    if not run.returncode or not any(marker in run.stderr for marker in markers):
        raise AssertionError((family, "recursive budget", run.returncode, run.stdout, run.stderr.splitlines()[-1:]))
    return total + 1


def changing(client, label, directory, env):
    count = 0
    document = '{"n":7,"pairs":[7,8],"a.b":{"x":9}}'
    cases = [(document, "$.n", 7), (document, '$."a.b".x', 9), (document, "$.absent", 17),
             (document, "$.pairs[last]", 8), (document, "$.pairs[0 to last]", 19),
             (document, "$.pairs[0,0]", 19), (document, "$.pairs.size()", 2), (document, "$.n.type()", 19),
             (document, "strict $.absent", 19), ('{"n":"7"}', "$.n", 19), (None, "$.n", None)]
    for target in (*RANGES, "float32", "float64"):
        sql = (directory / f"{label}-query-number-checked-path-{target}.sql").read_text()
        cmds = [f"SET @q=CONVERT(0x{sql.encode().hex()} USING utf8mb4); PREPARE q FROM @q;"]
        for doc, path, _ in cases:
            value = "NULL" if doc is None else "CONVERT(0x" + doc.encode().hex() + " USING utf8mb4)"
            cmds.append(f"SET @d={value},@p=CONVERT(0x{path.encode().hex()} USING utf8mb4); EXECUTE q USING @d,@p;")
        run = subprocess.run([*client, "--batch", "--raw", "--skip-column-names"], input="\n".join(cmds),
                             text=True, capture_output=True, env=env)
        if run.returncode:
            raise AssertionError((label, target, run.stderr.splitlines()[-1:]))
        for (doc, path, expected), result in zip(cases, run.stdout.splitlines(), strict=True):
            assert (None if result == "NULL" else Decimal(result)) == expected, (label, target, doc, path, result, expected)
            count += 1
    return count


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
    count += floating(client, label, directory, env)
    count += error_outcomes(client, label, directory, env)
    count += changing(client, label, directory, env)
    print(f"{label} verified {count} numeric JSON_QUERY values, wrappers and outcome branches.")
