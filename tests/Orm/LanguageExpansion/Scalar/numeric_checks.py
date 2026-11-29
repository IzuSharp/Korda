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
