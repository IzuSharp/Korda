"""Generate executable comparisons for the four fixed-row operand shapes in the pinned catalogue."""

import argparse
import json
import re
from pathlib import Path

ALIASES = {"eq": "equal", "ne": "notEqual", "le": "lessOrEqual", "lt": "lessThan", "ge": "greaterOrEqual", "gt": "greaterThan"}
FAMILY = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/N01.json"
# The abbreviated upstream names forward to the corresponding long form in RowImplN.
METHODS = {
    "compare": "Compare", "equal": "Eq", "eq": "Eq", "notEqual": "Ne", "ne": "Ne",
    "greaterThan": "Gt", "gt": "Gt", "greaterOrEqual": "Ge", "ge": "Ge",
    "lessThan": "Lt", "lt": "Lt", "lessOrEqual": "Le", "le": "Le",
    "isDistinctFrom": "IsDistinctFrom", "isNotDistinctFrom": "IsNotDistinctFrom",
}
OPERANDS = ("Row", "Record", "Raw", "Fields")
# Null in a final component makes ordinary equality/order unknown. A WHERE clause
# then returns no row. Null-safe comparisons retain their two-valued results.
TRUTH = {
    "Eq": (0, 1, 0, 0, 0), "Ne": (1, 0, 1, 0, 0),
    "Lt": (1, 0, 0, 0, 0), "Le": (1, 1, 0, 0, 0),
    "Gt": (0, 0, 1, 0, 0), "Ge": (0, 1, 1, 0, 0),
    "IsDistinctFrom": (1, 0, 1, 1, 0), "IsNotDistinctFrom": (0, 1, 0, 0, 1),
}


def cases():
    declarations = json.loads(FAMILY.read_bytes())["Signatures"]
    by_signature = {(row["DeclaringType"], row["Signature"]): row for row in declarations}
    for source in declarations:
        owner = re.fullmatch(r"org\.jooq\.Row(\d+)", source["DeclaringType"])
        if not owner or source["OperationId"] != "row.compare":
            continue
        degree = int(owner[1])
        name, arguments = re.fullmatch(r"Condition (\w+)\((.*)\)", source["Signature"]).groups()
        if name in ALIASES:
            canonical = source["Signature"].replace("Condition " + name + "(", "Condition " + ALIASES[name] + "(", 1)
            target = by_signature[source["DeclaringType"], canonical]
            if (source["Disposition"] != "alias" or target["Disposition"] != "accepted"
                    or source["CSharpMethods"] != target["CSharpMethods"] or target["Id"] not in source["DispositionReason"]):
                raise ValueError(f"Wrong upstream comparison alias {source['Id']}")
        elif source["Disposition"] != "accepted":
            raise ValueError(f"Missing primary comparison disposition for {source['Id']}")
        arguments = arguments.removeprefix("Comparator comparator, ")
        shape = next((k for k, start in (("Row", "Row"), ("Record", "Record"), ("Raw", "T1 "), ("Fields", "Field<"))
                      if arguments.startswith(start)), None)
        if shape is None:
            raise ValueError(source["Id"])
        method, = source["CSharpMethods"]
        params = method["Parameters"]
        expected = ["left"] + (["comparison"] if name == "compare" else [])
        if shape in {"Row", "Record"}:
            expected.append("right")
            prefix = "Korda.Orm.RowExpression`" if shape == "Row" else "Korda.Orm.Row`"
            if not params[-1]["Type"].startswith(prefix + str(degree) + "<"):
                raise ValueError(source["Id"])
        else:
            expected.extend(("v" if shape == "Raw" else "f") + str(i) for i in range(1, degree + 1))
        owner = ("Korda.Orm.RowOperations" if METHODS[name] in {"Eq", "Ne", "Lt", "Le", "Gt", "Ge"} and shape in {"Row", "Record"}
                 else "Korda.Orm.ExtendedRowOperations")
        generic = f"`{degree}<" + ",".join("!!" + str(i) for i in range(degree)) + ">"
        types = ["Korda.Orm.RowExpression" + generic] + (["Korda.Orm.ComparisonKind"] if name == "compare" else [])
        if shape in {"Row", "Record"}:
            types.append(("Korda.Orm.RowExpression" if shape == "Row" else "Korda.Orm.Row") + generic)
        elif shape == "Raw":
            types.extend("!!" + str(i) for i in range(degree))
        else:
            types.extend("Korda.Orm.Field`1<!!" + str(i) + ">" for i in range(degree))
        if (method["DeclaringType"] != owner or method["MethodName"] != METHODS[name]
                or method["ReturnType"] != "Korda.Orm.Condition" or [p["Type"] for p in params] != types
                or method["GenericArity"] != degree or [p["Name"] for p in params] != expected):
            raise ValueError(source["Id"])
        yield degree, shape, name, method["MethodName"], source["Id"]


