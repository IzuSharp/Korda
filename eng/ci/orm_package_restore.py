"""Construct an invocation-local NuGet configuration and independently check restored contexts."""

from pathlib import Path
import xml.etree.ElementTree as ET

from orm_package_archives import REGISTRY, compatibility
from orm_package_graph import read_json

# These are the reviewed net11 transitive versions for the SQLite provider.
SQLITE_CLOSURE = {
    "Microsoft.Data.Sqlite.Core": "11.0.0",
    "SQLitePCLRaw.bundle_e_sqlite3": "3.0.5",
    "SQLitePCLRaw.config.e_sqlite3": "3.0.5",
    "SQLitePCLRaw.core": "3.0.5",
    "SQLitePCLRaw.provider.e_sqlite3": "3.0.5",
    "SQLite": "3.53.4",
}
SDK_PACKS = {
    "Microsoft.DotNet.ILCompiler",
    "runtime.linux-x64.Microsoft.DotNet.ILCompiler",
    "Microsoft.NET.ILLink.Tasks",
    "Microsoft.NETCore.App.Runtime.linux-x64",
    "Microsoft.AspNetCore.App.Runtime.linux-x64",
    "Microsoft.NETCore.App.Host.linux-x64",
    "Microsoft.NETCore.App.Runtime.NativeAOT.linux-x64",
}
HOST_ASSEMBLIES = {"korda.orm.compiler.dll", "korda.orm.precompile.build.dll", "korda.orm.generators.dll"}


def externals(cohort, owned, extra):
    result = {}

    def add(name, number):
        if name in result and result[name] != number:
            raise ValueError(f"Conflicting external versions for {name}")
        result[name] = number

    for name in owned:
        module = cohort.nodes[name][0]
        for external, number in cohort.manifests[module]["externalDependencies"].items():
            add(external, number)
    for name in extra:
        add(name, cohort.external_roots[name])
    if result.get("Microsoft.Data.Sqlite") == "11.0.0":
        for name, number in SQLITE_CLOSURE.items():
            add(name, number)
    return result


def restore_config(path, cohort, feeds, cache):
    document = ET.Element("configuration")
    sources = ET.SubElement(document, "packageSources")
    ET.SubElement(sources, "clear")
    mappings = ET.SubElement(document, "packageSourceMapping")
    ET.SubElement(mappings, "clear")
    for role, feed in feeds.items():
        names = sorted(name for name in cohort.nodes if cohort.role(name) == role)
        if not names:
            continue
        ET.SubElement(sources, "add", key=role, value=str(feed))
        mapping = ET.SubElement(mappings, "packageSource", key=role)
        for name in names:
            ET.SubElement(mapping, "package", pattern=name)
    ET.SubElement(sources, "add", key="external", value=REGISTRY)
    external = ET.SubElement(mappings, "packageSource", key="external")
    for name in sorted(set(externals(cohort, cohort.nodes, cohort.external_roots)) | SDK_PACKS):
        ET.SubElement(external, "package", pattern=name)
    config = ET.SubElement(document, "config")
    ET.SubElement(config, "add", key="globalPackagesFolder", value=str(cache))
    ET.SubElement(document, "fallbackPackageFolders").append(ET.Element("clear"))
    ET.ElementTree(document).write(path, encoding="utf-8", xml_declaration=True)


def verify_direct_roots(assets, context):
    # A provider-only project cannot gain a direct build-tool reference merely
    # because that tool is also somewhere in the provider's transitive closure.
    restore = assets["project"]["restore"]
    base = Path(restore["projectPath"]).parent
    projects = {
        (base / item["msbuildProject"]).resolve(): key
        for key, item in assets["libraries"].items()
        if item["type"] == "project"
    }
    expected = {name.casefold() for name in context["owned_roots"] + context["external_roots"]}
    sdk = {name.casefold() for name in SDK_PACKS}
    for target, libraries in assets["targets"].items():
        tfm = target.split("/", 1)[0]
        declarations = assets["project"]["frameworks"][tfm].get("dependencies", {})
        roots = {
            name.casefold()
            for name, item in declarations.items()
            if item.get("target") == "Package" and name.casefold() not in sdk
        }
        by_id = {key.rsplit("/", 1)[0].casefold(): key for key in libraries}
        todo = []
        for ref in restore["frameworks"][tfm].get("projectReferences", {}).values():
            key = projects.get((base / ref["projectPath"]).resolve())
            if key is None or key not in libraries:
                raise ValueError("Referenced project is missing from its actual restore target")
            todo.append(key)
        seen = set()
        while todo:
            key = todo.pop()
            if key in seen:
                continue
            seen.add(key)
            for dep in libraries[key].get("dependencies", {}):
                identity = dep.casefold()
                dep_key = by_id.get(identity)
                if dep_key is None:
                    raise ValueError(f"Unresolved project dependency {dep}")
                if libraries[dep_key]["type"] == "project":
                    todo.append(dep_key)
                elif identity not in sdk:
                    roots.add(identity)
        if roots != expected:
            raise ValueError(f"PackageReference roots differ for {context['id']}: {sorted(roots)}")


