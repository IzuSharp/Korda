"""Build real aggregate inputs with duplicate rows, ordered values and nullable columns."""
import json
import math
from pathlib import Path
import sys

from aggregate_collections import factory as collection_factory, refusals
from aggregate_sources import NUMERIC_PAIRS, PERCENTILES, ROOT
from scalar_operators import documentation_id

TYPES = {"Int16": "i16", "Int32": "i32", "Int64": "i64", "Float32": "f32",
         "Float64": "f64", "Decimal": "decv", "Text": "txt", "Boolean": "truth"}


def column(name="Int32", nullable=False, tag=None):
    sql_name = tag or TYPES[name]
    sql_type = ("Nullable" if nullable else "") + name
    return f'table.Column("{sql_name}{"_null" if nullable else ""}", SqlTypes.{sql_type})'


def direct(row, method):
    name = method["MethodName"]
    types = [param["Type"] for param in method["Parameters"]]
    collection = collection_factory(row, method, column)
    if collection is not None:
        return collection
    first = types[0] if types else ""
    nullable = "System.Nullable" in first
    second_nullable = len(types) == 2 and "System.Nullable" in types[1]
    base = name.removesuffix("Reference").removesuffix("Distinct")
    reference = name.endswith("Reference")
    text = None
    if name in PERCENTILES:
        coordinate = "Sql.Literal(0.5m)" if "Field" in first else "0.5m"
        expression = f"Sql.{name}({coordinate}).WithinGroupOrderBy({column()}.Asc())"
        expected = 2
    elif name in NUMERIC_PAIRS:
        partial = nullable or second_nullable
        args = [column(nullable=nullable, tag="y"), column(nullable=second_nullable)]
        expression = f"Sql.{name}({', '.join(args)})"
        square = 24 if partial else 27
        size = 3 if partial else 4
        expected = {"Corr": 1, "CovarPop": 2 * square / size, "CovarSamp": 2 * square / (size - 1),
                    "RegrAvgX": 4 if partial else 3.5, "RegrAvgY": 9 if partial else 8,
                    "RegrCount": size, "RegrIntercept": 1, "RegrR2": 1, "RegrSlope": 2,
                    "RegrSXX": square, "RegrSXY": 2 * square, "RegrSYY": 4 * square}[name]
    elif base in {"Count", "CountLarge", "ApproxCount", "ApproxCountLarge"}:
        distinct = name.endswith("Distinct")
        distinct_rows = 2
        if not types:
            args, expected = "", 4
        elif "RowExpression" in first:
            if first.endswith("RowExpressionN"):
                args = 'Sql.Row(new IField[] { ' + column() + ', ' + column(tag="y") + ' })'
            else:
                degree = int(first.split("`")[1].split("<")[0])
                args = "Sql.Row(" + ", ".join(column(tag="y" if i % 2 else "i32") for i in range(degree)) + ")"
            expected = distinct_rows
        elif first.endswith("Asterisk"):
            args = (f"table.Asterisk({column()})" if distinct else "Sql.Asterisk()")
            expected = 3 if distinct else 4
        elif first.endswith("Table"):
            args = "table"
            expected = 3 if distinct else 4
        else:
            args, expected = column(nullable=True), 2 if distinct else 3
        expression = f"Sql.{name}({args})"
    elif base in {"BoolAnd", "BoolOr", "Every"}:
        args = f"{column()}.Gt(Sql.Literal(3))" if first.endswith("Condition") else column("Boolean", nullable)
        expression, text, expected = f"Sql.{name}({args})", "True" if base == "BoolOr" else "False", None
    elif base in {"MaxBy", "MinBy"}:
        value = column("Text" if reference else "Int32", nullable)
        expression = f"Sql.{name}({value}, {column()})"
        expected = 8 if base == "MaxBy" else 2
        if reference:
            text = "h" if base == "MaxBy" else "b"
    elif base == "Mode" and not types:
        expression, expected = f"Sql.Mode().WithinGroupOrderBy({column()})", 2
    else:
        sql_type = next((target for source, target in (("Int16", "Int16"), ("Int32", "Int32"),
                        ("Int64", "Int64"), ("Single", "Float32"), ("Double", "Float64"), ("Decimal", "Decimal"))
                        if "System." + source in first), "Text" if reference else "Int32")
        distinct = "Distinct" in name
        # ANY_VALUE may choose any member, so give it a constant non-null column.
        value = column(sql_type, nullable, "same_text" if reference else "same_num") if base == "AnyValue" else column(sql_type, nullable)
        expression = f"Sql.{name}({value})"
        var = 8 if nullable else 6.75
        sample = 12 if nullable else 9
        expected = {"Avg": 5 if distinct else 4 if nullable else 3.5,
                    "Sum": 10 if distinct else 12 if nullable else 14, "AnyValue": 23,
                    "Max": 8, "Min": 2, "Product": 16 if distinct else 32 if nullable else 64,
                    "Median": 2, "Mode": 2, "StddevPop": math.sqrt(var), "VarPop": var,
                    "StddevSamp": math.sqrt(sample), "VarSamp": sample, "BitAndAgg": 0,
                    "BitNandAgg": -1, "BitOrAgg": 10, "BitNorAgg": -11,
                    "BitXorAgg": 8 if nullable else 10, "BitXNorAgg": -9 if nullable else -11}[base]
        if reference:
            text = {"Min": "b", "Max": "h", "Mode": "b", "AnyValue": "fixed"}[base]
    check = f'value?.ToString() == "{text}"' if text is not None else (
        f'value is not null && Math.Abs(Convert.ToDouble(value) - {expected:.17g}d) < 0.000001d')
    return expression, check


