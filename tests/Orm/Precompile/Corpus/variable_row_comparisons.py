"""Exercise fixed shapes passed to the API for variable-degree SQL row comparisons."""

import argparse
import json
import re
from pathlib import Path

from fixed_row_comparisons import ALIASES, FAMILY, METHODS


def declarations(upstream=None):
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        if row["DeclaringType"] != "org.jooq.RowN" or row["OperationId"] not in {
            "row.compare",
            "row.quantified",
            "row.subquery-compare",
        }:
            continue
        name, arguments = re.fullmatch(r"Condition (\w+)\((.*)\)", row["Signature"]).groups()
        argument = arguments.removeprefix("Comparator comparator, ")
        shapes = {
            "RowN row": ("Row", "Korda.Orm.RowExpressionN", "RowN row"),
            "Record record": ("Record", "Korda.Orm.DynamicRecord", "Record record"),
            "Object... values": ("Raw", "System.Object[]", "Object... values"),
            "Field<?>... values": ("Fields", "Korda.Orm.IField[]", "Field<?>... values"),
            "Select<? extends Record> select": (
                "Select",
                "Korda.Orm.Query`1<Korda.Orm.DynamicRecord>",
                "Select select",
            ),
            "QuantifiedSelect<? extends Record> select": (
                "Quantified",
                "Korda.Orm.QuantifiedQuery`1<Korda.Orm.DynamicRecord>",
                "QuantifiedSelect select",
            ),
        }
        shape, right, declaration = shapes[argument]
        expected_operation = {"Select": "row.subquery-compare", "Quantified": "row.quantified"}.get(
            shape, "row.compare"
        )
        parameters = (
            ["Korda.Orm.RowExpressionN"] + (["Korda.Orm.ComparisonKind"] if name == "compare" else []) + [right]
        )
        (mapped,) = row["CSharpMethods"]
        if (
            row["OperationId"] != expected_operation
            or mapped["MethodName"] != METHODS[name]
            or mapped["GenericArity"] != 0
            or mapped["ReturnType"] != "Korda.Orm.Condition"
            or [p["Type"] for p in mapped["Parameters"]] != parameters
        ):
            raise ValueError("Incorrect variable row comparison target for " + row["Id"])
        if name in ALIASES and upstream:
            impl = upstream / "jOOQ/src/main/java/org/jooq/impl/RowImplN.java"
            path = re.escape(declaration)
            # The implementation can erase generic query arguments at this override.
            parameter = declaration.split()[-1]
            pattern = (
                rf"public final Condition {name}\({path}\)\s*\{{\s*return {ALIASES[name]}\({parameter}\);\s*\}}"
            )
            if not re.search(pattern, impl.read_text()):
                raise ValueError("Wrong RowImplN forwarding declaration " + row["Id"])
        disposition = "alias" if name in ALIASES else "accepted"
        if row["Disposition"] != disposition:
            raise ValueError("Missing variable comparison disposition: " + row["Id"])
        yield name, METHODS[name], shape, row["Id"]


def write(target, upstream=None):
    inventory = list(declarations(upstream))
    if len(inventory) != 88:
        raise ValueError("Expected 60 row, 15 scalar subquery and 13 quantified declarations")
    fields = (
        "new IField[] { Sql.Value((int?)10, SqlTypes.NullableInt32), Sql.Value(%s, SqlTypes.NullableInt32) }"
    )
    left = "Sql.Row(" + fields % "value" + ")"
    direct = 'Sql.SelectDynamic(Sql.Value((int?)10, SqlTypes.NullableInt32).As("c1"), Sql.Value(right, SqlTypes.NullableInt32).As("c2")).Where(Sql.Value(include).Eq(true))'
    shapes = {
        "Row": "Sql.Row(" + fields % "right" + ")",
        "Fields": fields % "right",
        "Record": "physical",
        "Raw": "new object?[] {(int?)10, right}",
        "Select": direct,
    }
    methods, assertions = [], []
    for source, operation, shape, _ in inventory:
        if source in ALIASES:
            continue
        for mode in ("Any", "All") if shape == "Quantified" else (shape,):
            name = mode + operation
            term = shapes[shape] if shape != "Quantified" else f"Sql.{mode}({direct})"
            op = "Ge" if operation == "Compare" else operation
            right = ("ComparisonKind.Ge, " if operation == "Compare" else "") + term
            methods.append(
                f"    internal static bool? {name}(int? value, int? right, bool include, DynamicRecord physical, OrmSession s) => "
                f"Sql.Select(Sql.Field({left}.{operation}({right}))).Single(s);"
            )
            results = {
                "Eq": (False, True),
                "Ne": (True, False),
                "Lt": (True, False),
                "Le": (True, True),
                "Gt": (False, False),
                "Ge": (False, True),
                "IsDistinctFrom": (True, False),
                "IsNotDistinctFrom": (False, True),
            }
            null = (op == "IsDistinctFrom") if op in {"IsDistinctFrom", "IsNotDistinctFrom"} else None
            cases = [
                ("3", "7", True, results[op][0]),
                ("7", "7", True, results[op][1]),
                ("3", "null", True, null),
            ]
            if shape in ("Select", "Quantified"):
                cases.append(("3", "7", False, ((mode == "All") if shape == "Quantified" else null)))
            for value, bound, inc, outcome in cases:
                expected = "null" if outcome is None else str(outcome).lower()
                call = f"{{0}}.{name}({value},{bound},{str(inc).lower()},read({bound}),s)"
                assertions.append(
                    f'        if ({call} != {expected}) throw new System.Exception("{name}({value},{bound},{inc})");'
                )
    output = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
    for side in ("Compiled", "Original"):
        if side == "Original":
            output.append(
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary variable-degree row comparison control.")]'
            )
        output.extend([f"internal static class {side}VariableComparisons", "{", *methods, "}"])
    output.extend(
        [
            "internal static class CheckVariableComparisons",
            "{",
            "    internal static void Run(OrmSession s, System.Func<int?,DynamicRecord> read)",
            "    {",
        ]
    )
    for side in ("Compiled", "Original"):
        output.extend(a.format(side + "VariableComparisons") for a in assertions)
    output.extend(["    }", "}"])
    target.mkdir(parents=True, exist_ok=True)
    (target / "VariableComparisons.cs").write_text("\n".join(output) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--upstream", type=Path)
    options = parser.parse_args()
    write(options.directory, options.upstream)
