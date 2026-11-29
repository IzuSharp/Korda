"""Check maintained scalar operation signatures against public compiler documentation IDs."""
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET
import numeric_checks
import vendor_checks
import qom_checks


SCALAR_BUILDERS = {"Korda.Orm.SqlSemanticBuilder." + name for name in (
    "ScalarFunction", "TemporalTrunc", "TemporalShift", "TemporalDifference", "TemporalDuration",
    "TemporalClock", "TemporalExtract", "UnaryPlus",
)}


def doc_type(metadata):
    return re.sub(r"`\d+<", "{", metadata).replace(">", "}").replace("!!", "``")


def verify(root, xml):
    library = root / "src/Orm/Language"
    expected = {}
    source_methods = set()
    for family in ("E01", "E02", "E03", "E04", "E05", "E06"):
        source = (library / "Extended/Scalar" / f"Sql.{family}.cs").read_text()
        source_methods.update(re.findall(r"public static Field<[^>]+> (\w+)(?:<[^>]+>)?\(", source))
        catalogue = json.loads((library / "Catalog/operations" / f"{family}.json").read_text())
        if family == "E04":
            for row in catalogue["Signatures"]:
                if not row["DeclaringType"].startswith("org.jooq.util."):
                    continue
                first = row["Signature"].split("(", 1)[1].split(",")[0].split(")")[0].rsplit(" ", 1)[0]
                if first in ("byte[]", "Field<T>") and not row["CSharpMethods"]:
                    raise ValueError(f"Missing maintained vendor binary source binding for {row['Id']}")
        for operation in catalogue["Operations"]:
            if SCALAR_BUILDERS.isdisjoint(operation["SemanticConstructor"].split(" | ")):
                continue
            for method in operation["CSharpMethods"]:
                if method["DeclaringType"] != "Korda.Orm.Sql":
                    continue
                if method["Assembly"] != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null":
                    raise ValueError("Incorrect scalar declaring assembly")
                args = ",".join(doc_type(p["Type"]) for p in method["Parameters"])
                generics = f"``{method['GenericArity']}" if method["GenericArity"] else ""
                name = f"M:{method['DeclaringType']}.{method['MethodName']}{generics}" + (f"({args})" if args else "")
                if name in expected:
                    raise ValueError(f"Duplicate scalar method binding: {name}")
                expected[name] = operation["OperationId"]
    members = {item.attrib["name"] for item in ET.parse(xml).findall(".//member")}
    model_members = set()
    for i in range(1, 7):
        doc = json.loads((library / "Catalog/operations" / f"E0{i}.json").read_text())
        for operation in doc["Operations"]:
            if not operation["OperationId"].startswith("model.scalar."):
                continue
            for m in operation["CSharpMethods"]:
                args = ",".join(doc_type(p["Type"]) for p in m["Parameters"])
                arity = f"``{m['GenericArity']}" if m["GenericArity"] else ""
                model_members.add(f"M:{m['DeclaringType']}.{m['MethodName']}{arity}({args})")
    actual_models = {name for name in members if name.startswith(("M:Korda.Orm.ScalarModelOperations.", "M:Korda.Orm.DatePartNames."))}
    if model_members != actual_models or len(model_members) != 293:
        raise ValueError(f"Scalar model metadata mismatch: {model_members ^ actual_models}")
    numeric = [m for o in json.loads((library / "Catalog/operations/E01.json").read_text())["Operations"]
               if o["SemanticConstructor"] == "Korda.Orm.SqlSemanticBuilder.PromotedArithmetic" for m in o["CSharpMethods"]]
    numeric_ids = {f"M:{m['DeclaringType']}.{m['MethodName']}(" +
                   ",".join(doc_type(p["Type"]) for p in m["Parameters"]) + ")" for m in numeric}
    numeric_names = {m["MethodName"] for m in numeric}
    actual_numeric = {item for item in members if item.startswith("M:Korda.Orm.NumericFields.") and
                      item.split("(", 1)[0].rsplit(".", 1)[-1] in numeric_names}
    if not numeric_ids or numeric_ids != actual_numeric:
        raise ValueError("Promoted arithmetic public method identities differ from compiled documentation.")
    text_ops = json.loads((library / "Catalog/operations/E03.json").read_text())["Operations"]
    receiver_ids = {f"M:{m['DeclaringType']}.{m['MethodName']}(" +
                    ",".join(doc_type(p["Type"]) for p in m["Parameters"]) + ")"
                    for op in text_ops for m in op["CSharpMethods"] if m["DeclaringType"] == "Korda.Orm.TextFields"}
    text_receivers = {v for v in members if v.startswith("M:Korda.Orm.TextFields.") and "Like" not in v}
    if len(receiver_ids) != 12 or receiver_ids != text_receivers:
        raise ValueError(f"Text receiver identities differ from compiled metadata: {receiver_ids ^ text_receivers}")
    actual = {item.attrib["name"] for item in ET.parse(xml).findall(".//member")
              if re.match(r"^M:Korda\.Orm\.Sql\.(\w+)", item.attrib["name"]) and
              re.match(r"^M:Korda\.Orm\.Sql\.(\w+)", item.attrib["name"]).group(1) in source_methods}
    if not expected or set(expected) != actual:
        missing, extra = set(expected) - actual, actual - set(expected)
        raise ValueError(f"Scalar public declarations differ from the catalogue: missing={missing}, extra={extra}")