def write(output, only=None):
    output.mkdir(parents=True, exist_ok=True)
    cases = []
    for family in ("E07", "E08", "E09"):
        rows = json.loads((ROOT / "src/Orm/Language/Catalog/operations" / (family + ".json")).read_bytes())["Signatures"]
        for row in rows:
            if row["DeclaringType"].startswith("org.jooq.impl.QOM.") or row["Disposition"] == "non-language":
                continue
            if only is not None and row["Id"] not in only:
                continue
            for method in row["CSharpMethods"]:
                recipe = direct(row, method)
                if recipe:
                    cases.append((row, method, *recipe))
    records = []
    for offset in range(0, len(cases), 24):
        group = f"AggregateFactory{offset // 24:02d}"
        batch = cases[offset:offset + 24]
        lines = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        for prefix in ("", "Ordinary"):
            if prefix:
                lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Check the ordinary aggregate over the same physical rows.")]')
            lines.extend([f"internal static class {prefix}{group}", "{"])
            for index, (row, method, expression, check) in enumerate(batch, offset):
                member = f"Factory{index:03d}"
                lines.extend([f"    internal static int {member}(OrmSession s)", "    {",
                              '        var table = Table.Define(Sql.Name("aggregate_inputs"));',
                              f"        object? value = Sql.Select({expression}).From(table).Single(s);",
                              f'        return {check} ? 1 : throw new InvalidOperationException($"Unexpected aggregate value {{value}}.");' , "    }"])
                if not prefix:
                    records.append({"group": group, "method": member, "source": row["Id"], "symbol": documentation_id(method),
                                    "refusals": refusals(row, method)})
                    if method["MethodName"] == "OrderBy":
                        records[-1]["selectedOperation"] = row["OperationId"]
            lines.append("}")
        lines.extend([f"internal static class {group}Controls", "{",
                      "    internal static void Run(Action<string,Func<OrmSession,int>,Func<OrmSession,int>> check)", "    {"])
        for i in range(offset, offset + len(batch)):
            lines.append(f'        check("Factory{i:03d}", {group}.Factory{i:03d}, Ordinary{group}.Factory{i:03d});')
        (output / (group + ".cs")).write_text("\n".join([*lines, "    }", "}", ""]))
    (output / "aggregate-factories.json").write_text(json.dumps(records, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
