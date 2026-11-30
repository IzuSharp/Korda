#!/usr/bin/env python3
"""Check the Foundation assembly directions, real restore closures and public cohort."""

from graphlib import TopologicalSorter
import json
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "src/Orm"
sys.path.insert(0, str(ROOT / "eng/ci"))
from catalog import load_catalog


DIALECTS = ["PostgreSql", "Sqlite", "MySql", "MariaDb"]
DRIVERS = DIALECTS[:3]
PURE = {"Contracts", "Types", "Language", "Rendering", "AdvancedTypes", "Nested", "SchemaModel"}
PURE.update("Dialects." + family for family in DIALECTS)
REFERENCES = {
    "Contracts": set(),
    "Types": {"Contracts"},
    "Language": {"Contracts", "Types"},
    "Rendering": {"Contracts", "Types", "Language"},
    "AdvancedTypes": {"Contracts", "Types", "Language"},
    "Nested": {"Contracts", "Types", "Language", "AdvancedTypes"},
    "SchemaModel": {"Contracts", "Types"},
    "Execution": {"Contracts", "Types", "Language", "Rendering", "SchemaModel"},
    "Parser": {"Language", "Rendering", "SchemaModel"},
    "Generators": set(),
    "Compiler": PURE,
    "Precompile.Build": set(),
    "SchemaTool": {"SchemaModel", "Execution", *DRIVERS},
}
for family in DIALECTS:
    REFERENCES["Dialects." + family] = {"Contracts", "Types", "Language", "AdvancedTypes", "Nested"}
for family in DRIVERS:
    REFERENCES[family] = {"Execution", "SchemaModel", "AdvancedTypes", "Dialects." + family}
REFERENCES["MySql"].add("Dialects.MariaDb")

# SchemaTool is independently installed and bundles its private multi-provider tool closure.
# Build-only provider package dependencies enter through the package graph, never as CLR references.
PACKAGES = {
    "core": ("Korda.Orm", {"contracts", "types", "language", "render", "schema", "advanced-types", "nested",
                            "postgres-dialect", "sqlite-dialect", "mysql-dialect", "mariadb-dialect"}, set()),
    "execution": ("Korda.Orm.Execution", {"execution"}, {"core"}),
    "postgres": ("Korda.Orm.PostgreSql", {"postgres-driver"}, {"execution", "generator", "precompile"}),
    "sqlite": ("Korda.Orm.Sqlite", {"sqlite-driver"}, {"execution", "generator", "precompile"}),
    "mysql": ("Korda.Orm.MySql", {"mysql-driver"}, {"execution", "generator", "precompile"}),
    "generator": ("Korda.Orm.Generators", {"generator"}, set()),
    "schema-tool": ("Korda.Orm.Schema", {"schema-tool"}, set()),
    "precompile": ("Korda.Orm.Precompile", {"compiler", "precompile-build"}, set()),
}
DRIVER_PACKAGES = {"PostgreSql": "Npgsql", "Sqlite": "Microsoft.Data.Sqlite", "MySql": "MySqlConnector"}


def equal(label, actual, expected):
    if actual != expected:
        raise ValueError(f"{label}: expected {expected}, got {actual}")


def check_registry(projects):
    graph = load_catalog()
    graph.add_project_references((p.relative_to(ROOT).as_posix(), p.read_bytes()) for p in projects.values())
    package_modules = {key for key in graph.modules if key.startswith("orm-package-")}
    equal("FND-28 package modules", package_modules, {"orm-package-" + key for key in PACKAGES})
    for key, (identity, components, owned) in PACKAGES.items():
        module = "orm-package-" + key
        spec = graph.modules[module]
        equal(identity + " manifest owner", graph.owner("packaging/orm/" + identity + ".json"), (module, "sources"))
        equal(identity + " bundled modules", set(spec["includes"]), {"orm-" + name for name in components})
        edges = {name for name in spec.get("depends", []) if name.startswith("orm-package-")}
        equal(identity + " owned dependencies", edges, {"orm-package-" + name for name in owned})
        if "package" in spec:
            equal(module + " public identity", spec["package"], identity)
    leaves = {"execution-core", "batch", "multiresult", "rawsql"}
    equal("FND-28 Execution includes", set(graph.modules["orm-execution"]["includes"]), {"orm-" + s for s in leaves})
    allowed_leaves = {"execution-core": set(), "batch": {"execution-core"},
                      "multiresult": {"execution-core", "batch"}, "rawsql": {"execution-core", "multiresult"}}
    for leaf, direct in allowed_leaves.items():
        name = "orm-" + leaf
        peers = set(graph.modules[name].get("depends", [])) & {"orm-" + s for s in leaves | {"execution"}}
        equal(name + " direct sibling dependencies", peers, {"orm-" + s for s in direct})


