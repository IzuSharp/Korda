"""Exercise pinned fixed-row comparisons against scalar and quantified SQL subqueries."""
import argparse
import json
import re
from pathlib import Path

from fixed_row_comparisons import ALIASES, METHODS, FAMILY


def declarations(upstream=None):
    inventory = json.loads(FAMILY.read_bytes())["Signatures"]
    by_signature = {(r["DeclaringType"], r["Signature"]): r for r in inventory}
    for row in inventory:
        owner = re.fullmatch(r"org\.jooq\.Row(\d+)", row["DeclaringType"])
        operation = row["OperationId"]
        if not owner or operation not in {"row.subquery-compare", "row.quantified"}:
            continue
        n = int(owner[1])
        name, arguments = re.fullmatch(r"Condition (\w+)\((.*)\)", row["Signature"]).groups()
        generic = f"`{n}<" + ",".join(f"!!{i}" for i in range(n)) + ">"
        record = f"Record{n}<" + ", ".join(f"T{i + 1}" for i in range(n)) + ">"
        quant = operation == "row.quantified"
        select = "QuantifiedSelect" if quant else "Select"
        operands = [("left", "Korda.Orm.RowExpression" + generic)]
        if name == "compare":
            operands.append(("comparison", "Korda.Orm.ComparisonKind"))
        right = "Korda.Orm." + ("QuantifiedQuery" if quant else "Query") + "`1<Korda.Orm.Row" + generic + ">"
        operands.append(("right", right))
        mapped, = row["CSharpMethods"]
        if (arguments != ("Comparator comparator, " if name == "compare" else "") + f"{select}<? extends {record}> select"
                or mapped["DeclaringType"] != "Korda.Orm.ExtendedRowOperations" or mapped["MethodName"] != METHODS[name]
                or mapped["GenericArity"] != n or mapped["ReturnType"] != "Korda.Orm.Condition" or
                [(p["Name"], p["Type"]) for p in mapped["Parameters"]] != operands):
            raise ValueError("Wrong fixed subquery endpoint for " + row["Id"])
        if name in ALIASES:
            canonical = row["Signature"].replace("Condition " + name + "(", "Condition " + ALIASES[name] + "(", 1)
            target = by_signature[row["DeclaringType"], canonical]
            if (row["Disposition"] != "alias" or target["Disposition"] != "accepted" or
                    target["CSharpMethods"] != row["CSharpMethods"] or target["Id"] not in row["DispositionReason"]):
                raise ValueError("Wrong fixed subquery alias for " + row["Id"])
        elif row["Disposition"] != "accepted":
            raise ValueError("Missing primary fixed subquery declaration " + row["Id"])
        if name in ALIASES and upstream:
            file = upstream / f"jOOQ/src/main/java/org/jooq/impl/RowImpl{n}.java"
            pattern = rf"public final Condition {name}\({select} select\)\s*\{{\s*return {ALIASES[name]}\(select\);\s*\}}"
            if not re.search(pattern, file.read_text()):
                raise ValueError(f"Alias {name}({select}) no longer forwards its original operand in {file.name}")
        yield n, quant, name, METHODS[name], row["Id"]


def write(directory, upstream=None):
    directory.mkdir(parents=True, exist_ok=True)
    rows = list(declarations(upstream))
    for degree in range(1, 23):
        selected = [r for r in rows if r[0] == degree]
        if len(selected) != 28:
            raise ValueError(f"Lost an exact source declaration of degree {degree}")
        methods, checks = [], []
        shared = [f"Sql.Value((int?){i + 2}, SqlTypes.NullableInt32)" for i in range(degree - 1)]
        def fields(last):
            return ", ".join([*shared, f"Sql.Value({last}, SqlTypes.NullableInt32)"])
        left = "Sql.Row(" + fields("left") + ")"
        projection = fields("right")
        if degree == 1:
            projection = "Sql.Project<Row<int?>>(" + projection + ")"
        query = "Sql.Select(" + projection + ").Where(Sql.Value(include).Eq(true))"
        for _, quant, source, method, _ in selected:
            if source in ALIASES:
                continue
            for mode in (("Any", "All") if quant else ("Single",)):
                name = mode + method
                operand = query if not quant else f"Sql.{mode}({query})"
                operator = "Ge" if method == "Compare" else method
                right = ("ComparisonKind.Ge, " if method == "Compare" else "") + operand
                methods.append(f"    internal static bool? {name}(int? left, int? right, bool include, OrmSession session) => "
                               f"Sql.Select(Sql.Field({left}.{method}({right}))).Single(session);")
                raw = {"Eq": (False, True), "Ne": (True, False), "Lt": (True, False), "Le": (True, True),
                       "Gt": (False, False), "Ge": (False, True), "IsDistinctFrom": (True, False),
                       "IsNotDistinctFrom": (False, True)}
                distinct = operator in {"IsDistinctFrom", "IsNotDistinctFrom"}
                null = operator == "IsDistinctFrom" if distinct else None
                empty = (mode == "All") if quant else null
                samples = [("3, 8, true", raw[operator][0]), ("5, 5, true", raw[operator][1]),
                           ("3, null, true", null), ("5, 8, false", empty)]
                for args, answer in samples:
                    expected = "null" if answer is None else str(answer).lower()
                    checks.append(f'        if ({{0}}.{name}({args}, session) != {expected}) throw new System.Exception("Row{degree}.{name}({args})");')
        code = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
        for side in ("Compiled", "Original"):
            if side == "Original":
                code.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary fixed row subquery truth control.")]')
            code.extend([f"internal static class {side}Subqueries{degree}", "{", *methods, "}"])
        code.extend([f"internal static class CheckSubqueries{degree}", "{", "    internal static void Run(OrmSession session)", "    {"])
        for side in ("Compiled", "Original"):
            code.extend(test.format(f"{side}Subqueries{degree}") for test in checks)
        code.extend(["    }", "}"])
        (directory / f"Subqueries{degree:02}.cs").write_text("\n".join(code) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--upstream", type=Path)
    options = parser.parse_args()
    write(options.directory, options.upstream)