def verify_aliases(upstream):
    sources = range(1, 23)
    for degree in sources:
        path = upstream / f"jOOQ/src/main/java/org/jooq/impl/RowImpl{degree}.java"
        code = path.read_text()
        for alias, target in ALIASES.items():
            implementations = re.findall(r"public final Condition " + alias + r"\(([^)]*)\)\s*\{\s*return ([^;]*);\s*\}", code)
            for shape, first_type in (("Row", f"Row{degree} "), ("Record", f"Record{degree} "), ("Raw", "T1 "), ("Fields", "Field ")):
                candidates = [(p, body) for p, body in implementations if p.startswith(first_type)]
                if len(candidates) != 1:
                    raise ValueError(f"Missing {path.name} {alias} {shape} alias")
                parameters, body = candidates[0]
                names = [part.strip().split()[-1] for part in parameters.split(",")]
                if body != target + "(" + ", ".join(names) + ")":
                    raise ValueError(f"{path.name} {alias} {shape} did not forward its complete original argument list")


def write(directory, degrees):
    directory.mkdir(parents=True, exist_ok=True)
    inventory = list(cases())
    for degree in degrees:
        rows = {(shape, method) for n, shape, _, method, _ in inventory if n == degree}
        if len(rows) != len(OPERANDS) * (len(TRUTH) + 1):
            raise ValueError(f"Missing operands or comparison operators for degree {degree}")
        methods = []
        checks = []
        # The initial columns compare equal. The final difference must decide every
        # ordering test. The raw record holds values, while SQL rows hold fields.
        prefix = [f"(int?){80 + i}" for i in range(1, degree)]
        lv = [*prefix, "left"]
        if degree > 1:
            lv[0] = "(int?)leading"
        rv = [*prefix, "right"]
        def fields(values):
            return ", ".join("Sql.Value(" + x + ", SqlTypes.NullableInt32)" for x in values)
        left = "Sql.Row(" + fields(lv) + ")"
        operands = {"Row": "Sql.Row(" + fields(rv) + ")", "Fields": fields(rv), "Raw": ", ".join(rv),
                    "Record": "new Row<" + ", ".join(["int?"] * degree) + ">(" + ", ".join(rv) + ")"}
        for shape, method in sorted(rows):
            op = "Lt" if method == "Compare" else method
            args = ("ComparisonKind.Lt, " if method == "Compare" else "") + operands[shape]
            name = method + shape
            leading = ", int leading = 81" if degree > 1 else ""
            methods.append(f"    internal static int {name}(int? left, int? right, OrmSession s{leading}) => "
                           f"Sql.Select(Sql.One()).Where({left}.{method}({args})).FirstOrDefault(s);")
            operands_to_try = [("3", "7"), ("7", "7"), ("7", "3"), ("null", "2"), ("null", "null")]
            calls = [f"{{0}}.{name}({a}, {b}, s) != {expected}"
                     for (a, b), expected in zip(operands_to_try, TRUTH[op], strict=True)]
            if degree > 1:
                # A difference in the first field dominates a contrary final comparison,
                # including a trailing SQL NULL.
                calls.extend([f"{{0}}.{name}(7, 3, s, 80) != {TRUTH[op][0]}",
                              f"{{0}}.{name}(null, 7, s, 82) != {TRUTH[op][2]}"])
            checks.append("        if (" + " || ".join(calls) + f') throw new System.Exception("Row{degree}.{name}");')
        source = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
        for mode in ("Compiled", "Original"):
            if mode == "Original":
                source.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Check ordinary row comparison semantics.")]')
            source.extend([f"internal static class {mode}RowComparisons{degree}", "{", *methods, "}"])
        source.extend([f"internal static class CheckRowComparisons{degree}", "{", "    internal static void Run(OrmSession s)", "    {"])
        for mode in ("Compiled", "Original"):
            source.extend(check.format(f"{mode}RowComparisons{degree}") for check in checks)
        source.extend(["    }", "}"])
        (directory / f"RowComparisons{degree:02}.cs").write_text("\n".join(source) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--upstream", type=Path, help="verify every direct alias in the pinned RowImpl implementations")
    args = parser.parse_args()
    if args.upstream:
        verify_aliases(args.upstream)
    write(args.directory, range(1, 23))
