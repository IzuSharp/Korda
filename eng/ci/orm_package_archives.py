"""Check a reviewed ORM archive against its actual nuspec, contents and Git inputs."""

import json
from functools import lru_cache
import re
import shutil
import zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

from orm_package_graph import read_json, unique_object

FIELDS = {
    "id",
    "version",
    "module",
    "origin",
    "source_commit",
    "inputs",
    "archive",
    "upload_archive_sha256",
    "unsigned_entries",
    "dependencies",
}
REGISTRY = "https://api.nuget.org/v3/index.json"


def compatibility():
    # validate_public already locates the existing repository compatibility library.
    from validate_public import compat

    return compat


@lru_cache(maxsize=32)
def historical_inputs(commit):
    from facts import inputs

    return inputs(commit)


def inspect_archive(path, cohort, identity, fingerprint, head, metadata_only=False):
    compat = compatibility()
    module, number, origin = cohort.nodes[identity]
    if path.is_symlink() or not path.is_file() or path.name != f"{identity}.{number}.nupkg":
        raise ValueError(f"Unexpected package filename or missing regular file: {path.name}")
    manifest = cohort.manifests[module]
    edges = cohort.edges(identity)
    expected = edges | manifest["externalDependencies"]
    if not re.fullmatch(r"[0-9a-f]{64}", fingerprint):
        raise ValueError(f"Missing verified input hash for {identity}")
    entries = compat.package_entries(path)
    with zipfile.ZipFile(path) as archive:
        nuspecs = [key for key in entries if key.endswith(".nuspec")]
        if len(nuspecs) != 1 or archive.getinfo(nuspecs[0]).file_size > 1024 * 1024:
            raise ValueError("Expected one bounded nuspec")
        raw = archive.read(nuspecs[0])
        if b"<!DOCTYPE" in raw.upper() or b"<!ENTITY" in raw.upper():
            raise ValueError("Unsupported nuspec declaration")
        metadata = ET.fromstring(raw).find("{*}metadata")
        if (
            metadata is None
            or metadata.findtext("{*}id") != identity
            or metadata.findtext("{*}version") != number
        ):
            raise ValueError(f"Wrong nuspec ID or version for {identity}")
        repository = metadata.find("{*}repository")
        if (
            repository is None
            or repository.get("url", "").removesuffix(".git") != "https://github.com/IzuSharp/Korda"
        ):
            raise ValueError(f"Unverified source repository for {identity}")
        commit = repository.get("commit", "")
        if not re.fullmatch(r"[a-f0-9]{40}", commit) or (origin == "candidate" and commit != head):
            raise ValueError(f"Unexpected package source commit for {identity}")
        info = json.loads(archive.read("korda/public.json"), object_pairs_hook=unique_object)
        if info.get("inputs") != fingerprint:
            raise ValueError(f"Unexpected inputs for {identity}")
        if origin == "published" and historical_inputs(commit).get(module) != fingerprint:
            raise ValueError(f"Published source commit does not have the accepted inputs for {identity}")
        dependencies = metadata.find("{*}dependencies")
        groups = [] if dependencies is None else dependencies.findall("{*}group")
        if groups and dependencies.findall("{*}dependency"):
            raise ValueError("Mixed direct and target-framework dependency groups")
        for group in groups or [dependencies]:
            actual = {}
            for dep in [] if group is None else group.findall("{*}dependency"):
                name = dep.attrib["id"]
                if name in actual or ("[" + expected.get(name, "") + "]") != dep.get("version"):
                    raise ValueError(f"Unlisted, duplicate or non-exact nuspec dependency: {name}")
                if name in {"Korda.Orm.Generators", "Korda.Orm.Precompile"} and dep.attrib.keys() != {
                    "id",
                    "version",
                }:
                    raise ValueError(f"Build assets cannot be filtered from the {name} dependency")
                actual[name] = expected[name]
            if actual != expected:
                raise ValueError(f"Nuspec dependencies differ from registered pins for {identity}")
        if identity in {"Korda.Orm.Generators", "Korda.Orm.Precompile", "Korda.Orm.Schema"} and any(
            key.split("/")[0].lower() in {"lib", "ref", "runtimes"} for key in entries
        ):
            raise ValueError(f"{identity} leaks tool assets into the application")
        if metadata_only:
            description = metadata.findtext("{*}description", "").strip()
            readme = metadata.findtext("{*}readme", "")
            if not description or not readme or readme not in entries or not archive.read(readme).strip():
                raise ValueError("The package must declare its description and contain its README")
            if manifest.get("description") != description:
                raise ValueError("The packaged description differs from its reviewed metadata input")
            source = (cohort.root / manifest.get("readme", "")).resolve()
            if (
                not source.is_relative_to(cohort.root.resolve())
                or not source.is_file()
                or source.read_bytes() != archive.read(readme)
            ):
                raise ValueError("Packaged README differs from its reviewed metadata input")
    item = dict(
        id=identity,
        version=number,
        module=module,
        origin=origin,
        source_commit=commit,
        inputs=fingerprint,
        archive=path.name,
        upload_archive_sha256=compat.file_hash(path),
        unsigned_entries=entries,
        dependencies=edges,
    )
    compat.package_payload(path, item)
    return item


def published_archive(identity, number, path, work, root):
    from registry import package

    path.write_bytes(package(identity, number))
    policy = read_json(root / "tests/Verification.Compatibility/signature-policy.json")
    compatibility().verify_signature(path, policy, work / "signature")


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2, sort_keys=False) + "\n", encoding="utf-8")


