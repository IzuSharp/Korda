"""Build ordinary and compiled E03 cases from their registered CLR and pinned Java declarations."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from case_sources import control
from cte_degrees import write_groups
from scalar_operators import documentation_id


OPERATIONS = {"scalar.concat", "scalar.concatWs", "scalar.md5", "scalar.regexpReplaceAll", "scalar.regexpReplaceFirst"}


def token(value):
    return "(string?)null" if value is None else json.dumps(value, ensure_ascii=False)


def field(value, nullable=False):
    witness = "string?" if nullable or value is None else "string"
    descriptor = "SqlTypes.NullableText" if witness == "string?" else "SqlTypes.Text"
    return f"Sql.Literal<{witness}>({token(value)}, {descriptor})"


def argument(value, kind, nullable):
    if kind == "System.String":
        return token(value)
    if kind == "Korda.Orm.Field`1<System.String>":
        return field(value, nullable)
    raise ValueError(kind)


def array_argument(kind, values):
    if kind == "System.String[]":
        return "new string?[] { " + ", ".join(map(token, values)) + " }"
    result = "new Field<string?>[] { " + ", ".join(field(value, True) for value in values) + " }"
    if "IReadOnlyCollection" in kind:
        return "(System.Collections.Generic.IReadOnlyCollection<Field<string?>>)" + result
    if kind == "Korda.Orm.Field`1<System.String>[]":
        return result
    raise ValueError(kind)


def samples(operation, method):
    owner = method["DeclaringType"].rsplit(".", 1)[-1]
    name = method["MethodName"]
    kinds = [p["Type"] for p in method["Parameters"]]
    nullable = name.endswith("Nullable")

    def call(args):
        return f"{owner}.{name}(" + ", ".join(args) + ")"

    if operation in {"scalar.md5", "scalar.regexpReplaceAll", "scalar.regexpReplaceFirst"}:
        if operation == "scalar.md5":
            values, expected = ["abc"], "900150983cd24fb0d6963f7d28e17f72"
        else:
            values = ["za1/aa2/aa3", "a+[0-9]", "<>"]
            expected = "z<>/<>/<>" if operation == "scalar.regexpReplaceAll" else "z<>/aa2/aa3"
        yield "Values", control(call([argument(v, k, nullable) for v, k in zip(values, kinds, strict=True)]), token(expected))
        if nullable:
            values[0] = None
            yield "Null", control(call([argument(v, k, True) for v, k in zip(values, kinds, strict=True)]), "null")
    elif operation == "scalar.concatWs":
        for label, separator, values, expected in (
                ("Ordered", "|", ["A", None, "", "Z"], "A||Z"),
                ("NullSeparator", None, ["A", "Z"], None),
                ("AllNull", "|", [None, None], "")):
            args = [argument(separator, kinds[0], True), array_argument(kinds[1], values)]
            yield label, control(call(args), token(expected))
    elif kinds[-1] == "System.Char[]":
        chars = "new char[] { '[', (char)0xD83D, (char)0xDE00, ']' }"
        yield "Characters", control(call([field("X"), chars]), token("X[😀]"))
    elif kinds[-1].endswith("[]"):
        standalone = len(kinds) == 1
        for label, values in (("Ordered", ["α", "", "Z"]), ("Empty", []), ("NullMember", ["a", None, "z"])):
            args = [] if standalone else [field("X", True)]
            expected = None if (not values and standalone or None in values) else ("" if standalone else "X") + "".join(values)
            yield label, control(call(args + [array_argument(kinds[-1], values)]), token(expected))
        if kinds[-1] == "Korda.Orm.Field`1<System.String>[]":
            for label, number, expected in (("Mixed", "(int?)-42", "-42λ"), ("MixedNull", "(int?)null", None)):
                cast = f"Sql.Literal<int?>({number}).Cast(SqlTypes.NullableText)"
                tail = "new Field<string?>[] { " + (cast + ", " if standalone else "") + field("λ", True) + " }"
                yield label, control(call([tail] if standalone else [cast, tail]), token(expected))
    elif kinds[-1].startswith("Korda.Orm.Param"):
        for value in (("Z", None) if nullable else ("Z",)):
            slots = [("slot", token(value), "SqlTypes.NullableText" if nullable else "SqlTypes.Text")]
            yield "Null" if value is None else "Value", control(call([field("A", nullable), "slot"]),
                  token(None if value is None else "A" + value), slots)
    else:
        for label, inputs, expected in (("Value", ["α", "Z"], "αZ"), ("Null", [None, "Z"], None)):
            if nullable or label == "Value":
                args = [argument(value, kind, nullable) for value, kind in zip(inputs, kinds, strict=True)]
                yield label, control(call(args), token(expected))


def write(directory, only=None):
    root = Path(__file__).resolve().parents[4]
    signatures = json.loads((root / "src/Orm/Language/Catalog/operations/E03.json").read_bytes())["Signatures"]
    groups, records = defaultdict(list), []
    for row in signatures:
        operation, name = row["OperationId"], row["Id"]
        if operation not in OPERATIONS or not row["CSharpMethods"] or (only is not None and name not in only):
            continue
        for index, binding in enumerate(row["CSharpMethods"]):
            for label, variants in samples(operation, binding):
                for expression, scenario in variants:
                    owner = row["DeclaringType"].rsplit(".", 1)[-1]
                    method = "Text" + owner + name.rsplit(".", 1)[-1] + str(index) + label + scenario
                    operation_name = operation.split(".")[-1]
                    group = "PinnedText" + operation_name[0].upper() + operation_name[1:]
                    group += "Value" if scenario == "Scalar" else "Bound"
                    groups[group].append((method, expression, 1, False))
                    records.append(dict(group=group, method=method, source=name, symbol=documentation_id(binding),
                                        operation=operation, scenario=scenario, renderAndBind=scenario != "Scalar"))
    sources = {row["source"] for row in records}
    if (only is not None and sources != only) or (only is None and len(sources) != 19):
        raise ValueError(f"Unexpected E03 declarative source set: {len(sources)}.")
    if len({(row["group"], row["method"]) for row in records}) != len(records):
        raise ValueError("Two E03 source cases generated the same method.")
    directory.mkdir(parents=True, exist_ok=True)
    write_groups(directory, groups, "Compare ordinary text results and physical capability rejections.")
    (directory / "text-function-sources.json").write_text(json.dumps(records, indent=2) + "\n")
    return records


if __name__ == "__main__":
    write(Path(sys.argv[1]))
