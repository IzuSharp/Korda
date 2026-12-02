"""Bind each pinned scalar SELECT comparison to its original receiver and operand form."""
from collections import defaultdict
import json
import operator
from pathlib import Path
import sys

from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
COMPARISONS = {
    "eq": ("Eq", operator.eq), "equal": ("Eq", operator.eq),
    "ne": ("Ne", operator.ne), "notEqual": ("Ne", operator.ne),
    "lt": ("Lt", operator.lt), "lessThan": ("Lt", operator.lt),
    "le": ("Le", operator.le), "lessOrEqual": ("Le", operator.le),
    "gt": ("Gt", operator.gt), "greaterThan": ("Gt", operator.gt),
    "ge": ("Ge", operator.ge), "greaterOrEqual": ("Ge", operator.ge),
    "compare": ("Le", operator.le),
    "isDistinctFrom": ("IsDistinctFrom", operator.ne), "isNotDistinctFrom": ("IsNotDistinctFrom", operator.eq),
}


def record(name, number):
    return [f'var {name}Table = Table.Define(Sql.Name("record_bounds"));',
            f'var {name}Field = {name}Table.Column("n", SqlTypes.Int32);',
            f'var {name} = Sql.SelectDynamic({name}Field).From({name}Table).Where({name}Field.Eq({number})).First(s);']


def select(number):
    return f"Sql.Select(Sql.Literal({number}))"


def controls(row, method):
    name = row["Id"].split(".")[-2]
    types = [p["Type"] for p in method["Parameters"]]
    if name == "field":
        if method["MethodName"] == "ScalarReference":
            q = 'Sql.Select(Sql.Literal("kept"))'
        elif "Nullable" in types[0]:
            q = "Sql.Select(Sql.Literal<int?>(17, SqlTypes.NullableInt32))"
        else:
            q = select(17)
        for empty in (False, True):
            inner = q + (".Where(Sql.False())" if empty else "")
            yield [], f"Sql.{method['MethodName']}({inner}).IsNull()", empty
        return
    if "Between" in method["MethodName"]:
        staged = row["Signature"].startswith("BetweenAndStep")
        kind = "Record" if types[1] == "Korda.Orm.DynamicRecord" else "Select"
        for left in (4, 9):
            defs = record("low", 2) + record("high", 7) if kind == "Record" else []
            low, high = ("low", "high") if defs else (select(2), select(7))
            apply = f"({low}).And({high})" if staged else f"({low}, {high})"
            if staged and len(row["CSharpMethods"]) != 2:
                raise ValueError(row)
            yield defs, f"{select(left)}.{method['MethodName']}{apply}", (2 <= left <= 7) != name.startswith("not")
        return
    if name in ("in", "notIn"):
        for left in (2, 9):
            if types[-1].endswith("DynamicRecord[]"):
                defs, rhs = record("item", 2), "new DynamicRecord[] {item, item}"
            else:
                defs, rhs = [], select(2)
            yield defs, f"{select(left)}.{method['MethodName']}({rhs})", (left == 2) != (name == "notIn")
        return
    kind, compare = COMPARISONS[name]
    for left, right, second in ((4, 4, 2), (4, 7, 9), (7, 2, 4)):
        defs = []
        if "QuantifiedQuery" in types[-1]:
            for quantifier in ("Any", "All"):
                rhs = f"Sql.{quantifier}({select(right)}.UnionAll({select(second)}))"
                operation = method["MethodName"]
                args = f"ComparisonKind.{kind}, {rhs}" if operation == "Compare" else rhs
                yield defs, f"{select(left)}.{operation}({args})", (any if quantifier == "Any" else all)(compare(left, n) for n in (right,second))
            continue
        if types[-1] == "Korda.Orm.DynamicRecord":
            defs, rhs = record("bound", right), "bound"
        elif types[-1].startswith("Korda.Orm.Query"):
            rhs = select(right)
        elif types[-1] == "!!0":
            rhs = str(right)
        else:
            raise ValueError((row["Id"], types))
        args = f"ComparisonKind.{kind}, {rhs}" if method["MethodName"] == "Compare" else rhs
        yield defs, f"{select(left)}.{method['MethodName']}({args})", compare(left, right)


def write(destination):
    destination.mkdir(parents=True, exist_ok=True)
    rows = json.loads((ROOT / "src/Orm/Language/Catalog/operations/Q04.json").read_bytes())["Signatures"]
    groups = defaultdict(list)
    manifest = []
    for row in rows:
        # BetweenAndStepR declares a record upper endpoint, exercised by select_record_bounds.
        if row["Signature"].startswith("BetweenAndStepR<"):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            if method["MethodName"] == "And":
                continue
            for variant, (setup, condition, expected) in enumerate(controls(row, method)):
                group = f"ScalarSelect{len(manifest)//32:02}"
                name = "Probe" + row["Id"].split(".")[-1] + f"_{index}_{variant}"
                groups[group].append((name, setup, condition, int(expected)))
                manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method), expected=int(expected),
                                     materializedRecordProducers=sum("Sql.SelectDynamic(" in line for line in setup)))
    assert len({r["source"] for r in manifest}) == 60
    for group,cases in groups.items():
        source = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        for prefix in ("", "Original"):
            if prefix:
                source.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare the original scalar SELECT predicate.")]')
            source += [f"internal static class {prefix}{group}", "{"]
            for name, setup, test, _ in cases:
                source += [f"    internal static int {name}(OrmSession s)", "    {",
                           *("        "+line for line in setup),
                           f"        return Sql.Select(Sql.Literal(41)).Where({test}).ToList(s).Count;", "    }"]
            source.append("}")
        source.extend([f"internal static class {group}Controls", "{", "    internal static void Run(OrmSession session)", "    {"])
        for name,_,_,expected in cases:
            source += [f"        if (Original{group}.{name}(session) != {expected} || {group}.{name}(session) != {expected})",
                       f'            throw new InvalidOperationException("{group}.{name} expected {expected}");']
        source.extend(["    }","}"])
        (destination/(group+".cs")).write_text("\n".join(source)+"\n")
    (destination/"scalar-select.json").write_text(json.dumps(manifest,indent=2)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
