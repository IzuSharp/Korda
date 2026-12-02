"""Exercise fixed and variable row construction, collection and record shapes."""

import argparse
import json
import re
import sys
from pathlib import Path

from fixed_row_comparisons import FAMILY


def declarations():
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        op, owner, signature = row["OperationId"], row["DeclaringType"], row["Signature"]
        if op in ("row.constructor", "row.collector"):
            name = re.search(r"\b(row|toRowArray|toRowList)\(", signature)[1]
            result = re.search(r"\bRow(N|\d+)\b", signature)[1]
            degree = 0 if result == "N" else int(result)
            if name == "row":
                expected_name = "Row" if "SelectField" in signature else "RowValues"
                expected_owner = "Korda.Orm.Sql"
                arity = degree
            else:
                expected_name = "ToRowList" if name == "toRowList" else "ToRowArray"
                expected_owner = "Korda.Orm.SqlRows"
                arity = degree + 1
            (method,) = row["CSharpMethods"]
            if (method["DeclaringType"], method["MethodName"], method["GenericArity"]) != (
                expected_owner,
                expected_name,
                arity,
            ):
                raise ValueError("Wrong row producer for " + row["Id"])
        elif op in ("model.n01.record.read-valuesrow", "model.n01.record.read-fieldsrow"):
            degree = int(owner.removeprefix("org.jooq.Record") or 0)
            (method,) = row["CSharpMethods"]
            member = "get_ValuesRow" if "valuesRow" in signature else "get_FieldsRow"
            if (method["DeclaringType"], method["MethodName"], method["ReturnType"], method["Parameters"]) != (
                "Korda.Orm.SqlRowRecord`1",
                member,
                "!0",
                [],
            ):
                raise ValueError("Wrong stored record row for " + row["Id"])
        elif op in ("row.components", "row.null-test") and owner == "org.jooq.Row":
            degree = None
            expected_name = {"size": "Size", "$fields": "Fields", "isNull": "IsNull", "isNotNull": "IsNotNull"}[
                signature.split("(")[0].split()[-1]
            ]
            methods = row["CSharpMethods"]
            if (
                len(methods) != 23
                or {m["GenericArity"] for m in methods} != set(range(23))
                or any(m["MethodName"] != expected_name for m in methods)
            ):
                raise ValueError("Incomplete stored row components for " + row["Id"])
        else:
            continue
        if row["Disposition"] != "accepted":
            raise ValueError("Missing admitted declaration " + row["Id"])
        yield row, degree


def source(degree):
    typed = degree > 0
    width = degree or 2
    indices = range(width)

    def values(final):
        return [f"{10 + i}" for i in range(width - 1)] + [final]

    def field_row(expressions):
        fields = ", ".join(f"Sql.Value({v})" for v in expressions)
        argument = fields if typed else f"new IField[] {{ {fields} }}"
        return f"Sql.Row({argument})"

    left = field_row(values("value"))
    right = field_row(values("expected"))

    def boolean(condition):
        return f"Sql.Select(Sql.One()).Where({condition}).FirstOrDefault(s)"

    cases = []

    def add(name, expression, samples):
        cases.append((name, expression, samples))

    compare = [(7, 7, 1), (7, 3, 0)]
    if typed:
        add("Raw", boolean(f"Sql.RowValues({', '.join(values('value'))}).Eq({right})"), compare)
        stored = f"new Row<{', '.join('int' for _ in indices)}>({', '.join(values('expected'))})"
        for member, expected_value in [("FieldsRow", 7), ("ValuesRow", 3)]:
            add(
                member,
                f"Sql.Select({left}.Record({stored}).{member}.Field{width}()).Single(s)",
                [(7, 3, expected_value)],
            )
    else:
        boxed = "new object?[] { 10, value }"
        for name, seq in [
            ("Raw", boxed),
            ("RawSequence", f"(System.Collections.Generic.IEnumerable<object?>){boxed}"),
        ]:
            add(name, boolean(f"Sql.RowValues({seq}).Eq({right})"), compare)

    add("FieldRow", boolean(f"{left}.Eq({right})"), compare)
    add("Size", f"Sql.Select(Sql.Value({left}.Size())).Single(s)", [(7, 3, width)])
    right_variable = (
        "Sql.Row(new IField[] { " + ", ".join(f"Sql.Value({v})" for v in values("expected")) + " })"
    )
    add("Fields", boolean(f"Sql.Row({left}.Fields()).Eq({right_variable})"), compare)
    nullable_fields = [f"Sql.Value((int?)value, SqlTypes.NullableInt32)" for _ in indices]
    nullable_fields[-1] = "Sql.Value((int?)expected, SqlTypes.NullableInt32)"

    def check_null(method, mode):
        fields = ", ".join(nullable_fields).replace("(int?)value", mode[0]).replace("(int?)expected", mode[1])
        operand = fields if typed else f"new IField[] {{ {fields} }}"
        return boolean(f"Sql.Row({operand}).{method}()")

    for method in ("IsNull", "IsNotNull"):
        for name, mode, is_null, non_null in [
            ("Present", ("(int?)value", "(int?)expected"), False, True),
            ("Empty", ("(int?)null", "(int?)null"), True, False),
            ("Partial", ("(int?)null", "(int?)expected"), False, width == 1),
        ]:
            add(
                method + name,
                check_null(method, mode),
                [(7, 3, int(is_null if method == "IsNull" else non_null))],
            )

    items = "new int[] { value, expected }"
    expressions = [f"item => Sql.Value(item + {i})" for i in indices]
    selectors = ", ".join(expressions)
    fields = field_row([f"3 + {i}" for i in indices])
    for name in ("ToRowList", "ToRowArray"):
        if typed:
            call = f"SqlRows.{name}({items}, {selectors})"
        else:
            call = f"SqlRows.{name}<int>({items}, new System.Func<int, IField>[] {{ {selectors} }})"
        add(name, boolean(f"{fields}.In({call})"), [(3, 7, 1), (7, 3, 1), (5, 7, 0)])

    return cases


