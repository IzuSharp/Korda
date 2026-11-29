"""Check maintained scalar operation signatures against public compiler documentation IDs."""
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET


def doc_type(metadata):
    return re.sub(r"`\d+<", "{", metadata).replace(">", "}")


def verify(root, xml):
    library = root / "src/Orm/Language"
    expected = {}
    source_methods = set()
    for family in ("E01", "E02", "E03", "E04", "E05", "E06"):
        source = (library / "Extended/Scalar" / f"Sql.{family}.cs").read_text()
        source_methods.update(re.findall(r"public static Field<[^>]+> (\w+)\(", source))
        catalogue = json.loads((library / "Catalog/operations" / f"{family}.json").read_text())
        for operation in catalogue["Operations"]:
            if operation["SemanticConstructor"] != "Korda.Orm.SqlSemanticBuilder.ScalarFunction":
                continue
            for method in operation["CSharpMethods"]:
                if method["Assembly"] != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null":
                    raise ValueError("Incorrect scalar declaring assembly")
                args = ",".join(doc_type(p["Type"]) for p in method["Parameters"])
                name = f"M:{method['DeclaringType']}.{method['MethodName']}" + (f"({args})" if args else "")
                if name in expected:
                    raise ValueError(f"Duplicate scalar method binding: {name}")
                expected[name] = operation["OperationId"]
    actual = {item.attrib["name"] for item in ET.parse(xml).findall(".//member")
              if re.match(r"^M:Korda\.Orm\.Sql\.(\w+)", item.attrib["name"]) and
              re.match(r"^M:Korda\.Orm\.Sql\.(\w+)", item.attrib["name"]).group(1) in source_methods}
    if not expected or set(expected) != actual:
        missing, extra = set(expected) - actual, actual - set(expected)
        raise ValueError(f"Scalar public declarations differ from the catalogue: missing={missing}, extra={extra}")
