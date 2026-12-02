"""Build typed queries and ordinary controls for scalar source operations and QOM operands."""
import argparse
from dataclasses import dataclass, replace
from datetime import date, datetime, time, timedelta
from uuid import UUID
from scalar_model_cases import model_roles
from scalar_math_cases import math_case
from scalar_temporal_cases import temporal_case
from scalar_text_cases import text_or_binary
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[4]
TYPES = {"Int16": ("short", "Int16"), "Int32": ("int", "Int32"), "Int64": ("long", "Int64"),
         "Single": ("float", "Float32"), "Double": ("double", "Float64")}
# Arguments exercise ordering as well as signed results. The expected values are independent of SQL rendering.
NUMERIC = {
    "Add": ((8, 3), 11), "Subtract": ((8, 3), 5), "Multiply": ((8, 3), 24), "Divide": ((9, 3), 3),
    "IntegerDivide": ((8, 3), 2), "Modulo": ((8, 3), 2), "Negate": ((8,), -8), "Abs": ((-8,), 8),
}
BITS = {
    "BitAnd": ((13, 6), 4), "BitOr": ((13, 6), 15), "BitXor": ((13, 6), 11),
    "BitNand": ((13, 6), -5), "BitNor": ((13, 6), -16), "BitXNor": ((13, 6), -12),
    "BitNot": ((13,), -14), "BitCount": ((13,), 3), "BitGet": ((21, 2), 1),
    "Shl": ((5, 2), 20), "Shr": ((-8, 2), -2),
}
MATH = {"Abs": ((-8,), 8), "Minus": ((8,), -8), "Neg": ((8,), -8), "Sign": ((-8,), -1),
        "Ceil": ((1.23,), 2), "Floor": ((1.23,), 1), "Square": ((3,), 9)}

@dataclass(frozen=True)
class Case:
    symbol: str
    operation: str
    expression: str
    expected: int | float | str | bytes | UUID | date | datetime | time | timedelta
    nullable_expression: str | None = None
    result_carrier: str = ""


def documentation_id(method):
    def name(t):
        return re.sub(r"`\d+<", "{", t).replace(">", "}").replace("!!", "``").replace("!", "`")
    arity = f"``{method['GenericArity']}" if method["GenericArity"] else ""
    parameters = ",".join(name(p["Type"]) for p in method["Parameters"])
    return f"M:{method['DeclaringType']}.{method['MethodName']}{arity}" + (f"({parameters})" if parameters else "")


def operand(metadata, value):
    field = metadata.startswith("Korda.Orm.Field`1<")
    if field:
        metadata = metadata[len("Korda.Orm.Field`1<"):-1]
    nullable = metadata.startswith("System.Nullable`1<")
    if nullable:
        metadata = metadata[len("System.Nullable`1<"):-1]
    if not metadata.startswith("System.") or metadata[7:] not in TYPES:
        return None
    carrier, descriptor = TYPES[metadata[7:]]
    text = f"({carrier}{'?' if nullable else ''})({value})"
    if field:
        text = f"Sql.Literal({text}, SqlTypes.{'Nullable' if nullable else ''}{descriptor})"
    return text, nullable


def direct(method, operation):
    name = method["MethodName"]
    owner = method["DeclaringType"]
    basic = name.removesuffix("Nullable")
    if owner == "Korda.Orm.NumericFields":
        spec = NUMERIC.get(basic)
    elif owner == "Korda.Orm.Sql":
        spec = BITS.get(basic) or MATH.get(basic)
        if basic == "Chr":
            spec = ((65,), "A")
        if basic == "BitSet":
            spec = ((21, 1), 23) if len(method["Parameters"]) == 2 else ((7, 1, 0), 5)
    else:
        return None
    if spec is None:
        return None
    values, expected = spec
    params = [p["Type"] for p in method["Parameters"]]
    if len(params) != len(values):
        return None
    args = [operand(t, value) for t, value in zip(params, values)]
    if any(arg is None for arg in args):
        return None
    def call(items):
        if owner == "Korda.Orm.NumericFields":
            return f"{items[0]}.{name}({', '.join(items[1:])})"
        return f"Sql.{name}({', '.join(items)})"
    expression = call([arg[0] for arg in args])
    nullable = next((i for i, (_, allows_null) in enumerate(args) if allows_null), None)
    null_expression = None
    if nullable is not None:
        items = [arg[0] for arg in args]
        items[nullable] = operand(params[nullable], "null")[0]
        null_expression = call(items)
    return Case(documentation_id(method), operation, expression, expected, null_expression)


