"""Reconcile each pinned SQL/JSON policy declaration with one exact four-engine package run."""

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
import xml.etree.ElementTree as ET
from zipfile import ZipFile

import document_path_policies as policies

REPOSITORY = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(REPOSITORY))
from eng.orm.catalog import verify as binding_catalog

PROFILES = {"PostgreSql": "postgresql-18", "Sqlite": "sqlite-3.45",
            "MySql": "mysql-8.4", "MariaDb": "mariadb-11.8"}


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def read(path):
    return json.loads(path.read_bytes())


def installed_catalog(run, build_receipt):
    receipt = read(run / "receipt.json")
    build = read(build_receipt)
    commit = build["commit"]
    completed = receipt.get("completedEngines", receipt["verified"])
    if (not re.fullmatch("[a-f0-9]{40}", commit) or commit != receipt["commit"] or
            receipt["sha256"] != build["sha256"] or sorted(completed) != sorted(PROFILES)):
        raise ValueError("The build and four-engine receipts must identify the same candidate.")
    restored, = (run / "restore/korda.orm").glob("*/*.nupkg")
    config = ET.parse(run / "consumer/NuGet.Config")
    source = config.find("./packageSources/add[@key='candidate']")
    if source is None:
        raise ValueError("Missing candidate package source.")
    feed = Path(source.attrib["value"]).resolve()
    archive, = feed.glob("*.nupkg")
    if (Path(read(restored.parent / ".nupkg.metadata")["source"]).resolve() != feed or
            digest(archive) != build["sha256"] or digest(restored) != build["sha256"]):
        raise ValueError("The archive and the restored package must match the build receipt.")
    catalog = restored.parent / "tools/net11.0/any/catalog"
    with ZipFile(archive) as package:
        def shipped(name):
            payload = package.read("tools/net11.0/any/catalog/" + name)
            if (catalog / name).read_bytes() != payload:
                raise ValueError(f"Installed catalog differs from the archive at {name}")
            return payload

        index = json.loads(shipped("catalog.json"))

        def source_digest(path):
            blob = subprocess.check_output(["git", "show", f"{commit}:{path}"], cwd=REPOSITORY)
            return hashlib.sha256(blob).hexdigest()

        if index["SourceCatalogHash"] != source_digest("src/Orm/Language/Catalog/catalog.json"):
            raise ValueError("The package source catalog does not match its recorded commit.")
        indexed = {r["Path"]: r["Sha256"] for r in index["Files"]}
        for name in ("method-bindings.json", "operations/E13.json", *("profiles/" + p + ".json" for p in PROFILES.values())):
            if hashlib.sha256(shipped(name)).hexdigest() != indexed[name]:
                raise ValueError(f"Invalid package catalog fingerprint for {name}")
            source_path = ("src/Orm/Compiler/Catalog/" if name == "method-bindings.json" else "src/Orm/Language/Catalog/") + name
            if indexed[name] != source_digest(source_path):
                raise ValueError(f"Package input {name} differs from commit {commit}")
    return catalog, receipt


def check_sites(run, catalog, receipt):
    manifest = run / "manifest.json"
    data = read(manifest)
    coverage = {s["logicalPath"]: s["sourceChecksum"] for s in data["sourceCoverage"]}
    # The CLR method for a staged Value default differs from the direct Query
    # convenience method even though their emitted operation IDs are identical.
    with TemporaryDirectory() as tmp:
        expected = Path(tmp)
        policies.write(expected)
        for name in ("CompiledPathPolicies.cs", "OriginalPathPolicies.cs", "PathPolicyCases.cs",
                     "Program.cs", "PathPolicyChecks.cs", "CompiledColumnPath.cs", "OriginalColumnPath.cs",
                     "CompiledStagedDefaults.cs", "OriginalStagedDefaults.cs"):
            source = run / "consumer" / name
            if digest(source) != coverage.get(name) or source.read_bytes() != (expected / name).read_bytes():
                raise ValueError(f"Consumer fixture and manifest disagree at {name}")
    measured = policies.check_manifest(manifest, run / "consumer/CompiledPathPolicies.cs", catalog / "profiles")
    if measured != (receipt["compiled"], receipt["templates"], receipt["off"]):
        raise ValueError("The manifest and consumer receipt disagree on the emitted sites.")

    # The main 189 calls all capture the document. Their successful templates
    # cannot establish that the separate stored and mixed sites compiled.
    control = next(s for s in data["sites"] if s["source"]["logicalPath"] == "CompiledPathPolicies.cs")
    profiles = {(c["profileIdentity"], c["provenance"]) for c in control["candidates"]}
    return {key: extra_sites(data["sites"], run / "consumer", profiles, name)
            for key, name in (("storedSites", "ColumnPath"), ("stagedSites", "StagedDefaults"))}


