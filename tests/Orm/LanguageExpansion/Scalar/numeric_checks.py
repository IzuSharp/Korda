"""Close the source-mapped NumericFields overloads and invoke each in the native consumer."""
import json

TYPES = {"System.Int16": ("short", "Int16"), "System.Int32": ("int", "Int32"),
         "System.Int64": ("long", "Int64"), "System.Single": ("float", "Float32"),
         "System.Double": ("double", "Float64"), "System.Decimal": ("decimal", "Decimal")}


def operand(metadata):
    wrapper = ""
    for item in ("Field", "Param"):
        prefix = f"Korda.Orm.{item}`1<"
        if metadata.startswith(prefix):
            wrapper, metadata = item, metadata[len(prefix):-1]
    nullable = metadata.startswith("System.Nullable`1<")
    if nullable:
        metadata = metadata[len("System.Nullable`1<"):-1]
    carrier, sql_type = TYPES[metadata]
    sql_type = ("Nullable" if nullable else "") + sql_type
    value = f"({carrier}{'?' if nullable else ''})2"
    arg = (f"Sql.Literal({value}, SqlTypes.{sql_type})" if wrapper == "Field" else
           f'Sql.Param("rhs", SqlTypes.{sql_type})' if wrapper == "Param" else value)
    return arg, sql_type, wrapper == "Field"


def consumer(root):
    catalogue = json.loads((root / "src/Orm/Language/Catalog/operations/E01.json").read_text())
    methods = [m for o in catalogue["Operations"] if o["SemanticConstructor"] == "Korda.Orm.SqlSemanticBuilder.PromotedArithmetic"
               for m in o["CSharpMethods"]]
    if len(methods) != len({json.dumps(m, sort_keys=True) for m in methods}) or not methods:
        raise ValueError("Missing or duplicated NumericFields method identities")
    lines = ["    private static void VerifyNumericBindings(ref int total)", "    {"]
    for m in methods:
        operands = [operand(p["Type"]) for p in m["Parameters"]]
        rhs = operands[1][0] if len(operands) > 1 else ""
        name = m["MethodName"]
        expr = f"{operands[0][0]}.{name}({rhs})"
        shape = "unary" if len(operands) == 1 else "field" if operands[1][2] else "parameter"
        _, result, _ = operand(m["ReturnType"])
        lines.append(f'        CheckNumeric({expr}, ArithmeticKind.{name}, "{shape}", SqlTypes.{result}, ref total);')
    return [*lines, "    }"]


def temporal_consumer(root):
    operations = json.loads((root / "src/Orm/Language/Catalog/operations/E01.json").read_text())["Operations"]
    methods = next(o["CSharpMethods"] for o in operations if o["OperationId"] == "temporal.trunc")
    lines = ["    private static void VerifyTemporalBindings(ref int total)", "    {",
             "        var original = Sql.Literal(7, SqlTypes.Int32);",
             '        Check(ReferenceEquals(original, Sql.UnaryPlus(original)), "Unary plus retains the original field.");', "        total++;"]
    for method in methods:
        t = method["Parameters"][0]["Type"]
        field, nullable, date = t.startswith("Korda.Orm.Field"), "Nullable" in t, "DateOnly" in t
        clr = ("DateOnly" if date else "DateTime") + ("?" if nullable else "")
        descriptor = ("Nullable" if nullable else "") + ("Date" if date else "Timestamp")
        value = "new DateOnly(2024, 2, 29)" if date else "new DateTime(2024, 2, 29, 12, 34, 56)"
        arg = f"({clr})({value})"
        if field:
            arg = f"Sql.Literal({arg}, SqlTypes.{descriptor})"
        call = f"Sql.{method['MethodName']}({arg}, SqlDatePart.Month)"
        roles = "FF" if field else "VF"
        lines.append(f'        CheckBinding({call}, FunctionId.Trunc, "{roles}", SqlTypes.{descriptor}, ref total);')
    return [*lines, "    }"]


def shift_consumer(root):
    operations = json.loads((root / "src/Orm/Language/Catalog/operations/E05.json").read_text())["Operations"]
    lines = ["    private static void VerifyShiftBindings(ref int total)", "    {"]
    for op in operations:
        difference = op["SemanticConstructor"].endswith(".TemporalDifference")
        if not difference and op["SemanticConstructor"] != "Korda.Orm.SqlSemanticBuilder.TemporalShift":
            continue
        for m in op["CSharpMethods"]:
            params = m["Parameters"][1:] if difference else m["Parameters"]
            date = "System.DateOnly" in params[0]["Type"]
            name = "Date" if date else "Timestamp"
            value = "new DateOnly(2024, 2, 29)" if date else "new DateTime(2024, 2, 29, 12, 34, 56)"
            nullable = m["MethodName"].endswith("Nullable")
            values = []
            roles = ""
            first = "DateOnly" if date else "DateTime"
            for p, dt, sql, v in zip(params, (first, first if difference else "int"), (name, name if difference else "Int32"), (value, value if difference else "2")):
                arg = f"({dt}{'?' if nullable else ''})({v})"
                field = p["Type"].startswith("Korda.Orm.Field")
                values.append(f"Sql.Literal({arg}, SqlTypes.{('Nullable' if nullable else '') + sql})" if field else arg)
                roles += "F" if field else "V"
            if difference:
                values.insert(0, "SqlDatePart.Month")
            elif len(params) == 3:
                values.append("SqlDatePart.Month")
            fn = m["MethodName"].removesuffix("Nullable")
            call = f"Sql.{m['MethodName']}(" + ", ".join(values) + ")"
            result = ("Nullable" if nullable else "") + "Int32" if difference else "Nullable" + name
            if difference or len(params) == 3:
                roles += "F"
            lines.append(f'        CheckBinding({call}, FunctionId.{fn}, "{roles}", SqlTypes.{result}, ref total);')
    return [*lines, "    }"]