def bit_model(method, operation, roles):
    match = re.fullmatch(r"(Get|With)(BitCount|BitGet|BitSet|Shl|Shr)(Value|Bit|Count|NewValue)", method["MethodName"])
    if not match:
        return None
    action, parent, role = match.groups()
    index = roles[parent][role[0].lower()+role[1:]][0]
    values = {"BitCount": [13], "BitGet": [21, 2], "BitSet": [7, 1, 0], "Shl": [5, 2], "Shr": [-8, 2]}[parent]
    def field(number):
        return f"Sql.Literal({number})"
    original = "Sql." + parent + "(" + ", ".join(map(field, values)) + ")"
    if action == "Get":
        expression = original + "." + method["MethodName"] + "()!.AsField(SqlTypes.Int32)"
        expected = values[index]
    else:
        replacement = 1 if role != "Value" else 3
        expr = original + "." + method["MethodName"] + "(" + field(replacement) + ")"
        expression = expr + ".Get" + parent + role + "()!.AsField(SqlTypes.Int32)"
        expected = replacement
    return Case(documentation_id(method), operation, expression, expected)


CALENDAR = {"Year": 2000, "Month": 1, "Day": 1, "DayOfWeek": 7, "IsoDayOfWeek": 6,
            "DayOfYear": 1, "Week": 52, "Quarter": 1, "Century": 20, "Decade": 200, "Millennium": 2}


def calendar_or_uuid(method, operation):
    name = method["MethodName"]
    function = name.removesuffix("Nullable")
    if method["DeclaringType"] != "Korda.Orm.Sql" or len(method["Parameters"]) != 1:
        return None
    source = method["Parameters"][0]["Type"]
    field = source.startswith("Korda.Orm.Field`1<")
    nullable = name.endswith("Nullable")
    if function in CALENDAR:
        if "System.DateOnly" not in source:
            return None
        # January 1 is still in the previous ISO week-year, and the year is on a century boundary.
        carrier = "DateOnly?" if nullable else "DateOnly"
        value = f"({carrier})new DateOnly(2000, 1, 1)"
        absent = f"({carrier})null"
        descriptor = "SqlTypes.NullableDate" if nullable else "SqlTypes.Date"
        if field:
            value = f"Sql.Literal({value}, {descriptor})"
            absent = f"Sql.Literal({absent}, {descriptor})"
        expected = CALENDAR[function]
    elif function == "BinToUuid" and "System.Byte[]" in source:
        expected = UUID("00112233-4455-6677-8899-aabbccddeeff")
        value = "new byte[] { " + ", ".join(map(str, expected.bytes)) + " }"
        absent = "(byte[]?)null"
        if field:
            value = f"Sql.Value<byte[]?>({value})" if nullable else f"Sql.Value({value}, SqlTypes.Binary)"
            absent = f"Sql.Value<byte[]?>({absent})"
    else:
        return None
    return Case(documentation_id(method), operation, f"Sql.{name}({value})", expected,
                f"Sql.{name}({absent})" if nullable else None)


