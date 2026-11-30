"""Compare the packet's exact symbol and evaluation rows with the assemblies built for this consumer."""
import csv
from pathlib import Path
import xml.etree.ElementTree as ET


def required(assembly, symbol):
    if not symbol.startswith(("M:Korda.Orm.", "P:Korda.Orm.")):
        return False
    member = symbol[len("M:Korda.Orm."):].split("(")[0]
    owner, _, name = member.partition(".")
    if assembly == "Korda.Orm.Contracts":
        return (owner in {"JsonText", "JsonbText"} and name in {"Parse", "ParseUtf8"}
                or owner == "SqlArray`1" and name == "Create")
    if owner in {"Json", "Arrays", "Ranges", "JsonPath", "AdvancedTypeCatalog"}:
        return True
    if owner in {"DomainType`1", "EnumMap`1", "JsonCodec`1", "RangeBound`1", "SqlRange`1"}:
        return symbol.startswith("M:") or name in {"Empty", "Infinite"}
    return False


def parameter_count(symbol):
    if "(" not in symbol:
        return 0
    depth, count = 0, 1
    for char in symbol[symbol.index("(") + 1:-1]:
        if char in "{[":
            depth += 1
        elif char in "}]":
            depth -= 1
        elif depth == 0 and char == ",":
            count += 1
    return count


def verify(build):
    table = Path(__file__).with_name("method-bindings.tsv")
    with table.open() as source:
        rows = list(csv.DictReader(source, delimiter="\t"))
    indexed = {(row["DeclaringAssembly"], row["DocumentationId"]) for row in rows}
    emitted = set()
    for assembly in ("Korda.Orm.Contracts", "Korda.Orm.AdvancedTypes"):
        documentation = ET.parse(build / f"{assembly}.xml")
        assert documentation.findtext("assembly/name") == assembly
        emitted.update((assembly, member.attrib["name"]) for member in documentation.findall("members/member")
                       if required(assembly, member.attrib["name"]))
    if indexed != emitted or len(rows) != len(indexed):
        raise ValueError(f"Advanced binding symbol mismatch: {sorted(indexed ^ emitted)}")
    for row in rows:
        symbol = row["DocumentationId"]
        roles = [] if row["ParameterRoles"] == "-" else row["ParameterRoles"].split(",")
        if parameter_count(symbol) != len(roles) or not all(row.values()):
            raise ValueError(f"Missing argument or evaluation rule for {symbol}")
        if ".Arrays.Element" in symbol and row["Evaluation"] != "validate-positive-then-capture":
            raise ValueError(f"Missing sequence index validation for {symbol}")
        if row["DeclaringAssembly"] == "Korda.Orm.Contracts" and row["Evaluation"] != "evaluate-at-source":
            raise ValueError(f"Owned input evaluated during binding: {symbol}")
    print(f"PASS exact symbol rows ({len(rows)})")
