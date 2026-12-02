"""Report the full declaration, operation, profile and upstream file changes between two catalogue snapshots."""

import argparse
from collections import defaultdict
import json
from pathlib import Path
import re
import subprocess

from verify import source_catalog


def snapshot(root):
    manifest, digest = source_catalog.read(root / "catalog.json")
    source_catalog.keys(manifest, "FormatVersion", "Kind", "ContractVersion", "RulesVersion", "Upstream", "Files")
    if manifest["FormatVersion"] != 1 or manifest["Kind"] != "source":
        raise ValueError("Select a version 1 source catalogue")
    data = {"Operations": {}, "Signatures": {}, "SourceEntries": {}, "ProfileDomains": {}, "Capabilities": {}}
    files = set()
    for item in manifest["Files"]:
        source_catalog.keys(item, "Path", "Sha256")
        filename = item["Path"]
        if not re.fullmatch(r"(operations/[A-Z][0-9]{2}|profiles/[a-z0-9.-]+)\.json", filename) or filename in files:
            raise ValueError(f"Invalid catalogue member {filename}")
        files.add(filename)
        value, content_hash = source_catalog.read(root / filename)
        if item["Sha256"] != content_hash:
            raise ValueError(f"Source manifest does not match {filename}")
        if "FamilyId" in value:
            for kind in ("Operations", "Signatures", "SourceEntries"):
                for row in value[kind]:
                    identity = row["OperationId" if kind == "Operations" else "Id"]
                    put(data[kind], identity, {**row, "FamilyId": value["FamilyId"]})
        else:
            profile = value["RuleSetId"]
            put(data["ProfileDomains"], profile, value["ProfileDomain"])
            for row in value["Entries"]:
                identity = (profile, row["OperationId"], row["AvailabilityId"])
                put(data["Capabilities"], identity, row)
    return manifest, digest, data


def put(target, key, row):
    if key in target:
        raise ValueError(f"Duplicate catalogue row {key}")
    target[key] = row


def differences(before, after):
    for key in sorted(before.keys() | after.keys()):
        if key not in before:
            yield {"Id": key, "Change": "added", "After": after[key]}
        elif key not in after:
            yield {"Id": key, "Change": "removed", "Before": before[key]}
        elif before[key] != after[key]:
            old, new = before[key], after[key]
            fields = sorted(old.keys() | new.keys())
            yield {"Id": key, "Change": "modified", "Fields": {
                field: {"Before": old.get(field), "After": new.get(field)}
                for field in fields if field not in old or field not in new or old[field] != new[field]}}


def upstream_files(checkout, before, after):
    for commit in (before, after):
        if not re.fullmatch(r"[0-9a-f]{40}", commit):
            raise ValueError("The upstream pin must be a full commit SHA")
        subprocess.run(["git", "-C", checkout, "cat-file", "-e", commit + "^{commit}"], check=True)
    raw = subprocess.check_output(["git", "-C", checkout, "diff", "--no-ext-diff", "--no-renames",
                                   "--name-status", "-z", before, after, "--"])
    records = raw.decode().split("\0")
    if records.pop() != "":
        raise ValueError("Incomplete Git file change list")
    result = {"JavaSources": [], "LicenseAndNotice": []}
    for index in range(0, len(records), 2):
        state, name = records[index:index + 2]
        path = Path(name)
        if path.name.split(".")[0].upper() in {"LICENSE", "LICENCE", "COPYING", "NOTICE", "COPYRIGHT"}:
            result["LicenseAndNotice"].append({"Change": state, "Path": name})
        if path.suffix == ".java" and "src/main/java" in name and path.parts[0].startswith("jOOQ"):
            result["JavaSources"].append({"Change": state, "Path": name})
    return result


def affected_corpus(before, after, changes, global_change):
    """Select checked-in operation fixtures and profile rules using both snapshots."""
    families = set()
    operations = set()
    per_profile = defaultdict(set)
    changed_profiles = {entry["Id"] for entry in changes["ProfileDomains"]}
    changed_operations = {entry["Id"] for entry in changes["Operations"]}
    changed_signatures = {entry["Id"] for entry in changes["Signatures"]}
    semantic_operations = {entry["Id"] for entry in changes["Operations"] if entry["Change"] != "modified" or
                           entry["Fields"].keys() - {"Upstream", "FamilyId"}}
    signature_routes = {entry["Id"] for entry in changes["Signatures"] if entry["Change"] != "modified" or
                        entry["Fields"].keys() & {"Disposition", "OperationId", "CSharpMethods"}}
    changed_sources = {entry["Id"] for entry in changes["SourceEntries"]}
    for data in (before, after):
        operations.update(data["Operations"] if global_change else semantic_operations & data["Operations"].keys())
        families.update(data["Operations"][op]["FamilyId"] for op in changed_operations & data["Operations"].keys())
        for identity in changed_signatures & data["Signatures"].keys():
            row = data["Signatures"][identity]
            families.add(row["FamilyId"])
            if identity in signature_routes and row["OperationId"] in data["Operations"]:
                operations.add(row["OperationId"])
        for identity in changed_sources & data["SourceEntries"].keys():
            entry = data["SourceEntries"][identity]
            families.add(entry["FamilyId"])
            families.update(entry.get("RelatedFamilies", ()))
        for profile, operation, _ in data["Capabilities"]:
            if profile in changed_profiles:
                per_profile[operation].add(profile)
    for difference in changes["Capabilities"]:
        profile, operation, _ = difference["Id"]
        per_profile[operation].add(profile)

    selected_profiles = defaultdict(set)
    fixtures = defaultdict(set)
    for data in (before, after):
        for profile, operation, _ in data["Capabilities"]:
            if operation in operations or profile in per_profile.get(operation, ()):
                selected_profiles[operation].add(profile)
        for operation in (operations | per_profile.keys()) & data["Operations"].keys():
            row = data["Operations"][operation]
            families.add(row["FamilyId"])
            fixtures[operation].update(row["Fixtures"])
    return {
        "SourceFamilies": sorted(families),
        "Operations": [
            {"OperationId": operation, "Fixtures": sorted(owners), "Profiles": sorted(selected_profiles[operation])}
            for operation, owners in sorted(fixtures.items())
        ],
    }


def report(base, head, checkout=None):
    old, old_hash, before = snapshot(base)
    new, new_hash, after = snapshot(head)
    changes = {key: list(differences(value, after[key])) for key, value in before.items()}
    contract = list(differences({"catalog": {k: old[k] for k in ("ContractVersion", "RulesVersion")}},
                                {"catalog": {k: new[k] for k in ("ContractVersion", "RulesVersion")}}))
    return {
        "Before": {"SourceCatalogHash": old_hash, "Upstream": old["Upstream"]},
        "After": {"SourceCatalogHash": new_hash, "Upstream": new["Upstream"]},
        "ContractAndRules": contract,
        "Changes": changes,
        "AffectedCorpus": affected_corpus(before, after, changes, bool(contract)),
        "UpstreamFiles": upstream_files(checkout, old["Upstream"]["Commit"], new["Upstream"]["Commit"]) if checkout else None,
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("head", type=Path)
    parser.add_argument("--upstream", type=Path, help="local git repository containing both immutable upstream pins")
    args = parser.parse_args()
    print(json.dumps(report(args.base, args.head, args.upstream), indent=2, ensure_ascii=False))