def corpus():
    roles = json.loads((ROOT / "tests/Orm/LanguageExpansion/Scalar/qom_roles.json").read_bytes())["E02"]
    by_symbol = {}
    for family in ["E01", "E02", "E03", "E04", "E05", "E06"]:
        data = json.loads((ROOT / f"src/Orm/Language/Catalog/operations/{family}.json").read_bytes())
        models = model_roles(family, data["Operations"])
        for operation in data["Operations"]:
            for method in operation["CSharpMethods"]:
                candidate = direct(method, operation["OperationId"]) or calendar_or_uuid(method, operation["OperationId"])
                if candidate is None and family in ("E03", "E04") and (text_case := text_or_binary(method)) is not None:
                    candidate = Case(documentation_id(method), operation["OperationId"], *text_case)
                if candidate is None and family == "E05" and (clock := temporal_case(method, operation["OperationId"])) is not None:
                    candidate = Case(documentation_id(method), operation["OperationId"], *clock,
                                     result_carrier="System.Int32" if method["GenericArity"] else "")
                if candidate is None and family == "E02":
                    candidate = bit_model(method, operation["OperationId"], roles)
                if candidate is None and method["DeclaringType"] == "Korda.Orm.ScalarModelOperations":
                    expr, expected, carrier = models[method["MethodName"]]
                    candidate = Case(documentation_id(method), operation["OperationId"], expr, expected, result_carrier=carrier)
                if candidate is not None:
                    sql_field = "Korda.Orm.Field`1<"
                    result = method["ReturnType"]
                    if method["DeclaringType"] == "Korda.Orm.ScalarModelOperations":
                        # The final projection recovers the named operand or its structural date part.
                        result = candidate.result_carrier or "System.Int32"
                    elif result.startswith(sql_field):
                        result = result[len(sql_field):-1]
                        if result.startswith("System.Nullable`1<"):
                            result = result[len("System.Nullable`1<"):-1]
                    if result == "!!0" and candidate.result_carrier:
                        result = candidate.result_carrier
                    if not result.startswith("System."):
                        raise ValueError("Missing scalar projection carrier for " + candidate.symbol)
                    candidate = replace(candidate, result_carrier=result)
                    if candidate.symbol in by_symbol and by_symbol[candidate.symbol] != candidate:
                        raise ValueError(f"Inconsistent scalar corpus entry {candidate.symbol}")
                    by_symbol[candidate.symbol] = candidate
    return sorted(by_symbol.values(), key=lambda case: case.symbol)


def encoded_expected(value):
    if isinstance(value, bytes):
        return {"hex": value.hex()}
    if isinstance(value, (date, time)):
        return value.isoformat()
    if isinstance(value, timedelta):
        return ((value.days * 86400 + value.seconds) * 1_000_000 + value.microseconds) * 10
    if isinstance(value, UUID):
        return str(value)
    return value