def extra_sites(sites, consumer, profiles, suffix):
    totals = {"compiled": 0, "templates": 0, "off": 0}
    for original in (False, True):
        name = ("Original" if original else "Compiled") + suffix + ".cs"
        terminals = {}
        method = None
        for i, code in enumerate((consumer / name).read_text().splitlines(), 1):
            if "internal static string?" in code:
                method = code.split("internal static string? ", 1)[1].split("(", 1)[0]
            if "Sql.Select(" in code:
                if suffix == "StagedDefaults":
                    terminals[i] = {"OnEmpty": "document.default-on-empty", "OnError": "document.default-on-error"}[method]
                else:
                    terminals[i] = "document.null-on-error"
        selected = [s for s in sites if s["source"]["logicalPath"] == name]
        if not terminals or len(selected) != len(terminals) or {s["source"]["startLine"] for s in selected} != terminals.keys():
            raise ValueError(f"Missing or duplicate terminal in {name}")
        for site in selected:
            if original:
                if site["classification"] != "RuntimeExplicit" or site["templates"]:
                    raise ValueError(f"{name} must use the explicit runtime path.")
                totals["off"] += 1
                continue
            actual = {(c["profileIdentity"], c["provenance"]) for c in site["candidates"] if c["rejectionReason"] is None}
            identities = {t["profileIdentity"] for t in site["templates"]}
            if (site["classification"] != "Compiled" or actual != profiles or len(site["candidates"]) != len(profiles) or
                    identities != {identity for identity, _ in profiles} or len(site["templates"]) != len(identities) or
                    not {"document.json-value", "document.returning", terminals[site["source"]["startLine"]]} <= set(site["bindingIds"])):
                raise ValueError(f"Incomplete bindings or profile templates in {name}")
            totals["compiled"] += 1
            totals["templates"] += len(identities)
    return totals


def engine_results(run):
    pg, _ = policies.outcomes(run / "PostgreSql.log", "reference")
    results = {}
    expected_keys = {(r, policy, path, i) for r in policies.RECEIVERS for policy in policies.POLICIES
                     for path in policies.PATHS for i in range(len(policies.DOCUMENTS))}
    if pg.keys() != expected_keys:
        raise ValueError("Incomplete PostgreSQL reference outcomes.")
    references = {"": pg}
    for group, samples in policies.CHANGING_INPUTS.items():
        reference, _ = policies.outcomes(run / "PostgreSql.log", "reference" + group)
        keys = {(receiver, policy, "Runtime", i) for receiver in policies.RECEIVERS
                for policy in policies.POLICIES for i in range(len(samples))}
        if reference.keys() != keys:
            raise ValueError(f"Incomplete PostgreSQL {group} reference.")
        references[group] = reference
    for family in PROFILES:
        log = run / (family + ".log")
        lines = set(log.read_text().splitlines())
        dispatch = {line for line in lines if line.startswith("dispatch") and "\t" in line}
        expected = {f"dispatch{group}\tpolicy\t{len(reference)}\t0" for group, reference in references.items()}
        if family == "Sqlite":
            expected.update(f"dispatch{group}\treplay\t0\t{len(reference)}" for group, reference in references.items())
        versions = {"PostgreSql": "18", "Sqlite": "3.45", "MySql": "8.4", "MariaDb": "11.8"}
        complete = re.compile(re.escape(family + " " + versions[family]) +
                              r"(?:[.\-][^ ]+)? dynamic=False JSON path policies verified")
        if (dispatch != expected or f"stored-path\t{family}\tverified" not in lines or
                f"staged-defaults\t{family}\tverified" not in lines or
                not any(complete.fullmatch(line) for line in lines)):
            raise ValueError(f"Incomplete {family} Native AOT run or unexpected dispatch counts.")
        counts, differences = {}, []
        for group, reference in references.items():
            actual, _ = policies.outcomes(log, "policy" + group)
            _, mismatches, _ = policies.check_database(reference, log, family, group)
            different = {tuple(row[:4]) for row in mismatches}
            differences.extend([receiver, policy, path + group, i, observed, expected]
                               for receiver, policy, path, i, observed, expected in mismatches)
            for key, result in actual.items():
                if key in different:
                    kind = "difference"
                elif result.startswith("db/"):
                    kind = "error"
                elif result.startswith("korda/"):
                    kind = "parameter rejection"
                else:
                    kind = "value"
                counts.setdefault((key[0], key[1]), Counter())[kind] += 1
        results[family] = counts, differences
    return results


