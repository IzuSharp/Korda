"""Exercise semantic and ABI changes that leave the family and function names unchanged."""

from pathlib import Path
import shutil
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "eng/orm/catalog"))
from changes import report
from verify import BINDINGS, inspect, source_catalog


def verify():
    with tempfile.TemporaryDirectory() as folder:
        head = Path(folder) / "head"
        root = source_catalog.ROOT
        shutil.copytree(root, head)
        name = "operations/A02.json"
        path = head / name
        family, _ = source_catalog.read(path)
        operation = next(op for op in family["Operations"] if op["OperationId"] == "atom.a02.one")
        operation["NullRule"] = "Changed null propagation"
        operation["CSharpMethods"][0]["ReturnType"] = "System.Int64"
        sig = next(row for row in family["Signatures"] if row["OperationId"] == operation["OperationId"])
        sig["OperationId"] = "replacement"
        path.write_bytes(source_catalog.canonical(family))
        manifest, _ = source_catalog.read(head / "catalog.json")
        next(item for item in manifest["Files"] if item["Path"] == name)["Sha256"] = source_catalog.read(path)[1]
        (head / "catalog.json").write_bytes(source_catalog.canonical(manifest))
        delta = report(root, head)
        operations = delta["Changes"]["Operations"]
        if len(operations) != 1 or set(operations[0]["Fields"]) != {"NullRule", "CSharpMethods"}:
            raise ValueError("Upgrade report lost a type or NULL semantic change")
        changed = delta["Changes"]["Signatures"]
        if len(changed) != 1 or changed[0]["Id"] != sig["Id"] or changed[0]["Fields"]["OperationId"]["After"] != "replacement":
            raise ValueError("Upgrade report lost a changed full signature mapping")
        if delta["Changes"]["Capabilities"] or delta["UpstreamFiles"] is not None:
            raise ValueError("Unexpected profile or unaudited upstream change")
        bindings, _ = source_catalog.read(BINDINGS)
        original = inspect(root)[3]
        value = next(row for row in bindings["Bindings"] if row["OperationId"] == "atom.a02.value")
        bindings["Bindings"].remove(value)
        selected = Path(folder) / "bindings.json"
        selected.write_bytes(source_catalog.canonical(bindings))
        if inspect(root, selected)[3]["MissingBindings"] != original["MissingBindings"] + 1:
            raise ValueError("Removing an available method did not reduce binding coverage")
        bindings["Bindings"].append({**value, "ReturnType": "System.Void"})
        selected.write_bytes(source_catalog.canonical(bindings))
        try:
            inspect(root, selected)
        except ValueError as error:
            if "ORMPC026 wrong method" not in str(error):
                raise
        else:
            raise ValueError("Wrong signature was counted as a compiler binding")
        print("Semantic upgrade report preserves exact overload, result and disposition differences.")
