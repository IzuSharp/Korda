"""Read immutable Git and NuGet data for the CI planner and package verifier."""

from functools import lru_cache
import hashlib
import json
import sys
from catalog import git, load_catalog
from registry import public_heads
from language import purpose

PROVIDERS = ("sqlite", "postgresql")
IDS = {p: name for p, name in load_catalog().packages.items() if p in PROVIDERS}


def files(tree):
    return {
        entry.split(b"\t", 1)[1].decode(): entry
        for entry in git("ls-tree", "-rz", tree).split(b"\0")
        if entry
    }


@lru_cache(maxsize=256)
def manifest_payload(blob):
    """Only descriptive archive metadata can be removed from a managed-input fingerprint."""
    data = json.loads(git("cat-file", "blob", blob))
    for key in ("description", "readme", "license", "licenseExpression"):
        data.pop(key, None)
    return json.dumps(data, sort_keys=True, separators=(",", ":")).encode()


def manifest_payload_entry(entry):
    header, path = entry.split(b"\t", 1)
    mode, kind, blob = header.split()
    return (
        b" ".join((mode, kind, hashlib.sha256(manifest_payload(blob.decode())).hexdigest().encode()))
        + b"\t"
        + path
    )


def fingerprints(catalog, entries, *, include_metadata=True):
    digests = {p: hashlib.sha256() for p in catalog.packages}
    for path, entry in entries.items():
        module, kind = catalog.owner(path)
        role = purpose(path, kind)
        owners = set(catalog.shared_inputs.get(path, ()))
        if role == "sources" or (include_metadata and role == "metadata"):
            owners.add(module)
        for name, digest in digests.items():
            if role == "metadata" and catalog.modules[module].get("package_manifest") and name != module:
                continue
            if owners & catalog.dependencies(name):
                item = entry
                if path == catalog.modules[module].get("package_manifest") and (
                    not include_metadata or name != module
                ):
                    item = manifest_payload_entry(entry)
                digest.update(item + b"\0")
    for name, digest in digests.items():
        digest.update(catalog.packages[name].encode() + b"\0")
        for module in sorted(catalog.dependencies(name)):
            spec = catalog.modules[module]
            if spec.get("artifacts"):
                digest.update(json.dumps([module, spec["artifacts"], spec["run"]]).encode())
        if catalog.modules[name].get("pack"):
            digest.update(json.dumps([catalog.packages[name], catalog.modules[name]["pack"]]).encode())
    return {name: digest.hexdigest() for name, digest in digests.items()}


def inputs(tree):
    return fingerprints(load_catalog(tree), files(tree))


if __name__ == "__main__":
    command, *ids = sys.argv[1:]
    if command != "heads":
        raise ValueError(command)
    packages = load_catalog().packages
    print(json.dumps(public_heads({p: packages[p] for p in ids})))