def check_projects(projects):
    solution = {p.get("Path") for p in ET.parse(ROOT / "Korda.slnx").iter("Project")}
    actual = {}
    for name, project in projects.items():
        if project.relative_to(ROOT).as_posix() not in solution:
            raise ValueError(f"FND-10: {project} missing from solution")
        xml = ET.parse(project)
        # Reject even an out-of-tree or legacy reference with the expected basename.
        edges = {(project.parent / item.get("Include")).resolve() for item in xml.iter("ProjectReference")}
        expected = {projects[dep] for dep in REFERENCES[name]}
        equal(name + " direct project references", edges, expected)
        actual[name] = REFERENCES[name]
        raw_references = {item.get("Include") for item in xml.iter("Reference")}
        if name == "Compiler":
            equal("Compiler private Roslyn", raw_references, {"Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp"})
        elif name == "Precompile.Build":
            equal("Task host interfaces", raw_references, {"Microsoft.Build.Framework", "Microsoft.Build.Utilities.Core"})
            equal("Task MSBuild private copies", {r.get("Private") for r in xml.iter("Reference")}, {"false"})
        elif name in PURE or name in {"Execution", *DRIVERS}:
            equal(name + " loose assemblies", raw_references, set())
    tuple(TopologicalSorter(actual).static_order())
    friends = set(re.findall(r'InternalsVisibleTo\("([^"]+)"\)',
                             (SOURCE / "Contracts/AssemblyInfo.cs").read_text()))
    expected_friends = (PURE - {"Contracts"}) | {"Execution", "Parser", "Compiler", "Contracts.Tests", *DRIVERS}
    expected_friends.update({"Types.Tests", "Query.Tests", "Expressions.Tests", "Dml.Tests", "Relational.Tests", "LanguageExpansion.Tests"})
    expected_friends.update({"AdvancedTypes.Tests", "Nested.Tests", "Rendering.Tests"})
    expected_friends.update(project + ".Tests" for project in PURE if project.startswith("Dialects."))
    equal("Foundation friends", friends, {"Korda.Orm." + friend for friend in expected_friends})


def check_host_entrypoints(projects):
    # A component checkout builds the real declarations. The shipping host needs its real entry point.
    with tempfile.TemporaryDirectory() as directory:
        probe = Path(directory)
        shutil.copy(ROOT / "Directory.Build.props", probe)
        shutil.copy(ROOT / "global.json", probe)
        for name in ("Compiler", "SchemaTool"):
            project = probe / projects[name].name
            shutil.copy(projects[name], project)
            command = ["dotnet", "msbuild", str(project), "-nologo", "-getProperty:OutputType"]
            equal(name + " declarations", subprocess.check_output(command, cwd=probe, text=True).strip(), "Library")
            entry = probe / "Program.cs"
            entry.write_text("return 0;")
            equal(name + " executable", subprocess.check_output(command, cwd=probe, text=True).strip(), "Exe")
            entry.unlink()


def check_restored_assets(projects):
    # These roots cover all projects, including the isolated analyzer, protocol task and optional Parser seam.
    for name in ["SchemaTool", "Parser", "Generators", "Compiler", "Precompile.Build"]:
        subprocess.run(["dotnet", "restore", str(projects[name]), "--locked-mode", "--verbosity", "quiet"],
                       cwd=ROOT, check=True)
    sdk_path = subprocess.check_output(
        ["dotnet", "msbuild", str(projects["Compiler"]), "-nologo", "-getProperty:MSBuildToolsPath"],
        cwd=ROOT, text=True).strip()
    version = subprocess.check_output(["dotnet", str(Path(sdk_path) / "Roslyn/bincore/csc.dll"), "-version"],
                                      cwd=ROOT, text=True).strip().split()[0]
    equal("Compiler private Roslyn build", version, "5.12.0-1.26529.118")
    for name in PURE | {"Parser", "Execution", *DRIVERS}:
        assets = json.loads((projects[name].parent / "obj/project.assets.json").read_bytes())
        runtime = {id_version.split("/")[0] for id_version, spec in assets["targets"]["net11.0"].items()
                   if spec["type"] == "package" and (spec.get("runtime") or spec.get("native"))}
        if name in PURE or name == "Parser":
            equal(name + " external runtime closure", runtime, set())
        elif name == "Execution":
            equal("FND-08 Execution runtime", runtime, {"Dapper.AOT"})
            dapper = assets["targets"]["net11.0"]["Dapper.AOT/1.1.0"]
            equal("Execution Dapper assets", set(dapper) - {"type"}, {"compile", "runtime"})
        else:
            equal(name + " resolved driver", runtime & set(DRIVER_PACKAGES.values()), {DRIVER_PACKAGES[name]})
            forbidden = ("Microsoft.CodeAnalysis", "Microsoft.EntityFrameworkCore", "Microsoft.Build", "Korda.Orm.Compiler",
                         "Korda.Orm.Precompile", "Korda.Orm.Generators", "Korda.Database")
            for id_version in assets["targets"]["net11.0"]:
                if id_version.startswith(forbidden):
                    raise ValueError(f"FND-21: {name} acquired tool or legacy assembly {id_version}")


def main():
    projects = {p.stem.removeprefix("Korda.Orm."): p for p in SOURCE.rglob("*.csproj")}
    equal("FND-10 known project set", projects.keys(), REFERENCES.keys())
    check_projects(projects)
    check_registry(projects)
    subprocess.run([sys.executable, str(Path(__file__).with_name("routing_checks.py"))], check=True)
    check_host_entrypoints(projects)
    check_restored_assets(projects)
    print("FND-08/10/21/28 passed: assembly, locked-restore and package dependency boundaries")


if __name__ == "__main__":
    main()