def write(directory, *, model_only=False, temporal_only=False, math_only=False):
    directory.mkdir(parents=True, exist_ok=True)
    rows = []
    if math_only:
        operations = json.loads((ROOT / "src/Orm/Language/Catalog/operations/E01.json").read_bytes())["Operations"]
        cases = {documentation_id(m): Case(documentation_id(m), op["OperationId"], *observed, result_carrier="System.Double")
                 for op in operations for m in op["CSharpMethods"] if (observed := math_case(m, operand)) is not None}
        operators = [cases[symbol] for symbol in sorted(cases)]
    else:
        operators = corpus()
    if model_only:
        operators = [case for case in operators if case.symbol.startswith("M:Korda.Orm.ScalarModelOperations.")]
    if temporal_only:
        methods = json.loads((ROOT / "src/Orm/Language/Catalog/operations/E05.json").read_bytes())["Operations"]
        temporal_symbols = {documentation_id(m) for op in methods for m in op["CSharpMethods"]
                            if temporal_case(m, op["OperationId"]) is not None}
        operators = [case for case in operators if case.symbol in temporal_symbols]
    for start in range(0, len(operators), 32):
        group_index = start // 32
        group = operators[start:start + 32]
        class_name = f"ScalarOperators{group_index:02}"
        source = ["#nullable enable", "using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        for control in [False, True]:
            suffix = "Off" if control else "Compiled"
            policy = 'Off, Reason = "Original scalar query."' if control else "Require"
            source.extend([f"[SqlPrecompile(SqlPrecompilePolicy.{policy})]", f"internal static class {class_name}{suffix}", "{"])
            for index, case in enumerate(group):
                forms = [(f"Value{index}", case.expression, case.expected)]
                if case.nullable_expression:
                    # The pinned Chr uses CHAR on SQLite and the MySQL family. Their SQL NULL
                    # argument produces U+0000 or empty text respectively. PostgreSQL CHR returns NULL.
                    null_result = {"PostgreSql": None, "Sqlite": "\0", "MySql": "", "MariaDb": ""} if case.operation == "scalar.chr" else None
                    forms.append((f"Null{index}", case.nullable_expression, null_result))
                for label, expr, expected in forms:
                    source.append(f"    internal static object? {label}(OrmSession session) => Sql.Select({expr}).Single(session);")
                    if not control:
                        rows.append(dict(group=class_name, method=label, symbol=case.symbol, operation=case.operation, carrier=case.result_carrier,
                                         expected=encoded_expected(expected)))
            source.append("}")
        source.extend([f"internal static class {class_name}Checks", "{", "    internal static void Verify(OrmSession session, DatabaseFamily family)", "    {",
                       "        var failures = new System.Collections.Generic.List<Exception>();",
                       "        void Check(string label, Func<OrmSession, object?> read, Type carrier, object? expected)",
                       "        {",
                       "            try",
                       "            {",
                       "                var actual = read(session);",
                       "                bool match = actual is null ? expected is null : actual.GetType() == carrier && expected switch",
                       "                {",
                       "                    byte[] bytes => actual is byte[] result && result.AsSpan().SequenceEqual(bytes),",
                       "                    int integer => Convert.ToDouble(actual) == integer,",
                       "                    double number => actual is double real && Math.Abs(real - number) <= 1e-11 * Math.Max(1, Math.Abs(number)),",
                       "                    _ => Equals(actual, expected)",
                       "                };",
                       "                if (!match) throw new InvalidOperationException($\"Received {actual?.GetType().Name}: {actual}, expected {expected}.\");",
                       "            }",
                       "            catch (Exception problem) { failures.Add(new InvalidOperationException(label, problem)); }",
                       "        }"])
        for item in [r for r in rows if r["group"] == class_name]:
            label = item["method"]
            expected = item["expected"]
            if isinstance(expected, dict) and "PostgreSql" in expected:
                families = ", ".join(f"DatabaseFamily.{family} => {json.dumps(value) if value is not None else '(string?)null'}"
                                     for family, value in expected.items())
                value = f"family switch {{ {families}, _ => throw new InvalidOperationException() }}"
            elif expected is None:
                value = "null"
            elif isinstance(expected, dict):
                value = f'Convert.FromHexString("{expected["hex"]}")'
            elif item["carrier"] == "System.Guid":
                value = f'new Guid("{expected}")'
            elif item["carrier"] == "System.DateOnly":
                day = date.fromisoformat(expected)
                value = f"new DateOnly({day.year}, {day.month}, {day.day})"
            elif item["carrier"] == "System.TimeOnly":
                t = time.fromisoformat(expected)
                value = f"new TimeOnly({t.hour}, {t.minute}, {t.second})"
            elif item["carrier"] == "System.TimeSpan":
                value = f"TimeSpan.FromTicks({expected}L)"
            elif item["carrier"] == "System.DateTime":
                t = datetime.fromisoformat(expected)
                value = f"new DateTime({t.year}, {t.month}, {t.day}, {t.hour}, {t.minute}, {t.second})"
            else:
                value = json.dumps(expected)
            for suffix in ["Compiled", "Off"]:
                tag = f"{class_name}.{label}/{suffix}"
                source.append(f'        Check("{tag}", {class_name}{suffix}.{label}, typeof({item["carrier"]}), {value});')
        source.append('        if (failures.Count != 0) throw new AggregateException(failures);')
        source.append("    }")
        if math_only:
            source.extend(["    internal static void VerifyDisabled(OrmSession session)", "    {",
                           "        static void Rejected(Func<OrmSession, object?> query, OrmSession session)",
                           "        {", "            try { query(session); }",
                           '            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "sqlite.compile-option.enable-math-functions") { return; }',
                           '            throw new InvalidOperationException("SQLite without the math option accepted " + query.Method.Name);',
                           "        }"])
            for row in (x for x in rows if x["group"] == class_name):
                for policy in ["Off", "Compiled"]:
                    source.append(f"        Rejected({class_name}{policy}.{row['method']}, session);")
            source.append("    }")
        source.append("}")
        (directory / (class_name + ".cs")).write_text("\n".join(source) + "\n")
    (directory / "scalar-operators.json").write_text(json.dumps(rows, indent=2) + "\n")
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    cohorts = parser.add_mutually_exclusive_group()
    cohorts.add_argument("--model-only", action="store_true", help="Generate the named QOM getter and replacement cohort.")
    cohorts.add_argument("--temporal-only", action="store_true", help="Generate the typed temporal arithmetic and extraction cohort.")
    cohorts.add_argument("--math-only", action="store_true", help="Generate the SQLite math extension profile and its disabled controls.")
    args = parser.parse_args()
    write(args.output, model_only=args.model_only, temporal_only=args.temporal_only, math_only=args.math_only)
