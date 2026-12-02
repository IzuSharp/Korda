"""Check variable-degree range declarations using expressions, boxed values and physical records."""

import argparse
import json
from pathlib import Path

from fixed_row_ranges import FAMILY, SHAPES


def declarations():
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        if (
            row["DeclaringType"] not in {"org.jooq.RowN", "org.jooq.BetweenAndStepN"}
            or row["OperationId"] != "row.range"
        ):
            continue
        signature = row["Signature"]
        head, args = signature.split("(", 1)
        name = head.split()[-1]
        mode = name[0].upper() + name[1:]
        upper = mode == "And"
        direct = not upper and head.startswith("Condition ")
        shape = next(
            k
            for k, v in [
                ("Row", "RowN "),
                ("Record", "Record "),
                ("Fields", "Field<?>... "),
                ("Raw", "Object... "),
            ]
            if args.startswith(v)
        )
        endpoint = {
            "Row": "Korda.Orm.RowExpressionN",
            "Record": "Korda.Orm.DynamicRecord",
            "Fields": "Korda.Orm.IField[]",
            "Raw": "System.Object[]",
        }[shape]
        step = "Korda.Orm.RowBetweenAnd`1<Korda.Orm.RowExpressionN>"
        parameters = [step if upper else "Korda.Orm.RowExpressionN", endpoint]
        declaring = "Korda.Orm.ExtendedRowOperations"
        if direct:
            parameters.append(endpoint)
        if upper and shape == "Row":
            declaring, parameters = "Korda.Orm.RowBetweenAnd`1", ["!0"]
        (mapped,) = row["CSharpMethods"]
        if (
            mapped["DeclaringType"] != declaring
            or mapped["MethodName"] != mode
            or mapped["GenericArity"] != 0
            or [p["Type"] for p in mapped["Parameters"]] != parameters
            or mapped["ReturnType"] != ("Korda.Orm.Condition" if upper or direct else step)
        ):
            raise ValueError("Wrong variable range endpoint for " + row["Id"])
        if row["Disposition"] != "accepted":
            raise ValueError("Missing variable range disposition: " + row["Id"])
        yield mode, shape, upper, direct, row["Id"]


def write(target):
    inventory = list(declarations())
    if len(inventory) != 28:
        raise ValueError("Expected 24 variable range starts and four upper endpoints")
    methods, checks = [], []

    def operand(shape, value):
        columns = f"new IField[] {{ Sql.Value((int?)10, SqlTypes.NullableInt32), Sql.Value({value}, SqlTypes.NullableInt32) }}"
        if shape == "Record":
            return value + "Record"
        if shape == "Fields":
            return columns
        if shape == "Raw":
            return f"new object?[] {{ (int?)10, {value} }}"
        return "Sql.Row(" + columns + ")"

    for op, shape, upper, direct, _ in inventory:
        if upper:
            continue
        high = shape if direct else SHAPES[(SHAPES.index(shape) + 1) % len(SHAPES)]
        lower, top = operand(shape, "low"), operand(high, "high")
        condition = (
            f"{operand('Row', 'value')}.{op}({lower}, {top})"
            if direct
            else f"{operand('Row', 'value')}.{op}({lower}).And({top})"
        )
        name = op + shape + ("Direct" if direct else "Then" + high)
        methods.append(
            f"    internal static bool? {name}(int? value, int? low, int? high, DynamicRecord lowRecord, DynamicRecord highRecord, OrmSession s) => "
            f"Sql.Select(Sql.Field({condition})).Single(s);"
        )
        for value, low, high, truth in [
            ("4", "3", "7", True),
            ("8", "3", "7", False),
            ("4", "7", "3", op.endswith("Symmetric")),
            ("null", "3", "7", None),
            ("4", "null", "7", None),
            ("9", "null", "7", None if op.endswith("Symmetric") else False),
        ]:
            expected = "null" if truth is None else str(truth != op.startswith("Not")).lower()
            # Read actual data once per bound value, independently of constructing or comparing a SQL row.
            call = f"{{0}}.{name}({value}, {low}, {high}, read({low}), read({high}), session)"
            checks.append(
                f'        if ({call} != {expected}) throw new System.Exception("{name}({value},{low},{high})");'
            )
    code = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
    for side in ("Compiled", "Original"):
        if side == "Original":
            code.append(
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary variable row comparison.")]'
            )
        code.extend([f"internal static class {side}VariableRanges", "{", *methods, "}"])
    code.extend(
        [
            "internal static class CheckVariableRanges",
            "{",
            "    internal static void Run(OrmSession session, System.Func<int?,DynamicRecord> read)",
            "    {",
        ]
    )
    for side in ("Compiled", "Original"):
        code.extend(test.format(side + "VariableRanges") for test in checks)
    code.extend(["    }", "}"])
    target.mkdir(parents=True, exist_ok=True)
    (target / "VariableRanges.cs").write_text("\n".join(code) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
