"""Generate fixed-row IN/NOT IN source proofs for lists, stored rows and SQL subqueries."""
import argparse
import json
import re
from pathlib import Path

from fixed_row_comparisons import FAMILY


def declarations():
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        owner = re.fullmatch(r"org\.jooq\.Row(\d+)", row["DeclaringType"])
        if not owner or row["OperationId"] != "row.membership":
            continue
        degree = int(owner[1])
        name, args = re.fullmatch(r"Condition (in|notIn)\((.*)\)", row["Signature"]).groups()
        method = "In" if name == "in" else "NotIn"
        sql_types = f"`{degree}<" + ",".join(f"!!{i}" for i in range(degree)) + ">"
        sql_row = "Korda.Orm.RowExpression" + sql_types
        data_row = "Korda.Orm.Row" + sql_types
        types = "<" + ", ".join(f"T{i+1}" for i in range(degree)) + ">"
        row_type = f"Row{degree}{types}"
        record = f"Record{degree}{types}"
        shapes = {
            f"Collection<? extends {row_type}> rows": ("RowList", "System.Collections.Generic.IEnumerable`1<" + sql_row + ">"),
            f"{row_type}... rows": ("RowArray", sql_row + "[]"),
            f"{record}... record": ("RecordArray", data_row + "[]"),
            f"Result<? extends {record}> result": ("RecordList", "System.Collections.Generic.IEnumerable`1<" + data_row + ">"),
            f"Select<? extends {record}> select": ("Subquery", "Korda.Orm.Query`1<" + ("!!0" if degree == 1 else data_row) + ">"),
        }
        shape, right = shapes[args]
        target = "Korda.Orm.RowOperations" if shape == "Subquery" else "Korda.Orm.ExtendedRowOperations"
        expected = [(sql_row, right)]
        if shape == "RowArray":
            expected.append((sql_row,))
        seen = []
        for mapped in row["CSharpMethods"]:
            if (mapped["DeclaringType"] != target or mapped["MethodName"] != method or mapped["GenericArity"] != degree
                    or mapped["ReturnType"] != "Korda.Orm.Condition"):
                raise ValueError("Incorrect fixed membership overload " + row["Id"])
            seen.append(tuple(p["Type"] for p in mapped["Parameters"]))
        if sorted(seen) != sorted(expected):
            raise ValueError("Wrong complete membership operand set " + row["Id"])
        if row["Disposition"] != "accepted":
            raise ValueError("Missing fixed membership disposition for " + row["Id"])
        yield degree, method, shape, row["Id"]


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    inventory = list(declarations())
    for degree in range(1, 23):
        cases = [r for r in inventory if r[0] == degree]
        if len(cases) != 10:
            raise ValueError(f"Missing membership shapes of degree {degree}")
        methods, assertions = [], []
        static = [f"(int?){10+i}" for i in range(degree - 1)]
        args = ", ".join(["int?"] * degree)
        def elements(last):
            return ", ".join(f"Sql.Value({v}, SqlTypes.NullableInt32)" for v in (*static, last))
        def row(last):
            return "Sql.Row(" + elements(last) + ")"
        def stored(last):
            return f"new Row<{args}>(" + ", ".join([*static, last]) + ")"
        for _, op, shape, _ in cases:
            collection = shape.endswith("List")
            sql_query = shape == "Subquery"
            data_rows = shape.startswith("Record")
            carrier = ("Row" if data_rows else "RowExpression") + "<" + args + ">"
            for empty in (("",) if sql_query else ("", "Empty", "NoArguments") if shape == "RowArray" else ("", "Empty")):
                name = op + shape + empty
                if sql_query:
                    right = "Sql.Select(" + elements("first") + ").Where(Sql.Value(include).Eq(true))"
                elif empty == "NoArguments":
                    right = ""
                else:
                    content = "" if empty else ", ".join((stored if data_rows else row)(value) for value in ("first", "second"))
                    right = f"new {carrier}[] {{ {content} }}"
                    if collection:
                        right = f"(System.Collections.Generic.IEnumerable<{carrier}>)" + right
                methods.append(f"    internal static bool? {name}(int? value, int? first, int? second, bool include, OrmSession session) => "
                               f"Sql.Select(Sql.Field({row('value')}.{op}({right}))).Single(session);")
                samples = [("5, 5, 5, true", True), ("5, 1, 2, true", False), ("null, 1, 2, true", None),
                           ("5, null, 5, true", None if sql_query else True), ("5, null, 1, true", None)]
                if sql_query: samples.append(("null, null, null, false", False))
                for arguments, expected in samples:
                    if empty: expected = False
                    result = "null" if expected is None else str(expected != (op == "NotIn")).lower()
                    assertions.append(f'        if ({{0}}.{name}({arguments}, session) != {result}) throw new System.Exception("Row{degree}.{name}({arguments})");')
        output = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
        for side in ("Compiled", "Original"):
            if side == "Original":
                output.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary fixed row membership control.")]')
            output.extend([f"internal static class {side}Membership{degree}", "{", *methods, "}"])
        output.extend([f"internal static class CheckMembership{degree}", "{", "    internal static void Run(OrmSession session)", "    {"])
        for side in ("Compiled", "Original"):
            output.extend(test.format(f"{side}Membership{degree}") for test in assertions)
        output.extend(["    }", "}"])
        (directory / f"Membership{degree:02}.cs").write_text("\n".join(output) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
