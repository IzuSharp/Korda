"""Expected mathematical values for the optional SQLite math-functions profile."""
import math

# Choose valid, distinguishable arguments. The reference values come from Python's math library.
UNARY = {
    "Acos": (0.25, math.acos), "Acosh": (2, math.acosh), "Acot": (2, lambda x: math.pi/2 - math.atan(x)),
    "Acoth": (2, lambda x: math.atanh(1/x)), "Asin": (0.25, math.asin), "Asinh": (-2, math.asinh),
    "Atan": (0.25, math.atan), "Atanh": (0.25, math.atanh), "Cbrt": (27, math.cbrt),
    "Cos": (0.75, math.cos), "Cosh": (0.75, math.cosh), "Cot": (0.75, lambda x: 1/math.tan(x)),
    "Coth": (0.75, lambda x: 1/math.tanh(x)), "Exp": (1.5, math.exp), "Ln": (8, math.log),
    "Log10": (125, math.log10), "Sin": (-0.75, math.sin), "Sinh": (-0.75, math.sinh),
    "Sqrt": (5, math.sqrt), "Tan": (0.75, math.tan), "Tanh": (0.75, math.tanh),
}
BINARY = {
    "Atan2": ((3, -2), math.atan2), "Log": ((27, 3), math.log),
    "Power": ((3, 4), math.pow), "Root": ((81, 4), lambda v, n: math.pow(v, 1/n)),
}


def math_case(method, operand):
    if method["DeclaringType"] != "Korda.Orm.Sql":
        return None
    name = method["MethodName"]
    base = name.removesuffix("Nullable")
    if base in UNARY:
        value, function = UNARY[base]
        values = (value,)
    elif base in BINARY:
        values, function = BINARY[base]
    else:
        return None
    parameters = method["Parameters"]
    if len(parameters) != len(values):
        return None
    args = [operand(p["Type"], value) for p, value in zip(parameters, values, strict=True)]
    if any(arg is None for arg in args):
        return None
    tokens = [token for token, _ in args]
    expression = f"Sql.{name}({', '.join(tokens)})"
    null_expression = None
    for index, (_, nullable) in enumerate(args):
        if nullable:
            tokens[index] = operand(parameters[index]["Type"], "null")[0]
            null_expression = f"Sql.{name}({', '.join(tokens)})"
            break
    return expression, function(*values), null_expression
