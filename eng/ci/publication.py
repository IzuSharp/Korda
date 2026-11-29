"""Schedule the reviewed NuGet cohort and verify its prerequisite registry archives."""

import argparse
import json
from pathlib import Path
import sys
import tempfile

from catalog import ROOT, load_catalog


def publication_stages(plan, *, event, ref, repository, enabled):
    """Return independent releases in dependency order for the three product tiers."""
    stages = [[], [], []]
    if (event, ref, repository, enabled) != ("push", "refs/heads/main", "IzuSharp/Korda", "true"):
        return stages
    pending = {row["module"]: row for row in plan["releases"]}
    if not pending:
        return stages
    graph = load_catalog()
    dependencies = {}
    for module in pending:
        spec = graph.modules[module]
        edges = set()
        if "package_manifest" in spec:
            manifest = json.loads((ROOT / spec["package_manifest"]).read_text())
            for identity, edge in manifest["ownedDependencies"].items():
                other = edge["module"]
                if graph.packages.get(other) != identity:
                    raise ValueError(f"{module}: unregistered owned dependency {identity}")
                version = edge["version"]
                if version == "candidate":
                    version = plan["versions"][module]
                    if other in pending and plan["versions"][other] != version:
                        raise ValueError(f"{module}: initial cohort version differs from {other}")
                if other in pending and plan["versions"][other] == version:
                    edges.add(other)
        dependencies[module] = edges

    # Core, standalone tools and existing independent packages can publish together.
    # Execution and the providers have at most two further levels of owned dependencies.
    for stage in stages:
        ready = {module for module, edges in dependencies.items() if not edges}
        stage.extend(pending[module] for module in sorted(ready))
        dependencies = {
            module: edges - ready for module, edges in dependencies.items() if module not in ready
        }
    if dependencies:
        raise ValueError(
            f"Owned package graph exceeds the reviewed release tiers or contains a cycle: {sorted(dependencies)}"
        )
    return stages


def verify_owned_dependencies(folder, module, *, download=None, verify=None):
    """Require the accepted version and signed payload of every owned prerequisite."""
    from registry import package
    from validate_public import compat

    graph = load_catalog()
    target = graph.packages[module]
    if "package_manifest" not in graph.modules[module]:
        return
    record = compat.read_json(folder / "release.json")
    # validate_public has already bound this complete record and its local archives
    # to the candidate and committed inputs. The publication check uses the same record.
    dependencies = [item for item in record["packages"] if item["id"] != target]
    if not dependencies:
        return
    if verify is None:
        sys.path.insert(0, str(ROOT / "src/Packaging.Release"))
        from release import verify_registry

        verify = verify_registry
    download = download or package
    policy = compat.read_json(ROOT / "tests/Verification.Compatibility/signature-policy.json")
    with tempfile.TemporaryDirectory(prefix="korda-release-dependencies-") as directory:
        scratch = Path(directory)
        for item in dependencies:
            identity, version = item["id"], item["version"]
            name = f"{identity}.{version}.nupkg"
            accepted = folder / "dependencies" / name
            if compat.file_hash(accepted) != item["upload_archive_sha256"]:
                raise ValueError(f"{identity}: staged dependency archive changed before publication")
            downloaded = scratch / name
            downloaded.write_bytes(download(identity, version))
            result = verify(accepted, downloaded, item, policy, scratch / identity)
            if not result["verified"]:
                raise ValueError(f"{identity} {version}: registry package did not verify")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("module")
    args = parser.parse_args()
    verify_owned_dependencies(args.candidate, args.module)