def generate_consumer(root, target):
    """Generate one public call per maintained identity, with distinct values/field nodes."""
    types = {
        "System.Double": ("double", "Float64", "1.25D"),
        "System.Int32": ("int", "Int32", "1"),
        "System.Int64": ("long", "Int64", "1L"),
        "System.String": ("string", "Text", '"test"'),
        "System.Byte[]": ("byte[]", "Binary", "new byte[] { 0, 255 }"),
        "System.DateOnly": ("DateOnly", "Date", "new DateOnly(2024, 2, 29)"),
        "Korda.Orm.SqlOffsetTime": ("SqlOffsetTime", "OffsetTime", "new SqlOffsetTime(1000, -1)"),
        "System.TimeOnly": ("TimeOnly", "Time", "new TimeOnly(12, 34, 56)"),
        "System.DateTime": ("DateTime", "Timestamp", "new DateTime(2024, 2, 29, 12, 34, 56)"),
        "System.DateTimeOffset": ("DateTimeOffset", "TimestampTz", "DateTimeOffset.UnixEpoch"),
        "System.Guid": ("Guid", "Uuid", "Guid.Empty"),
    }

    def argument(metadata, allow_null):
        field = metadata.startswith("Korda.Orm.Field`1<")
        if field:
            metadata = metadata[len("Korda.Orm.Field`1<"):-1]
        nullable = metadata.startswith("System.Nullable`1<")
        if nullable:
            metadata = metadata[len("System.Nullable`1<"):-1]
        nullable |= allow_null and metadata in ("System.String", "System.Byte[]")
        carrier, descriptor, value = types[metadata]
        if nullable:
            carrier += "?"
            descriptor = "Nullable" + descriptor
        literal = f"({carrier})({value})"
        return (f"Sql.Literal({literal}, SqlTypes.{descriptor})" if field else literal, descriptor, field)

    source = ["using Korda.Orm;", "namespace Korda.Orm.ScalarTests;", "internal static partial class Program", "{"]
    families = []
    for family in ("E01", "E02", "E03", "E04", "E05", "E06"):
        families.append(family)
        source += [f"    private static void Verify{family}(ref int total)", "    {"]
        path = root / "src/Orm/Language/Catalog/operations" / f"{family}.json"
        for op in json.loads(path.read_text())["Operations"]:
            if "Korda.Orm.SqlSemanticBuilder.ScalarFunction" not in op["SemanticConstructor"].split(" | "):
                continue
            name = op["OperationId"].split(".", 1)[1]
            name = name[0].upper() + name[1:]
            for m in op["CSharpMethods"]:
                if m["DeclaringType"] != "Korda.Orm.Sql":
                    continue
                params = m["Parameters"]
                last = params[-1]["Type"] if params else ""
                variadic = m["MethodName"] in ("Concat", "ConcatWs") and (
                    not params or params[-1]["Params"] or last.startswith("System.Collections.Generic.IReadOnlyCollection"))
                if variadic:
                    tail = []
                    roles = ""
                    if len(params) > 1:
                        lead, _, is_field = argument(params[0]["Type"], last != "System.Char[]")
                        tail.append(lead)
                        roles += "F" if is_field else "V"
                    if last == "System.Char[]":
                        tail.append("new char[] { 'a', 'b' }")
                        roles += "V"
                    elif last == "System.String[]":
                        tail.append('new string?[] { "a", "b" }')
                        roles += "VV"
                    elif last:
                        item = 'Sql.Literal((string?)"x", SqlTypes.NullableText)'
                        array = f"new Field<string?>[] {{ {item}, {item} }}"
                        if last.startswith("System.Collections.Generic.IReadOnlyCollection"):
                            array = "(IReadOnlyCollection<Field<string?>>)" + array
                        tail.append(array)
                        roles += "FF"
                    result = "Text" if last == "System.Char[]" else "NullableText"
                    call = f"Sql.{m['MethodName']}(" + ", ".join(tail) + ")"
                    source.append(f'        CheckBinding({call}, FunctionId.{name}, "{roles}", SqlTypes.{result}, ref total);')
                    continue
                nullable = m["MethodName"].endswith("Nullable")
                parts = [argument(p["Type"], nullable) for p in m["Parameters"]]
                if name == "OffsetTime" and m["Parameters"][0]["Type"] == "System.String":
                    parts[0] = ('"01:02:03.123456+04:05:06"', "OffsetTime", False)
                cubrid = name in ("CubridIncr", "CubridDecr")
                if cubrid:
                    descriptor = "NullableInt32" if nullable else "Int32"
                    parts[0] = (f'Table.Define(new SqlName(["items"])).Column("n", SqlTypes.{descriptor})', descriptor, True)
                call = f"Sql.{m['MethodName']}(" + ", ".join(x[0] for x in parts) + ")"
                roles = "C" if cubrid else "".join("F" if x[2] else "V" for x in parts)
                _, result, _ = argument(m["ReturnType"], nullable or op["NullRule"].startswith("Result may"))
                source.append(f'        CheckBinding({call}, FunctionId.{name}, "{roles}", SqlTypes.{result}, ref total);')
        source.append("    }")
    source += ["    private static void VerifyExtractBindings(ref int total)", "    {"]
    for op in json.loads((root / "src/Orm/Language/Catalog/operations/E05.json").read_text())["Operations"]:
        if not op["SemanticConstructor"].endswith(".TemporalExtract"):
            continue
        for m in op["CSharpMethods"]:
            p = m["Parameters"][0]["Type"]
            arg, _, field = argument(p, False)
            part = "Hour" if "TimeOnly" in p or "SqlOffsetTime" in p else "Year"
            optional = "Nullable" in p
            fn = m["MethodName"].removesuffix("Nullable")
            result = ("Nullable" if optional else "") + ("Float64" if m["GenericArity"] else "Int32" if fn == "Extract" else "Int64")
            args = [arg, "SqlDatePart." + part]
            if m["GenericArity"]:
                args += ["SqlTypes." + result]
            call = "Sql." + m["MethodName"] + "(" + ", ".join(args) + ")"
            source.append(f'        CheckBinding({call}, FunctionId.{fn}, "{"F" if field else "V"}F", SqlTypes.{result}, ref total);')
    source += ["    }"]
    source += ["    private static void VerifyClockBindings(ref int total)", "    {"]
    for op in json.loads((root / "src/Orm/Language/Catalog/operations/E05.json").read_text())["Operations"]:
        if not op["SemanticConstructor"].endswith(".TemporalClock"):
            continue
        for m in op["CSharpMethods"]:
            field = m["Parameters"][0]["Type"].startswith("Korda.Orm.Field")
            arg = "Sql.Literal(6, SqlTypes.Int32)" if field else "6"
            name = m["MethodName"]
            source.append(f'        CheckBinding(Sql.{name}({arg}), FunctionId.{name}, "{"F" if field else "V"}", SqlTypes.Timestamp, ref total);')
    source += ["    }"]
    source += ["    private static void VerifyDurationBindings(ref int total)", "    {"]
    for op in json.loads((root / "src/Orm/Language/Catalog/operations/E05.json").read_text())["Operations"]:
        if not op["SemanticConstructor"].endswith(".TemporalDuration"):
            continue
        for method in op["CSharpMethods"]:
            args = [argument(p["Type"], False) for p in method["Parameters"]]
            name = method["MethodName"]
            result = "NullableDayToSecond" if name.endswith("Nullable") else "DayToSecond"
            call = f"Sql.{name}(" + ", ".join(x[0] for x in args) + ")"
            roles = "".join("F" if x[2] else "V" for x in args)
            source.append(f'        CheckBinding({call}, FunctionId.{name.removesuffix("Nullable")}, "{roles}", SqlTypes.{result}, ref total);')
    source += ["    }"]
    source.extend(qom_checks.consumer(root))
    source += ["    static void VerifyTextReceivers(ref int total)", "    {"]
    for op in json.loads((root / "src/Orm/Language/Catalog/operations/E03.json").read_text())["Operations"]:
        for m in op["CSharpMethods"]:
            if m["DeclaringType"] != "Korda.Orm.TextFields":
                continue
            name = m["MethodName"]
            nullable = name.endswith("Nullable")
            text_type = "NullableText" if nullable else "Text"
            left = f'Sql.Literal((string{"?" if nullable else ""})"x", SqlTypes.{text_type})'
            roles, args = "F", ""
            if len(m["Parameters"]) == 2:
                rhs = m["Parameters"][1]["Type"]
                if "Field" in rhs:
                    args, roles = left, "FF"
                elif "Param" in rhs:
                    args, roles = f'Sql.Param("rhs", SqlTypes.{text_type})', "FV"
                else:
                    args, roles = '"y"', "FV"
            fn = name.removesuffix("Nullable")
            result = ("Nullable" if nullable else "") + ("Int64" if fn == "Length" else "Text")
            source.append(f'        CheckBinding({left}.{name}({args}), FunctionId.{fn}, "{roles}", SqlTypes.{result}, ref total);')
    source += ["    }"]
    source.extend(numeric_checks.consumer(root))
    source.extend(numeric_checks.temporal_consumer(root))
    source.extend(numeric_checks.shift_consumer(root))
    source.extend(vendor_checks.consumer(root))
    source += ["    static partial void CheckDeclarations(ref int total)", "    {"]
    source.extend(f"        Verify{name}(ref total);" for name in families)
    source += ["        VerifyExtractBindings(ref total);", "        VerifyScalarModels(ref total);", "        VerifyClockBindings(ref total);", "        VerifyDurationBindings(ref total);", "        VerifyNumericBindings(ref total);", "        VerifyTextReceivers(ref total);", "        VerifyTemporalBindings(ref total);", "        VerifyShiftBindings(ref total);", "        VerifyVendorAbi();", "    }", "}"]
    target.write_text("\n".join(source) + "\n")
