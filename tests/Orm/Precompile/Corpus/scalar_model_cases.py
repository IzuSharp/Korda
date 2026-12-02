"""Project named QOM operands through typed getters and immutable model replacements."""
from datetime import date, datetime
import json
from pathlib import Path
import re
import sys
from uuid import UUID

LANGUAGE_FIXTURES = Path(__file__).resolve().parents[2] / "LanguageExpansion" / "Scalar"
sys.path.insert(0, str(LANGUAGE_FIXTURES))
from qom_checks import PARENTS, fixture


def literal(carrier, position, nullable_text=False):
    # Distinct values on every role detect accidentally reading a sibling or retaining the old model.
    value = 5 + position
    if carrier == "System.Int32":
        descriptor, token = "Int32", str(value)
    elif carrier == "System.Double":
        descriptor, token = "Float64", f"{value}D"
    elif carrier == "System.String":
        value = f"operand-{position}"
        descriptor, token = "Text", json.dumps(value)
        if nullable_text:
            descriptor, token = "NullableText", f"(string?){token}"
    elif carrier == "System.Byte[]":
        value = bytes([0, position + 1, 253])
        descriptor, token = "Binary", "new byte[] { " + ", ".join(map(str, value)) + " }"
    elif carrier == "System.DateOnly":
        value = date(2000 + position, 3, 5)
        descriptor, token = "Date", f"new DateOnly({value.year}, 3, 5)"
    elif carrier == "System.DateTime":
        value = datetime(2000 + position, 3, 5, 9, 45, 7)
        descriptor, token = "Timestamp", f"new DateTime({value.year}, 3, 5, 9, 45, 7)"
    elif carrier == "System.Guid":
        value = UUID(bytes=bytes([position]) + bytes(range(1, 16)))
        descriptor, token = "Uuid", f'new Guid("{value}")'
    else:
        raise ValueError(f"Unconfigured QOM fixture type {carrier}")
    return f"Sql.Literal({token}, SqlTypes.{descriptor})", value, descriptor


def model_roles(family, operations):
    roles = json.loads((LANGUAGE_FIXTURES / "qom_roles.json").read_bytes())[family]
    by_operation = {operation["OperationId"]: operation for operation in operations}
    result = {}
    for owner, fields in roles.items():
        operation = PARENTS.get(owner, "scalar." + owner[0].lower() + owner[1:])
        types, factory = fixture(owner, by_operation[operation], fields)
        arguments = [literal(t, n, owner == "ConcatWs") for n, t in enumerate(types)]
        model = re.sub(r"\ba(\d+)\b", lambda m: arguments[int(m[1])][0], factory)
        for role, (index, _, kind) in fields.items():
            name = owner + role[:1].upper() + role[1:]
            for change in [False, True]:
                method = ("With" if change else "Get") + name
                receiver = model
                if kind == "part":
                    if change:
                        receiver += f".{method}(SqlDatePart.Year)"
                    part = receiver + f".Get{name}()"
                    if owner == "DateAdd":
                        part += "!.Value"
                    expression = f"Sql.Literal({part}.ToSql())"
                    expected, carrier = ("year" if change else "month"), "System.String"
                elif kind == "list":
                    # Observe the second role value to distinguish an ordered list from its first element.
                    field, expected, descriptor = arguments[index + 1]
                    if change:
                        field, expected, descriptor = literal(types[index], index + 7, True)
                        receiver += f".{method}(new Field<string?>[] {{ {arguments[index][0]}, {field} }})"
                    expression = receiver + f".Get{name}()[1].AsField(SqlTypes.{descriptor})"
                    carrier = types[index]
                else:
                    carrier = types[index]
                    field, expected, descriptor = arguments[index]
                    if change:
                        field, expected, descriptor = literal(carrier, index + 7, owner == "ConcatWs")
                        receiver += f".{method}({field})"
                    expression = receiver + f".Get{name}()!.AsField(SqlTypes.{descriptor})"
                result[method] = expression, expected, carrier
    return result
