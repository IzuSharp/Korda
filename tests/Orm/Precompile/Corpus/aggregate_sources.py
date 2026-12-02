"""Generate executable C# for aggregate operand observations in the pinned jOOQ source."""
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
FAMILIES = ("E07", "E08", "E09")
NUMERIC_PAIRS = {
    "Corr", "CovarPop", "CovarSamp", "RegrAvgX", "RegrAvgY", "RegrCount", "RegrIntercept",
    "RegrR2", "RegrSlope", "RegrSXX", "RegrSXY", "RegrSYY",
}
PERCENTILES = {"ApproxPercentileCont", "ApproxPercentileDisc", "PercentileCont", "PercentileDisc"}


def literal(value):
    return f"Sql.Literal({value})"


def receiver(node, distinct):
    first = literal("13")
    second = literal("17")
    if node in NUMERIC_PAIRS or node in {"MaxBy", "MinBy"}:
        return f"Sql.{node}({first}, {second})"
    if node in PERCENTILES:
        return f"Sql.{node}({literal('0.25')})"
    if node in {"BoolAnd", "BoolOr"}:
        return f"Sql.{node}(Sql.True())"
    if node in {"CountMultiple", "CountLargeMultiple"}:
        method = node.replace("Multiple", "Distinct")
        return f'Sql.{method}({first}).WithAggregateFields(new IField[] {{ {first}, {second} }})'
    if node in {"CountTable", "CountLargeTable"}:
        return f"Sql.{node.replace('Table', 'Distinct' if distinct else '')}(table)"
    suffix = "Distinct" if distinct else ""
    if node in {"ListAgg", "BinaryListAgg"}:
        value = literal('"v"')
        delimiter = literal('new byte[] { 44 }' if node == "BinaryListAgg" else '","')
        return f"Sql.{node}{suffix}({value}, {delimiter})"
    return f"Sql.{node}{suffix}({first})"


def qom_case(row, method):
    owner = row["DeclaringType"]
    if not owner.startswith("org.jooq.impl.QOM."):
        return None
    spelling = owner.rsplit(".", 1)[-1]
    node = {"RegrSxx": "RegrSXX", "RegrSxy": "RegrSXY", "RegrSyy": "RegrSYY"}.get(spelling, spelling)
    name = method["MethodName"]
    write = name.startswith("With")
    slot = name.removeprefix("With").removeprefix("Get").removeprefix("Aggregate")
    table = node in {"CountTable", "CountLargeTable"}
    setup = ['var table = Table.Define(Sql.Name("record_bounds"));'] if table else []
    expr = receiver(node, slot == "Distinct")
    if name == "GetCountTable":
        # The three seeded rows check that the getter retains the physical relation.
        return setup, f"Sql.Select(Sql.One()).From({expr}.GetCountTable())", 3
    if slot == "Distinct":
        if write:
            expr += ".WithAggregateDistinct(false)"
        field = f"Sql.Literal({expr}.GetAggregateDistinct())"
        want = "false" if write else "true"
    elif slot == "Fields":
        if write:
            expr += '.WithAggregateFields(new IField[] { Sql.Two().As("replacement") })'
        field = f"Sql.Literal({expr}.GetAggregateFields().Length)"
        want = "1" if write else "2"
    elif slot == "Condition":
        if write:
            expr += ".WithAggregateCondition(Sql.False())"
        return setup, f"Sql.Select(Sql.One()).Where({expr}.GetAggregateCondition())", 0 if write else 1
    else:
        descriptor = "Int32"
        want = "17" if slot in {"X", "By"} else "13"
        replacement = "23"
        if slot == "Percentile":
            descriptor, want, replacement = "Float64", "0.25", "0.75"
        elif slot == "Separator" and node == "BinaryListAgg":
            descriptor, want, replacement = "Binary", "new byte[] { 44 }", "new byte[] { 59 }"
        elif slot == "Separator" or (slot == "Field" and node in {"BinaryListAgg", "ListAgg"}):
            descriptor, want, replacement = "Text", ('","' if slot == "Separator" else '"v"'), '"replacement"'
        if write:
            expr += f".{name}({literal(replacement)})"
            want = replacement
        field = f"{expr}.GetAggregate{slot}()!.AsField(SqlTypes.{descriptor})"
    return setup, f"Sql.Select(Sql.One()).Where({field}.Eq({literal(want)}))", 1


def write(output):
    output.mkdir(parents=True, exist_ok=True)
    cases = []
    for family in FAMILIES:
        spec = ROOT / "src/Orm/Language/Catalog/operations" / (family + ".json")
        for row in json.loads(spec.read_bytes())["Signatures"]:
            if row["Disposition"] == "non-language":
                continue
            for method in row["CSharpMethods"]:
                example = qom_case(row, method)
                if example:
                    cases.append((row, method, example))
    records = []
    for offset in range(0, len(cases), 24):
        group = f"AggregateSource{offset // 24:02d}"
        selected = cases[offset:offset + 24]
        lines = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        for prefix in ("", "Ordinary"):
            if prefix:
                lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Verify aggregate source operands.")]')
            lines.extend([f"internal static class {prefix}{group}", "{"])
            for index, (row, method, (setup, query, expected)) in enumerate(selected, offset):
                member = f"Observe{index:03d}"
                lines.extend([f"    internal static int {member}(OrmSession s)", "    {"])
                lines.extend("        " + statement for statement in setup)
                lines.extend([f"        return {query}.ToList(s).Count;", "    }"])
                if not prefix:
                    records.append({"group": group, "method": member, "source": row["Id"],
                                    "symbol": documentation_id(method), "expected": expected})
                    if method["MethodName"] in {"GetAggregateDistinct", "GetAggregateField", "WithAggregateField",
                                                 "GetAggregateValue", "WithAggregateValue"}:
                        records[-1]["selectedOperation"] = row["OperationId"]
            lines.append("}")
        lines.extend([f"internal static class {group}Controls", "{",
                      "    internal static void Run(OrmSession session, Action<string,int,string?,Func<OrmSession,int>,Func<OrmSession,int>> check)",
                      "    {"])
        for index, (row, method, (_, _, expected)) in enumerate(selected, offset):
            member = f"Observe{index:03d}"
            lines.append(f'        check("{member}", {expected}, null, {group}.{member}, Ordinary{group}.{member});')
        (output / (group + ".cs")).write_text("\n".join([*lines, "    }", "}", ""]))
    (output / "aggregate-sources.json").write_text(json.dumps(records, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