def audit(run, build_receipt):
    catalog, receipt = installed_catalog(run, build_receipt)
    extras = check_sites(run, catalog, receipt)
    results = engine_results(run)
    exact = {family for family, (_, differences) in results.items() if not differences}
    if exact != set(receipt["verified"]):
        raise ValueError("The four physical comparisons disagree with the verified engine list.")
    rows = declarations(catalog, results)
    return {"candidate": receipt["commit"], "sha256": receipt["sha256"], "compiled": receipt["compiled"],
            "templates": receipt["templates"], "off": receipt["off"], **extras, "declarations": rows}


def declarations(catalog, results):
    operations = policies.operations(catalog)
    bindings = {binding_catalog.binding_key(r): r for r in read(catalog / "method-bindings.json")["Bindings"]}
    signatures = {s["Id"]: s for s in read(catalog / "operations/E13.json")["Signatures"]}
    profiles = {family: {(r["OperationId"], r["AvailabilityId"]): r
                         for r in read(catalog / "profiles" / (profile + ".json"))["Entries"]}
                for family, profile in PROFILES.items()}
    states = {family: {k: r["State"] for k, r in entries.items()} for family, entries in profiles.items()}
    rows = []
    for (receiver, policy), (source, op) in operations.items():
        if receiver == "Query" and policy in ("DefaultOnEmpty", "DefaultOnError"):
            continue  # Only the staged Value receiver owns these source declarations.
        signature = signatures[source]
        method, = signature["CSharpMethods"]
        binding = bindings.get(binding_catalog.source_catalog.public_method_key(method))
        problems = list(binding_catalog.admission_gaps(signature, bindings, states))
        receivers = ["Query", "WrappedQuery"] if receiver == "Query" else ["Value"]
        engines = {}
        for family, entries in profiles.items():
            counts, differences = results[family]
            outcomes = sum((counts[r, policy] for r in receivers), Counter())
            mismatches = [d for d in differences if d[0] in receivers and d[1] == policy]
            if mismatches:
                problems.append(f"{family}: {len(mismatches)} physical outcomes differ")
            cell = entries[op, "default"]
            engines[family] = {"generalState": cell["State"], "phase": cell["Phase"],
                               "loweringRule": cell["LoweringRuleId"], "reason": cell["ReasonId"],
                               "validators": cell["ValidatorIds"], "outcomes": dict(outcomes),
                               "differences": mismatches}
        if policy == "Returning":
            problems.append("The path corpus exercises one returned type per receiver. Review the typed RETURNING corpus separately.")
        rows.append({"sourceId": source, "signature": signature["Signature"], "receiver": receiver,
                     "operation": op, "policy": policy, "disposition": signature["Disposition"],
                     "method": binding["DocumentationId"] if binding else None, "engines": engines, "gaps": problems})
    if len({r["sourceId"] for r in rows}) != len(rows) or len(rows) != 12:
        raise ValueError("Expected twelve distinct original declarations.")
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=Path, help="Native AOT consumer run with its restore, manifest, sources and four database logs")
    parser.add_argument("build_receipt", type=Path, help="Build receipt containing the source commit and archive SHA-256")
    parser.add_argument("--require-ready", action="append", default=[], metavar="SOURCE_ID",
                        help="Fail if a named pinned declaration still has gaps")
    args = parser.parse_args()
    report = audit(args.run, args.build_receipt)
    print(json.dumps(report, indent=2))
    ready = {row["sourceId"] for row in report["declarations"] if not row["gaps"]}
    blocked = sorted(set(args.require_ready) - ready)
    if blocked:
        sys.exit("Missing source admission evidence for " + ", ".join(blocked))