def stage_feed(feed, manifest_path, identities, records, paths):
    feed.mkdir()
    items = []
    for name in sorted(identities):
        item = records[name]
        output = feed / item["archive"]
        shutil.copyfile(paths[name], output)
        if compatibility().file_hash(output) != item["upload_archive_sha256"]:
            raise ValueError(f"{name} changed while being staged")
        output.chmod(0o444)
        items.append(item)
    feed.chmod(0o555)
    if manifest_path:
        write_json(manifest_path, {"schema_version": 1, "packages": items})
        manifest_path.chmod(0o444)


PROFILE_FILES = {
    "PostgreSql": "postgresql-18.json",
    "Sqlite": "sqlite-3.45.json",
    "MySql": "mysql-8.4.json",
    "MariaDb": "mariadb-11.8.json",
}


def provider_metadata_items(document, props):
    metadata = {"Family", "ContractVersion", "ProfileCatalogHash"}
    names = set()
    namespace = "{http://schemas.microsoft.com/developer/msbuild/2003}"
    for element in document.iter():
        element.tag = element.tag.removeprefix(namespace)
    if document.tag != "Project" or document.attrib.keys() - {"Label", "ToolsVersion"}:
        raise ValueError(f"Expected static MSBuild declarations in {props}")
    for group in document:
        if group.tag != "ItemGroup" or group.attrib.keys() - {"Label"}:
            raise ValueError(f"Expected an unconditional ItemGroup in {props}")
        for item in group:
            include = item.get("Include", "")
            if (
                item.tag != "KordaOrmProviderFamily"
                or item.attrib.keys() - ({"Include", "Label"} | metadata)
                or not include.strip()
                or any(char in include for char in "*?$@%();")
                or include in names
            ):
                raise ValueError(f"Expected one static included family item in {props}")
            names.add(include)
            values = {field: item.attrib[field] for field in metadata & item.attrib.keys()}
            for child in item:
                if child.tag not in metadata or child.tag in values or child.attrib or len(child):
                    raise ValueError(f"Unexpected or conditional family metadata in {props}")
                values[child.tag] = child.text
            if values.keys() != metadata:
                raise ValueError(f"Missing family metadata in {props}")
            yield values


def verify_build_assets(paths, records):
    for name in ("Korda.Orm.Generators", "Korda.Orm.Precompile"):
        if name in paths and not all(
            f"buildTransitive/{name}.{ext}" in records[name]["unsigned_entries"]
            for ext in ("props", "targets")
        ):
            raise ValueError(f"Required transitive build assets are absent from {name}")
    for provider in ("PostgreSql", "Sqlite", "MySql"):
        name = "Korda.Orm." + provider
        if name not in paths:
            continue
        required = {"Korda.Orm.Execution", "Korda.Orm.Generators", "Korda.Orm.Precompile"}
        if records[name]["dependencies"].keys() != required:
            raise ValueError(f"{name} must carry all three exact product dependencies")
        props = f"buildTransitive/{name}.props"
        with zipfile.ZipFile(paths[name]) as archive:
            if props not in archive.namelist() or archive.getinfo(props).file_size > 1024 * 1024:
                raise ValueError(f"Missing or oversized provider metadata: {props}")
            document = ET.fromstring(archive.read(props))
        expected = {provider, "MariaDb"} if provider == "MySql" else {provider}
        families = set()
        for metadata in provider_metadata_items(document, props):
            family = metadata["Family"]
            if family not in expected or family in families or metadata["ContractVersion"] != "0.4.0":
                raise ValueError(f"Unexpected provider family or contract in {props}")
            families.add(family)
            catalog = "tools/net11.0/any/catalog/profiles/" + PROFILE_FILES[family]
            digest = records["Korda.Orm.Precompile"]["unsigned_entries"].get(catalog)
            if not digest or metadata["ProfileCatalogHash"] != digest:
                raise ValueError(f"Provider metadata does not match its private profile catalogue: {family}")
        if families != expected:
            raise ValueError(f"Provider family metadata is incomplete in {props}")


def validate_feeds(cohort, records, feeds, fingerprints, head, metadata_only=False):
    by_name = {item["id"]: item for item in records}
    if list(by_name) != sorted(cohort.nodes) or len(records) != len(cohort.nodes):
        raise ValueError("Manifest package set or order differs from the reviewed graph")
    paths = {}
    for role, feed in feeds.items():
        expected_files = set()
        if feed.is_symlink() or not feed.is_dir():
            raise ValueError(f"Invalid {role} feed")
        for name in sorted(cohort.nodes):
            if cohort.role(name) != role:
                continue
            module, number, origin = cohort.nodes[name]
            item = by_name[name]
            has_feed = "feed" in item
            if item.keys() != (FIELDS | ({"feed"} if has_feed else set())) or (
                has_feed and item["feed"] != role
            ):
                raise ValueError(f"Unexpected manifest fields or feed role for {name}")
            filename = f"{name}.{number}.nupkg"
            if item["archive"] != filename:
                raise ValueError("Archive must be the contained canonical filename")
            path = feed / filename
            observed = inspect_archive(
                path,
                cohort,
                name,
                fingerprints[module],
                head,
                metadata_only=metadata_only and name == cohort.target,
            )
            if observed != {k: v for k, v in item.items() if k != "feed"}:
                raise ValueError(f"Package contents or provenance changed for {name}")
            paths[name] = path
            expected_files.add(path)
        if expected_files != set(feed.iterdir()):
            raise ValueError(f"Unexpected contents in {role} feed")
    if not metadata_only:
        verify_build_assets(paths, by_name)
    compatibility().validate_closure({"schema_version": 1, "packages": records}, paths)
    return paths
