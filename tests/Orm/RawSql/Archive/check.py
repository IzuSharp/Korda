"""Restore and execute the normal and Off Raw consumers from the staged Korda.Orm archive."""
import argparse
import os
from pathlib import Path
import shlex
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
RAW = HERE.parent
ROOT = RAW.parents[2]
sys.path.insert(0, str(ROOT / "eng/ci"))
from catalog import load_catalog
from facts import inputs
from orm_package_archives import validate_feeds
from orm_package_graph import Cohort, read_json
from orm_package_payload import observe_publish, verify_publishes
from orm_package_restore import restore_config, verify_restores

PROVIDERS = {"postgresql": "Postgres", "mysql": "MySql", "mariadb": "MariaDb", "sqlite": "Sqlite"}
PACKAGE = "Korda.Orm"


def commands(mode):
    project = "RawArchive.csproj"
    settings = [] if mode == "default" else ["-p:KordaOrmPrecompileMode=Off"]
    native = ["-r", "linux-x64", "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true"]
    yield ["dotnet", "restore", project, "--configfile", "../NuGet.Config", *settings]
    yield ["dotnet", "msbuild", project, "-nologo", "-getProperty:KordaOrmPrecompileMode", *settings]
    yield ["dotnet", "build", project, "-c", "Release", "--no-restore", *settings]
    yield ["dotnet", "restore", project, "--configfile", "../NuGet.Config", *native, *settings]
    yield ["dotnet", "publish", project, "-c", "Release", "--no-restore", *native, *settings, "-o", "../publish-" + mode]
    yield ["../publish-" + mode + "/RawArchive"]


def write_project(directory, name, version, *, executable, library=False):
    project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    props = ET.SubElement(project, "PropertyGroup")
    for key, value in {
        "TargetFramework": "net11.0", "Nullable": "enable", "ImplicitUsings": "enable",
        "OutputType": "Exe" if executable else "Library",
    }.items():
        ET.SubElement(props, key).text = value
    items = ET.SubElement(project, "ItemGroup")
    ET.SubElement(items, "PackageReference", Include=PACKAGE, Version=f"[{version}]")
    if library:
        ET.SubElement(items, "ProjectReference", Include="../library/RawLibrary.csproj")
    ET.ElementTree(project).write(directory / (name + ".csproj"), encoding="utf-8", xml_declaration=True)


def prepare(directory, provider, version):
    app = directory / "app"
    app.mkdir()
    shutil.copyfile(ROOT / "global.json", directory / "global.json")
    source_dirs = [RAW / "Native" / PROVIDERS[provider]]
    if provider in ("mysql", "mariadb"):
        source_dirs.append(RAW / "Native/MySqlFamily")
    for source_dir in source_dirs:
        for source in source_dir.glob("*.cs"):
            shutil.copyfile(source, app / source.name)
    if provider == "sqlite":
        lib = directory / "library"
        lib.mkdir()
        shutil.copyfile(RAW / "Generator/Library/Queries.cs", lib / "Queries.cs")
        write_project(lib, "RawLibrary", version, executable=False)
    write_project(app, "RawArchive", version, executable=True, library=provider == "sqlite")
    return app


def staged():
    required = ["NW_FEED", "NW_DEPENDENCY_FEED", "NW_CONSUMER_FEED", "NW_CONSUMER_MANIFEST"]
    missing = [name for name in required if not os.environ.get(name)]
    if missing:
        raise ValueError("The ORM-PACKAGE worker must stage a candidate and set " + ", ".join(missing))
    feeds = {role: Path(os.environ[key]).absolute() for role, key in zip(("target", "dependency", "consumer"), required)}
    manifest = read_json(os.environ["NW_CONSUMER_MANIFEST"])
    target = manifest["target"]
    if manifest.get("schema_version") != 1 or manifest.get("role") != "consumer-fixtures" or target["id"] != PACKAGE:
        raise ValueError("Expected the staged consumer manifest for Korda.Orm")
    catalog = load_catalog()
    module = target["module"]
    if catalog.packages.get(module) != PACKAGE:
        raise ValueError("ORM-PACKAGE must register the Korda.Orm package manifest before archive verification")
    cohort = Cohort(ROOT, catalog, module, target["version"], fixtures=False)
    if set(cohort.nodes) != {PACKAGE}:
        raise ValueError("The public Korda.Orm archive must contain all internal product components")
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    fingerprints = inputs(head)
    records = manifest["packages"]
    paths = validate_feeds(cohort, records, feeds, fingerprints, head)
    return cohort, feeds, paths, records, fingerprints, head


def check(provider):
    cohort, feeds, paths, records, fingerprints, head = staged()
    with tempfile.TemporaryDirectory(prefix="korda-raw-archive-") as temp:
        directory = Path(temp).resolve()
        cache, receipts = directory / "packages", directory / "receipts"
        cache.mkdir()
        receipts.mkdir()
        app = prepare(directory, provider, cohort.number)
        restore_config(directory / "NuGet.Config", cohort, feeds, cache)
        env = os.environ | observe_publish(directory) | {
            "NUGET_PACKAGES": str(cache), "RestoreConfigFile": str(directory / "NuGet.Config"),
            "DisableImplicitLibraryPacksFolder": "true", "DisableImplicitNuGetFallbackFolder": "true",
        }
        for mode in ("default", "off"):
            for argv in commands(mode):
                if argv[:2] == ["dotnet", "msbuild"]:
                    value = subprocess.check_output(argv, cwd=app, env=env, text=True).strip()
                    expected = "Auto" if mode == "default" else "Off"
                    if value != expected:
                        raise ValueError(f"The archive evaluated KordaOrmPrecompileMode as {value!r}, expected {expected}")
                    continue
                subprocess.run(argv, cwd=app, env=env, check=True)
                if argv[:2] in (["dotnet", "build"], ["dotnet", "publish"]):
                    kind = argv[1]
                    name = f"raw-{provider}-{mode}-{kind}"
                    cohort.contexts.append(dict(id=name, kind="application", owned_roots=[PACKAGE], external_roots=[]))
                    shutil.copyfile(app / "obj/project.assets.json", receipts / (name + ".json"))
        by_id = {record["id"]: record for record in records}
        verify_restores(receipts, cohort, paths, cache, feeds, by_id, {})
        native = [ctx for ctx in cohort.contexts if ctx["id"].endswith("-publish")]
        verify_publishes(Path(env["NW_PUBLISH_TRACES"]), receipts, native, by_id, cache)
        validate_feeds(cohort, records, feeds, fingerprints, head)
        print(f"{PACKAGE} {cohort.number} {by_id[PACKAGE]['upload_archive_sha256']} {head} {provider}: default and Off passed")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--provider", choices=PROVIDERS, required=True)
    parser.add_argument("--list", action="store_true")
    args = parser.parse_args()
    if args.list:
        print(f"Source: Native/{PROVIDERS[args.provider]}/*.cs; staged package: {PACKAGE}")
        for mode in ("default", "off"):
            for argv in commands(mode):
                print(shlex.join(argv))
    else:
        try:
            check(args.provider)
        except (ValueError, KeyError, OSError) as error:
            parser.exit(1, str(error) + "\n")


if __name__ == "__main__":
    main()
