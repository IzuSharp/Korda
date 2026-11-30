"""Reconcile compiler bindings with the complete language catalogue, or stage a local host payload."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
from pathlib import Path
import shutil
import sys
import tempfile

REPOSITORY = Path(__file__).resolve().parents[3]
LANGUAGE = REPOSITORY / "tests/Orm/LanguageExpansion"
sys.path.insert(0, str(LANGUAGE))
import source_catalog
from upstream_audit import check as audit_upstream

BINDINGS = REPOSITORY / "src/Orm/Compiler/Catalog/method-bindings.json"


def binding_key(row):
    return (row["Assembly"], row["DeclaringType"], row["MethodName"], row["GenericArity"],
            tuple(zip(row["ParameterTypes"], row["RefKinds"], strict=True)), row["ReturnType"])


def inspect(root, binding_path=BINDINGS):
    dispositions = source_catalog.verify(root)
    source, source_hash = source_catalog.read(root / "catalog.json")
    bindings, _ = source_catalog.read(binding_path)
    source_catalog.keys(bindings, "FormatVersion", "Bindings")
    source_catalog.require(bindings["FormatVersion"] == 1, "Unknown binding format")
    registered = {}
    doc_ids = set()
    for row in bindings["Bindings"]:
        key = binding_key(row)
        doc = row["Assembly"], row["DocumentationId"]
        if key in registered or doc in doc_ids:
            raise ValueError(f"ORMPC026 duplicate binding {doc}")
        if [r["ParameterOrdinal"] for r in row["ParameterRoles"]] != list(range(len(row["ParameterTypes"]))):
            raise ValueError(f"ORMPC026 invalid parameter map {doc}")
        registered[key] = row
        doc_ids.add(doc)
    operations = defaultdict(set)
    core_names = set()
    dialect_names = set()
    qom_names = set()
    renderer_names = set()
    no_type = Counter()
    families = []
    unfinished = Counter()
    for entry in source["Files"]:
        path = Path(entry["Path"])
        data = json.loads((root / path).read_bytes())
        if path.parts[0] == "profiles":
            unfinished[path.stem] = sum(r["State"] == "Unimplemented" for r in data["Entries"])
            continue
        for operation in data["Operations"]:
            for method in operation["CSharpMethods"]:
                operations[source_catalog.public_method_key(method)].add(operation["OperationId"])
        for signature in data["Signatures"]:
            owner = signature["DeclaringType"]
            method = signature["Id"][len(owner) + 1:].rsplit(".", 1)[0]
            if owner == "org.jooq.impl.DSL":
                core_names.add(method)
            elif owner.startswith("org.jooq.util."):
                dialect_names.add((owner, method))
        for symbol in data["SourceEntries"]:
            filename = Path(symbol["File"])
            if symbol["Kind"] == "qom":
                qom_names.add(symbol["Symbol"].rsplit(".", 1)[-1])
            elif symbol["Kind"] == "renderer-candidate":
                renderer_names.add(filename.stem)
            elif symbol["Kind"] == "no-type-file":
                no_type[filename.parent.name] += 1
        families.append({"FamilyId": path.stem, "Signatures": [
            {key: row[key] for key in ("Id", "OperationId", "Disposition")} for row in data["Signatures"]]})
    denominator = {
        "CoreMethodNames": len(core_names),
        "DialectOwnerNames": len(dialect_names),
        "DialectOnlyNames": len({method for _, method in dialect_names} - core_names),
        "QomInterfaces": len(qom_names),
        "ExtraRendererFiles": len(renderer_names - qom_names),
        "PublicNoTypeFiles": no_type["jooq"],
        "ImplementationNoTypeFiles": no_type["impl"],
    }
    if tuple(denominator.values()) != (552, 41, 20, 433, 173, 74, 124):
        raise ValueError(f"Unexpected jOOQ declaration, renderer or no-type denominator: {denominator}")
    for key, row in registered.items():
        if row["Assembly"].startswith("Korda.Orm.Execution,"):
            # Terminals belong to the C07 ABI. Resolve them against the real execution reference in the host test.
            continue
        if row["OperationId"] not in operations.get(key, ()):
            raise ValueError(f"ORMPC026 wrong method or operation {row['DocumentationId']}")
    missing = operations.keys() - registered.keys()
    return source, source_hash, {"FormatVersion": 1, "Families": families}, {
        "PinnedSurface": denominator,
        "PublicSqlSignatures": len(operations),
        "BoundSqlSignatures": len(operations) - len(missing),
        "MissingBindings": len(missing),
        "FirstMissingBinding": min(missing)[1:4] if missing else None,
        "MultiOperationSignatures": sum(len(ops) > 1 for ops in operations.values()),
        "SignatureDispositions": dict(sorted(dispositions.items())),
        "UnimplementedProfileCells": dict(sorted(unfinished.items())),
    }


def stage(root, destination, source, source_hash, coverage):
    if destination.exists():
        raise ValueError("Use a new catalogue output directory.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        output = Path(tmp) / "catalog"
        output.mkdir()
        files = list(source["Files"])
        for entry in files:
            name = entry["Path"]
            target = output / name
            target.parent.mkdir(exist_ok=True)
            shutil.copyfile(root / name, target)
            if sha256(target.read_bytes()).hexdigest() != entry["Sha256"]:
                raise ValueError(f"Catalogue input changed during staging: {name}")
        for name, content in (("method-bindings.json", BINDINGS.read_bytes()),
                              ("coverage-manifest.json", source_catalog.canonical(coverage))):
            (output / name).write_bytes(content)
            files.append({"Path": name, "Sha256": sha256(content).hexdigest()})
        package = {**source, "Kind": "package"}
        del package["Files"]
        package["SourceCatalogHash"] = source_hash
        package["Files"] = sorted(files, key=lambda row: row["Path"])
        (output / "catalog.json").write_bytes(source_catalog.canonical(package))
        output.rename(destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--catalog", type=Path, default=source_catalog.ROOT)
    parser.add_argument("--strict", action="store_true", help="require complete implementation and binding coverage")
    parser.add_argument("--upstream", type=Path, help="audit the pinned local jOOQ checkout")
    parser.add_argument("--package-output", type=Path, help="stage a new host catalogue from the checked source")
    args = parser.parse_args()
    if args.upstream:
        audit_upstream(args.upstream.resolve())
    source, digest, coverage, summary = inspect(args.catalog)
    print(json.dumps(summary, indent=2))
    if args.strict and (summary["MissingBindings"] or summary["SignatureDispositions"].get("required-planned")
                        or any(summary["UnimplementedProfileCells"].values())):
        raise SystemExit("Compiler catalogue acceptance is incomplete.")
    if args.package_output:
        stage(args.catalog, args.package_output, source, digest, coverage)


if __name__ == "__main__":
    main()