def write(path):
    inventory = list(declarations())
    if len(inventory) != 142:
        raise ValueError(f"Expected 142 declaration records but found {len(inventory)}")
    path.mkdir(parents=True, exist_ok=True)
    root = FAMILY.parents[5]
    sys.path.insert(0, str(root))
    from eng.orm.catalog.verify import BINDINGS, binding_key, source_catalog

    registered = {binding_key(row): row["DocumentationId"] for row in json.loads(BINDINGS.read_bytes())["Bindings"]}
    for degree in range(23):
        endpoints = set()
        for row, owner_degree in inventory:
            for target in row["CSharpMethods"]:
                if owner_degree == degree or (owner_degree is None and target["GenericArity"] == degree):
                    endpoints.add(registered[source_catalog.public_method_key(target)])
        (path / f"RowConstruction{degree:02}.ids").write_text("\n".join(sorted(endpoints))+"\n")
        cases = source(degree)
        code = ["using Korda.Orm;", "using Korda.Orm.Execution;"]
        for side in ("Compiled", "Original"):
            if side == "Original":
                code.append(
                    '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary row construction and collection control.")]'
                )
            code += [f"internal static class {side}RowConstruction{degree}", "{"]
            for name, expr, _ in cases:
                code.append(f"    internal static int {name}(int value, int expected, OrmSession s) => {expr};")
            if degree == 0:
                code.append(
                    "    internal static int StoredValues(int candidate, DynamicRecord input, OrmSession s) => Sql.Select(Sql.One()).Where(Sql.Row(new IField[] { Sql.Value(10), Sql.Value(7) }).Record(input).ValuesRow.Eq(Sql.Row(new IField[] { Sql.Value(10), Sql.Value(candidate) }))).FirstOrDefault(s);"
                )
            code.append("}")
        code += [
            f"internal static class CheckRowConstruction{degree}",
            "{",
            "    internal static void Run(OrmSession s)",
            "    {",
        ]
        if degree == 0:
            code += ["        var stored = SourceRow(s);"]
        for side in ("Compiled", "Original"):
            if degree == 0:
                code.append(
                    f'        if ({side}RowConstruction0.StoredValues(3,stored,s) != 1 || {side}RowConstruction0.StoredValues(7,stored,s) != 0) throw new System.Exception("Variable stored values");'
                )
            for name, _, samples in cases:
                for first, second, expected in samples:
                    code.append(
                        f'        if ({side}RowConstruction{degree}.{name}({first}, {second}, s) != {expected}) throw new System.Exception("{side}.Row{degree}.{name}({first}, {second})");'
                    )
        code += ["    }", "}"]
        if degree == 0:
            code[-1:-1] = [
                '    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the physical stored values control.")]',
                '    private static DynamicRecord SourceRow(OrmSession session) {',
                '        var source = Table.Define(Sql.Name("orm_row_source_admission"));',
                '        return Sql.SelectDynamic(source.Column("a", SqlTypes.Int32), source.Column("b", SqlTypes.Int32)).From(source).Single(session);',
                '    }',
            ]
        (path / f"RowConstruction{degree:02}.cs").write_text("\n".join(code) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
