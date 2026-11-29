"""Local package fixtures for testing the CI runner before ORM products are available."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "eng/ci"))
sys.path.insert(0, str(ROOT / "src/Packaging.Linux"))

from packages import pack
from orm_package_archives import PROFILE_FILES, write_json
from orm_package_graph import read_json

CORE = "Korda.Orm"
EXEC = CORE + ".Execution"
GEN = CORE + ".Generators"
PRE = CORE + ".Precompile"
SCHEMA = CORE + ".Schema"
PG, LITE, MYSQL = [CORE + "." + n for n in ("PostgreSql", "Sqlite", "MySql")]
IDS = [CORE, EXEC, GEN, PRE, SCHEMA, PG, LITE, MYSQL]
NUMBER = "1.0.0-ci.1"
HEAD = "a" * 40
TREE = "b" * 40
REPO = "https://github.com/IzuSharp/Korda"


def module(name):
    part = {CORE: "core", GEN: "generator", PG: "postgres", SCHEMA: "schema-tool"}.get(
        name, name.split(".")[-1].lower()
    )
    return "orm-package-" + part


def pin(name):
    return dict(module=module(name), version="candidate")


def context(label, roots, kind="application"):
    return dict(id=label, kind=kind, owned_roots=sorted(roots), external_roots=[])


def manifests(root):
    directory = root / "packaging/orm"
    directory.mkdir(parents=True)
    modules = {}
    for name in IDS:
        real = [EXEC, GEN, PRE] if name in [PG, LITE, MYSQL] else [CORE] if name == EXEC else []
        test = [PG, LITE, MYSQL, GEN] if name in [SCHEMA, PRE] else [LITE] if name == GEN else []
        contexts = [context("app", [name])]
        if name == GEN:
            contexts = [context("app", [GEN, LITE])]
        if name in [PRE, SCHEMA]:
            contexts = [
                context(key, [provider])
                for key, provider in (("mysql", MYSQL), ("postgres", PG), ("sqlite", LITE))
            ]
            if name == SCHEMA:
                contexts.append(context("tool", [SCHEMA], "dotnet-tool"))
        document = dict(
            id=name,
            module=module(name),
            ownedDependencies={n: pin(n) for n in real},
            externalDependencies={},
            consumerDependencies={n: pin(n) for n in test},
            consumerExternalDependencies={},
            consumerContexts=contexts,
            description=f"CI fixture for {name}",
            readme="README.md",
        )
        write_json(directory / f"{name}.json", document)
        modules[module(name)] = dict(
            package=name,
            package_manifest=f"packaging/orm/{name}.json",
            pack=[sys.executable, str(Path(__file__).resolve()), "pack"],
            consume=[sys.executable, str(Path(__file__).with_name("consume.py"))],
        )
    (root / "README.md").write_text("ORM package runner fixture\n")
    return SimpleNamespace(packages={key: spec["package"] for key, spec in modules.items()}, modules=modules)


def plan():
    return dict(
        module_packages=list(map(module, IDS)),
        module_metadata_only=[],
        inputs={module(n): hashlib.sha256(n.encode()).hexdigest() for n in IDS},
    )


def pack_archive(root, env, *, commit=HEAD, override=None, extra_files=None):
    name, number = env["NW_PACKAGE"], env["NW_VERSION"]
    if name == SCHEMA and (root / "schema-tool.nupkg").exists():
        path = Path(env["NW_FEED"]) / f"{name}.{number}.nupkg"
        shutil.copyfile(root / "schema-tool.nupkg", path)
        return path
    document = read_json(root / f"packaging/orm/{name}.json")
    real = {
        dep: number if p["version"] == "candidate" else p["version"]
        for dep, p in document["ownedDependencies"].items()
    }
    deps = real | document["externalDependencies"] if override is None else override
    entries = {
        "korda/public.json": json.dumps({"inputs": env["NW_INPUTS"]}).encode(),
        "README.md": (root / "README.md").read_bytes(),
    }
    if name in [GEN, PRE]:
        tool = name.split(".")[-1]
        condition = "" if name == GEN else """ Condition="'$(KordaOrmPrecompileMode)' != 'Off'" """
        flag = "FIXTURE_MAPPING" if name == GEN else "FIXTURE_AUTO"
        entries[f"buildTransitive/{name}.targets"] = (
            f'<Project><ItemGroup><PackageFixtureTool Include="{tool}" /></ItemGroup>'
            f"<PropertyGroup{condition}><DefineConstants>$(DefineConstants);{flag}</DefineConstants></PropertyGroup>"
            "</Project>"
        ).encode()
        entries[f"buildTransitive/{name}.props"] = b"<Project/>"
        if name == PRE:
            for family, file in PROFILE_FILES.items():
                entries["tools/net11.0/any/catalog/profiles/" + file] = family.encode()
            if (root / "leak-host.dll").exists():
                leaked = (root / "leak-host.dll").read_bytes()
                entries["tools/net11.0/any/Korda.Orm.Compiler.dll"] = leaked
                # A separate source path prevents MSBuild from coalescing the
                # content-copy item with the private managed reference.
                entries["tools/copied-host.bin"] = leaked
                entries[f"buildTransitive/{name}.props"] = b"""<Project><ItemGroup>
  <Reference Include="Korda.Orm.Compiler">
    <HintPath>$(MSBuildThisFileDirectory)../tools/net11.0/any/Korda.Orm.Compiler.dll</HintPath>
    <Private>true</Private>
  </Reference>
  <None Include="$(MSBuildThisFileDirectory)../tools/copied-host.bin"
        Link="RenamedPayload.dll" CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
</ItemGroup></Project>"""
    elif name in [PG, LITE, MYSQL]:
        families = [name.split(".")[-1]]
        if name == MYSQL:
            families.append("MariaDb")
        rows = "".join(
            f'<KordaOrmProviderFamily Include="{family}" Family="{family}" ContractVersion="0.4.0" '
            f'ProfileCatalogHash="{hashlib.sha256(family.encode()).hexdigest()}"/>'
            for family in families
        )
        entries[f"buildTransitive/{name}.props"] = (
            f"<Project><ItemGroup>{rows}</ItemGroup></Project>".encode()
        )
    elif name == CORE and (root / "fixture.dll").exists():
        entries["lib/net11.0/PackageFixture.dll"] = (root / "fixture.dll").read_bytes()
    if extra_files:
        entries.update(extra_files)
    return pack(
        Path(env["NW_FEED"]),
        name,
        number,
        entries,
        deps,
        (REPO, commit),
        description=document["description"],
        readme="README.md",
    )


def run_command(root):
    def command(argv, env):
        subprocess.run(argv, cwd=root, env=os.environ | env, check=True)

    return command


if __name__ == "__main__":
    if sys.argv[1:] != ["pack"]:
        raise SystemExit("Expected pack")
    pack_archive(Path.cwd(), os.environ)
