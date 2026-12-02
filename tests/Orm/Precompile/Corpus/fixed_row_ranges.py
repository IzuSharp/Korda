"""Materialize both endpoints of fixed-arity BETWEEN operations, including each staged upper bound."""
import argparse
import json
import re
from pathlib import Path

FAMILY = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/N01.json"
MODES = ("Between", "NotBetween", "BetweenSymmetric", "NotBetweenSymmetric")
SHAPES = ("Row", "Record", "Fields", "Raw")


def cases():
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        owner = re.fullmatch(r"org\.jooq\.(Row|BetweenAndStep)(\d+)", row["DeclaringType"])
        if not owner or row["OperationId"] != "row.range":
            continue
        if row["Disposition"] != "accepted":
            raise ValueError(f"Missing fixed range source admission for {row['Id']}")
        name, args = re.search(r" (\w+)\((.*)\)$", row["Signature"]).groups()
        method, = row["CSharpMethods"]
        degree = int(owner[2])
        shape = next(s for s, prefix in (("Row", "Row"), ("Record", "Record"), ("Fields", "Field<"), ("Raw", "T1 "))
                     if args.startswith(prefix))
        mode = name[0].upper() + name[1:]
        upper = owner[1] == "BetweenAndStep"
        direct = not upper and row["Signature"].startswith("Condition ")
        generic_args = ",".join(f"!!{i}" for i in range(degree))
        prefix = f"`{degree}<{generic_args}>"
        sql_row = "Korda.Orm.RowExpression" + prefix
        value_row = "Korda.Orm.Row" + prefix
        step = "Korda.Orm.RowBetweenAnd`1<" + sql_row + ">"
        owner_name = "Korda.Orm.ExtendedRowOperations"
        arity = degree
        raw = [f"!!{i}" for i in range(degree)]
        param_types = {"Row": [sql_row], "Record": [value_row], "Raw": raw,
                       "Fields": ["Korda.Orm.Field`1<" + p + ">" for p in raw]}[shape]
        expected = [step if upper else sql_row, *param_types]
        if upper and shape == "Row":
            owner_name, arity, expected = "Korda.Orm.RowBetweenAnd`1", 0, ["!0"]
        elif direct:
            expected += param_types
        result = "Korda.Orm.Condition" if upper or direct else step
        if (method["DeclaringType"], method["MethodName"], method["GenericArity"], method["ReturnType"],
                [p["Type"] for p in method["Parameters"]]) != (owner_name, mode, arity, result, expected):
            raise ValueError(f"Wrong CLR range endpoint for {row['Id']}")
        yield degree, mode, shape, upper, direct, row["Id"]


def write(directory, degrees):
    directory.mkdir(parents=True, exist_ok=True)
    inventory = list(cases())
    for n in degrees:
        selected = [r for r in inventory if r[0] == n]
        if len(selected) != 28:
            raise ValueError(f"Missing range declarations of degree {n}")
        methods = []
        checks = []
        def operand(shape, last, edge):
            values = [*(f"(int?){21 + i}" for i in range(n - 1)), last]
            if n > 1 and edge is not None:
                values[0] = edge
            fields = ", ".join(f"Sql.Value({value}, SqlTypes.NullableInt32)" for value in values)
            if shape == "Raw":
                return ", ".join(values)
            if shape == "Fields":
                return fields
            if shape == "Row":
                return "Sql.Row(" + fields + ")"
            return "new Row<" + ", ".join(["int?"] * n) + ">(" + ", ".join(values) + ")"
        for _, mode, shape, upper, direct, _ in selected:
            if upper:
                continue
            # Across the four lower operand shapes every And overload is selected.
            high = shape if direct else SHAPES[(SHAPES.index(shape) + 1) % len(SHAPES)]
            left = operand("Row", "value", None)
            lower = operand(shape, "low", "(int?)firstLow")
            top = operand(high, "high", "(int?)firstHigh")
            bound = f".{mode}({lower}, {top})" if direct else f".{mode}({lower}).And({top})"
            name = mode + shape + ("Direct" if direct else "Then" + high)
            trailing = ", int firstLow = 21, int firstHigh = 21" if n > 1 else ""
            methods.append(f"    internal static bool? {name}(int? value, int? low, int? high, OrmSession s{trailing}) => "
                           f"Sql.Select(Sql.Field({left}{bound})).Single(s);")
            symmetric = mode.endswith("Symmetric")
            negate = mode.startswith("Not")
            # An UNKNOWN bound and a false comparison yield FALSE for ordinary BETWEEN;
            # the reversed arm of symmetric BETWEEN can still be UNKNOWN.
            samples = [("4, 3, 7", True), ("7, 3, 7", True), ("8, 3, 7", False),
                       ("4, 7, 3", symmetric), ("null, 3, 7", None), ("4, null, 7", None),
                       ("9, null, 7", None if symmetric else False)]
            if n > 1:
                samples.append(("null, 99, 1, s, 20, 22", True))
            for arguments, outcome in samples:
                if ", s," not in arguments:
                    arguments += ", s"
                truth = None if outcome is None else (outcome != negate)
                expected = "null" if truth is None else str(truth).lower()
                checks.append(f'        if ({{0}}.{name}({arguments}) != {expected}) throw new System.Exception("Row{n}.{name}({arguments})");')
        source = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
        for side in ("Compiled", "Original"):
            if side == "Original":
                source.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary fixed-range truth control.")]')
            source.extend([f"internal static class {side}RowRanges{n}", "{", *methods, "}"])
        source.extend([f"internal static class CheckRowRanges{n}", "{", "    internal static void Run(OrmSession s)", "    {"])
        for side in ("Compiled", "Original"):
            source.extend(test.format(f"{side}RowRanges{n}") for test in checks)
        source.extend(["    }", "}"])
        (directory / f"RowRanges{n:02}.cs").write_text("\n".join(source) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    write(args.directory, range(1, 23))
