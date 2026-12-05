"""Validate the pinned jOOQ source surface independently of executable SQL coverage."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path


from parameter_modes import verify_mode_boundaries


ROOT = Path(__file__).resolve().parents[3] / "src" / "Orm" / "Language" / "Catalog"
PIN = "3c58109e7ab69772de75e640852935ee7e284177"
FAMILIES = sorted(f"{prefix}{i:02}" for prefix, start, end in (
    ("A", 0, 7), ("E", 0, 15), ("Q", 1, 10), ("N", 1, 5),
    ("M", 1, 6), ("D", 1, 9), ("R", 1, 3), ("X", 1, 5)
) for i in range(start, end + 1))
RULE_SETS = ["postgresql-18", "sqlite-3.45", "mysql-8.4", "mariadb-11.8"]
SOURCE_FILES = sorted([f"operations/{family}.json" for family in FAMILIES] +
                      [f"profiles/{profile}.json" for profile in RULE_SETS])
DISPOSITIONS = {"accepted", "alias", "non-language", "required-planned", "source-unavailable", "absent-in-pin"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def keys(obj, *names):
    require(isinstance(obj, dict) and list(obj) == list(names), f"Expected ordered keys {names}")


def unique_object(pairs):
    obj = {}
    for name, value in pairs:
        require(name not in obj, f"Duplicate property {name}")
        obj[name] = value
    return obj


def canonical(obj):
    return (json.dumps(obj, indent=2, ensure_ascii=False, allow_nan=False) + "\n").encode()


def read(file):
    raw = file.read_bytes()
    obj = json.loads(raw, object_pairs_hook=unique_object)
    require(canonical(obj) == raw, f"Non-canonical JSON in {file.name}")
    return obj, sha256(raw).hexdigest()


def ordered_ids(rows, key):
    ids = [row[key] for row in rows]
    require(ids == sorted(set(ids)), f"Duplicate or out-of-order {key}")
    return set(ids)


def public_method_key(method):
    required = {"Assembly", "DeclaringType", "MethodName", "GenericArity", "Parameters", "ReturnType"}
    require(set(method) == required, "Incomplete C# method identity")
    for key in ("Assembly", "DeclaringType", "MethodName", "ReturnType"):
        require(isinstance(method[key], str) and method[key], f"Missing C# metadata {key}")
    require(type(method["GenericArity"]) is int and method["GenericArity"] >= 0, "Invalid C# generic arity")
    require(isinstance(method["Parameters"], list), "Invalid C# parameters")
    for parameter in method["Parameters"]:
        require(set(parameter) == {"Name", "Type", "RefKind", "Params", "Optional"} and
                isinstance(parameter["Name"], str) and parameter["Name"] and
                isinstance(parameter["Type"], str) and parameter["Type"] and
                parameter["RefKind"] in {"none", "in", "out", "ref", "ref-readonly"} and
                type(parameter["Params"]) is bool and type(parameter["Optional"]) is bool, "Invalid C# parameter metadata")
    return (method["Assembly"], method["DeclaringType"], method["MethodName"], method["GenericArity"],
            tuple((p["Type"], p["RefKind"]) for p in method["Parameters"]), method["ReturnType"])


def verify(root=ROOT):
    manifest, _ = read(root / "catalog.json")
    keys(manifest, "FormatVersion", "Kind", "ContractVersion", "RulesVersion", "Upstream", "Files")
    require(type(manifest["FormatVersion"]) is int and manifest["FormatVersion"] == 1 and
            (manifest["Kind"], manifest["ContractVersion"], manifest["RulesVersion"]) == ("source", "0.4.0", "0.3.0"),
            "Unsupported source catalogue format or contract")
    keys(manifest["Upstream"], "Project", "Version", "Commit")
    require(list(manifest["Upstream"].values()) == ["jOOQ", "3.21.10", PIN], "Unexpected jOOQ source")
    files = manifest["Files"]
    require([row["Path"] for row in files] == SOURCE_FILES, "Missing/extra source payload")
    actual = sorted(file.relative_to(root).as_posix() for file in root.rglob("*.json") if file != root / "catalog.json")
    require(actual == SOURCE_FILES, "Unmanifested or missing source file")
    signatures = set()
    sources = set()
    boundaries = set()
    helper_ids = set()
    qom_edges = set()
    public_types = set()
    renderer_files = set()
    counts = Counter()
    operations = set()
    operation_methods = {}
    source_bindings = []
    states = Counter()
    for entry in files:
        keys(entry, "Path", "Sha256")
        path = Path(entry["Path"])
        data, digest = read(root / path)
        require(digest == entry["Sha256"], f"Content hash mismatch for {path}")
        require(type(data["FormatVersion"]) is int and data["FormatVersion"] == 1, f"Unknown format in {path}")
        if path.parts[0] == "profiles":
            keys(data, "FormatVersion", "RuleSetId", "ProfileDomain", "Entries")
            require(data["RuleSetId"] == path.stem, f"Misplaced capability profile {path}")
            domain = data["ProfileDomain"]
            fields = ["Family", "MinimumVersion", "MaximumExclusive", "Placeholders", "RequiredSettings"]
            if domain["Family"] in ("MySql", "MariaDb"):
                fields.append("DefaultSessionSettings")
                settings = domain["DefaultSessionSettings"]
                expected = ["block_encryption_mode", "have_compress"]
                if domain["Family"] == "MariaDb":
                    expected = ["block_encryption_mode", "group_concat_max_len", "have_compress", "old_passwords"]
                keys(settings, *expected)
                require(all(isinstance(v, str) and v for v in settings.values()), "Invalid default session setting")
            keys(domain, *fields)
            for row in data["Entries"]:
                keys(row, "OperationId", "AvailabilityId", "State", "ValidatorIds", "LoweringRuleId",
                     "Phase", "ReasonId", "RequiredCodecIds", "Transport")
                state, phase = row["State"], row["Phase"]
                require(state in {"Native", "Emulated", "Unsupported", "Unimplemented"} and
                        row["Transport"] in {"Any", "MySqlConnectorText"}, f"Invalid capability in {path}")
                require((state == "Emulated" and phase in {"BeforeDialect", "Dialect", "AfterDialect"} and
                         row["LoweringRuleId"]) or (state != "Emulated" and phase == "None" and
                         row["LoweringRuleId"] is None), f"Invalid lowering state in {path}")
                require(state != "Unsupported" or row["ReasonId"], f"Missing capability restriction in {path}")
            pairs = [(r["OperationId"], r["AvailabilityId"]) for r in data["Entries"]]
            require(pairs == sorted(set(pairs)), f"Invalid capability order or duplicate in {path}")
            require({op for op, _ in pairs} == operations, f"Missing or unknown capability operation in {path}")
            continue
        keys(data, "FormatVersion", "FamilyId", "Operations", "Signatures", "SourceEntries")
        require(data["FamilyId"] == path.stem, f"Misplaced family {path.stem}")
        local_ops = ordered_ids(data["Operations"], "OperationId")
        require(operations.isdisjoint(local_ops), "Operation ID reused across families")
        operations.update(local_ops)
        for operation in data["Operations"]:
            op = operation["OperationId"]
            methods = {public_method_key(m): m for m in operation["CSharpMethods"]}
            require(len(methods) == len(operation["CSharpMethods"]), f"Duplicate C# method identity on {op}")
            operation_methods[op] = methods
        if path.stem == "A02":
            verify_mode_boundaries(data["Signatures"])
        ordered_ids(data["Signatures"], "Id")
        for row in data["Signatures"]:
            reason = ["DispositionReason"] if "DispositionReason" in row else []
            keys(row, "Id", "DeclaringType", "File", "Signature", "OperationId", "CSharpMethods", "Disposition", *reason)
            if reason:
                require(isinstance(row["DispositionReason"], str) and row["DispositionReason"].strip(),
                        f"Missing disposition rationale in {path}")
            digest = sha256(row["Signature"].encode()).hexdigest()[:24]
            owner = row["DeclaringType"]
            identity = row["Id"]
            require(identity.startswith(owner + ".") and identity.endswith("." + digest), f"Signature identity mismatch {identity}")
            file_owner = "org.jooq.impl.QOM" if owner.startswith("org.jooq.impl.QOM.") else owner
            require(row["File"] == "jOOQ/src/main/java/" + file_owner.replace(".", "/") + ".java", f"Wrong declaring file {identity}")
            require(identity not in signatures and (row["Disposition"] in DISPOSITIONS or
                    path.stem == "A02" and row["Disposition"] == "unsupported-mode"), f"Invalid signature row {identity}")
            if row["OperationId"] is not None or row["CSharpMethods"]:
                source_bindings.append((identity, row["OperationId"], row["CSharpMethods"]))
            if row["Disposition"] in {"accepted", "alias"}:
                require(row["OperationId"] and row["CSharpMethods"], f"Missing public binding on {identity}")
            if path.stem in {"X02", "X03", "X04"}:
                require(row["Disposition"] == "non-language" and row["OperationId"] is None and
                        not row["CSharpMethods"], f"Service boundary entered the Fluent operation set: {identity}")
            states[row["Disposition"]] += 1
            signatures.add(identity)
            if owner == "org.jooq.impl.DSL":
                counts["core"] += 1
            elif owner.startswith("org.jooq.util."):
                counts["vendor"] += 1
        ordered_ids(data["SourceEntries"], "Id")
        for row in data["SourceEntries"]:
            if row["Kind"] == "documented-boundary":
                keys(row, "Id", "Kind", "File", "Symbol", "Disposition", "RelatedFamilies",
                     "Evidence", "Owner", "RuleSets", "Prerequisites")
                disposition = row["Disposition"]
                require(path.stem in {"X02", "X03", "X04", "X05"} and
                        (disposition in {"source-unavailable", "absent-in-pin"} if path.stem == "X05"
                         else disposition == "non-language"), f"Invalid source boundary in {path}")
                require(row["RuleSets"] == sorted(RULE_SETS) and row["Evidence"] and row["Symbol"] and
                        row["Owner"] in {"ORM-LANGUAGE-EXPANSION", "ORM-EXECUTION", "ORM-SCHEMA-TOOL", "ORM-PARSER"} and
                        all(f in FAMILIES for f in row["RelatedFamilies"]), f"Incomplete source boundary {row['Id']}")
                require(row["Id"].startswith("boundary.") and row["Id"] not in boundaries, f"Duplicate boundary {row['Id']}")
                if row["Id"].startswith("boundary.spatial."):
                    require("provider geometry/geography codec" in row["Prerequisites"], f"Missing spatial codec prerequisite: {row['Id']}")
                boundaries.add(row["Id"])
                continue
            base_keys = ("Id", "Kind", "File", "Symbol", "Disposition", "RelatedFamilies")
            if row["Kind"] == "public-type":
                shape_keys = ["DeclarationKind", "TypeParameters", "SuperTypes", "EnumConstants", "AnnotationMembers"]
                keys(row, *base_keys, *shape_keys)
                require(row["Id"] == "public-type." + row["Symbol"].removeprefix("org.jooq.") and
                        row["Disposition"] in DISPOSITIONS and all(f in FAMILIES for f in row["RelatedFamilies"]),
                        f"Invalid public type {row['Id']}")
                public_types.add(json.dumps([row["Symbol"], *(row[k] for k in shape_keys)], separators=(",", ":"), ensure_ascii=False))
                continue
            if row["Kind"] in {"qom", "qom-helper"}:
                keys(row, *base_keys, "TypeParameters", "SuperTypes")
                qom_edges.add(json.dumps([row["Symbol"], row["TypeParameters"], row["SuperTypes"]], separators=(",", ":"), ensure_ascii=False))
                if row["Kind"] == "qom-helper":
                    expected = "non-language" if row["Id"] in {"qom-helper.UOperator7", "qom-helper.UProxy"} else "required-planned"
                    require(row["Id"] not in helper_ids and row["Id"].startswith("qom-helper.") and
                            row["Disposition"] == expected and path.stem == "A00", f"Invalid QOM helper {row['Id']}")
                    helper_ids.add(row["Id"])
                    continue
            else:
                keys(row, *base_keys)
            require(row["Id"] not in sources and row["Disposition"] in DISPOSITIONS, f"Invalid source row {row['Id']}")
            require(all(f in FAMILIES for f in row["RelatedFamilies"]), f"Unknown related family in {row['Id']}")
            sources.add(row["Id"])
            counts[row["Kind"]] += 1
            if row["Kind"] == "renderer-candidate":
                renderer_files.add(row["File"])
    # Source interfaces can expose an operation owned by a later catalogue family.
    for identity, operation_id, methods in source_bindings:
        require(operation_id in operation_methods, f"Unresolved operation on {identity}")
        for method in methods:
            require(operation_methods[operation_id].get(public_method_key(method)) == method,
                    f"Source method metadata differs from owning operation on {identity}")
    require((counts["core"], counts["vendor"], counts["qom"], len(renderer_files), counts["no-type-file"]) ==
            (2165, 122, 433, 505, 198), "Reviewed source inventory differs from jOOQ 3.21.10")
    # Counts alone cannot detect replacing a method overload or renderer by a different one.
    def fingerprint(ids):
        return sha256(("\n".join(sorted(ids)) + "\n").encode()).hexdigest()
    require(fingerprint(signatures) == "791a2713532db27232ddfc9677d64576c03bb64443a3d9ef2a6ecde992e061c0", "Full-signature set differs from the pinned javac inventory")
    require(fingerprint(sources) == "df173b3c262eaedd9f1c5078eadddc6252c187df8f311afb3c7a3a951f1f613e", "QOM, renderer or excluded-file set differs from the source audit")
    require(fingerprint(helper_ids) == "72a08e3bb0349fa3a156edbab719e6cb5ef5b6f32230c1b4ce59b2bf40f0513e", "Missing or extra QOM helper")
    require(fingerprint(qom_edges) == "9b580a523d3511f86a886ac900b8123487607884545d1860e871f827d6a3019c", "QOM declaration or inherited operand metadata changed")
    require(fingerprint(public_types) == "104267e79d4eb473e61bf9125864245e005856a8bb4009e3bece6821a2788414", "Public type, enum or inheritance metadata changed")
    require(fingerprint(boundaries) == "d543b9d4486a6722fa6d62a12786eef73f6856d8922748bdcef3bcd70010f772",
            "Documented edition, grammar or service boundary is missing or extra")
    return states


def explain_boundary(feature, rule_set, root=ROOT):
    if rule_set not in RULE_SETS:
        raise ValueError(f"Unknown SQL rule set: {rule_set}")
    for family in ("X02", "X03", "X04", "X05"):
        data, _ = read(root / "operations" / (family + ".json"))
        for row in data["SourceEntries"]:
            if row["Kind"] == "documented-boundary" and row["Id"] == feature:
                return {"Feature": feature, "RuleSet": rule_set, "Disposition": row["Disposition"],
                        "Upstream": row["Symbol"], "Source": row["File"], "Evidence": row["Evidence"],
                        "Owner": row["Owner"], "Prerequisites": row["Prerequisites"]}
    raise ValueError(f"Unknown documented source boundary: {feature}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--explain", nargs=2, metavar=("FEATURE", "RULE_SET"))
    args = parser.parse_args()
    states = verify()
    if args.explain:
        print(json.dumps(explain_boundary(*args.explain), ensure_ascii=False))
    else:
        print(f"62 source families, {sum(states.values())} signatures, {states['accepted']} accepted signature rows")