def verify_restores(directory, cohort, paths, cache, feeds, records, tool_stores):
    from orm_package_contexts import verify_tool_assets

    receipts = {directory / (context["id"] + ".json") for context in cohort.contexts}
    if set(directory.iterdir()) != receipts:
        raise ValueError("Expected the actual project.assets.json from each required restore context")
    allowed_sources = {
        str(feed) for role, feed in feeds.items() if any(cohort.role(name) == role for name in cohort.nodes)
    } | {REGISTRY}
    for context in cohort.contexts:
        receipt = directory / (context["id"] + ".json")
        if receipt.is_symlink():
            raise ValueError("Expected an owned restore receipt")
        assets = read_json(receipt)
        if context["kind"] == "dotnet-tool":
            verify_tool_assets(context, assets, tool_stores[context["id"]], cohort, records)
            continue
        if set(map(Path, assets["packageFolders"])) != {cache}:
            raise ValueError("Restore used a fallback or global package cache")
        sources = set(assets["project"]["restore"]["sources"])
        if sources != allowed_sources:
            raise ValueError(f"Unexpected restore sources: {sources ^ allowed_sources}")
        verify_direct_roots(assets, context)
        owned = cohort.closure(context["owned_roots"])
        external = externals(cohort, owned, context["external_roots"])
        expected = {name.casefold(): number for name, number in external.items()}
        found = {}
        for key, library in assets["libraries"].items():
            name, number = key.rsplit("/", 1)
            if library["type"] != "package":
                if name.lower().startswith("korda."):
                    raise ValueError(f"Restore substituted project {name} for an owned package")
                continue
            if name.lower().startswith("korda."):
                canonical = next((n for n in owned if n.lower() == name.lower()), None)
                if canonical is None:
                    raise ValueError(f"Unrelated owned package {name} in {context['id']}")
                store = cache / library["path"]
                candidate = store / f"{name.lower()}.{number.lower()}.nupkg"
                if (
                    library["path"] != f"{name.lower()}/{number.lower()}"
                    or not store.resolve().is_relative_to(cache.resolve())
                    or candidate.is_symlink()
                ):
                    raise ValueError(f"Unexpected cache path for {name}")
                source = read_json(store / ".nupkg.metadata").get("source")
                if source != str(feeds[cohort.role(canonical)]):
                    raise ValueError(f"NuGet obtained {name} from a different source")
                if compatibility().file_hash(candidate) != records[canonical]["upload_archive_sha256"]:
                    raise ValueError(f"NuGet restored an unverified archive for {canonical}")
            elif name.casefold() in {item.casefold() for item in SDK_PACKS}:
                if number != "11.0.0":
                    raise ValueError(f"Unexpected SDK/AOT runtime pack {key}")
            else:
                found[name.casefold()] = number
        if found != expected:
            raise ValueError(f"External restore closure differs for {context['id']}: {found}")
        for target in assets["targets"].values():
            for library in target.values():
                for asset in ("runtime", "native", "runtimeTargets"):
                    for path in library.get(asset, {}):
                        filename = Path(path).name.casefold()
                        if filename in HOST_ASSEMBLIES or filename.startswith(
                            ("microsoft.codeanalysis", "microsoft.build.")
                        ):
                            raise ValueError(f"Compiler or MSBuild asset leaked into runtime paths: {path}")
        compatibility().validate_closure(
            {"schema_version": 1, "packages": [records[name] for name in sorted(owned)]},
            {name: paths[name] for name in owned},
            assets,
        )
