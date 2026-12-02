"""Materialize variable-degree IN, NOT IN and empty lists from pinned RowN declarations."""
import argparse
import json
from pathlib import Path

from fixed_row_comparisons import FAMILY
from scalar_operators import documentation_id


def declarations():
    return [r for r in json.loads(FAMILY.read_bytes())["Signatures"]
            if r["DeclaringType"] == "org.jooq.RowN" and r["OperationId"] == "row.membership"]


def write(directory):
    directory.mkdir(exist_ok=True, parents=True)
    cases = declarations()
    identities = {documentation_id(m) for r in cases for m in r["CSharpMethods"]}
    if len(cases) != 10 or len(identities) != 12:
        raise ValueError("Expected every RowN membership array, sequence, subquery and empty spelling.")
    (directory / "VariableMembership.ids").write_text("\n".join(sorted(identities)) + "\n")

    def row(value):
        return f"Sql.Row(new IField[] {{ Sql.Value((int?)10,SqlTypes.NullableInt32), Sql.Value({value},SqlTypes.NullableInt32) }})"

    methods = []
    checks = []
    for operation in ("In", "NotIn"):
        rhs = {
            "Rows": f"new RowExpressionN[] {{ {row('first')}, {row('second')} }}",
            "RowList": f"(IEnumerable<RowExpressionN>)new[] {{ {row('first')}, {row('second')} }}",
            "Records": "new DynamicRecord[] { a, b }",
            "RecordList": "(IEnumerable<DynamicRecord>)new[] { a, b }",
            "Query": 'Sql.SelectDynamic(Sql.Value((int?)10,SqlTypes.NullableInt32).As("c1"),Sql.Value(first,SqlTypes.NullableInt32).As("c2")).Where(Sql.Value(include).Eq(true))',
            "Empty": "",
            "EmptyRows": "new RowExpressionN[] { }",
            "EmptyRecords": "new DynamicRecord[] { }",
        }
        for shape, right in rhs.items():
            name = operation + shape
            methods.append(f"    internal static bool? {name}(int? left,int? first,int? second,bool include,DynamicRecord a,DynamicRecord b,OrmSession s) => Sql.Select(Sql.Field({row('left')}.{operation}({right}))).Single(s);")
            for left, first, second, include in ((3,3,3,True), (3,7,7,True), (3,None,7,True), (3,None,3,True), (None,3,7,True), (None,None,None,False)):
                values = [first] if shape == "Query" and include else [] if shape == "Query" or shape.startswith("Empty") else [first,second]
                hit = (True if left is not None and left in values else None if values and (left is None or None in values) else False)
                if hit is not None and operation == "NotIn": hit = not hit
                def cs(value): return "null" if value is None else str(value).lower()
                call = f"{name}({cs(left)},{cs(first)},{cs(second)},{cs(include)},read({cs(first)}),read({cs(second)}),s)"
                checks.append(f'        if (SIDE.{call} != {cs(hit)}) throw new Exception("SIDE {name}({cs(left)}, {cs(first)}, {cs(second)}, {cs(include)})");')
    lines = ["using System;", "using System.Collections.Generic;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
    for side in ("Compiled", "Original"):
        if side == "Original":
            lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary variable row membership.")]')
        lines.extend([f"internal static class {side}VariableMembership {{", *methods, "}"])
    lines.extend(["internal static class CheckVariableMembership {", "    internal static void Run(OrmSession s,Func<int?,DynamicRecord> read) {"])
    for side in ("Compiled", "Original"):
        lines.extend(s.replace("SIDE", side + "VariableMembership") for s in checks)
    lines.extend(["    }", "}"])
    (directory / "VariableMembership.cs").write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
