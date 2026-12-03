"""Build the SQL/JSON policy sites against one explicitly selected MySQL or MariaDB profile."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET

from document_path_policies import AVAILABLE, PATHS, POLICIES, RECEIVERS, write


def prepare(directory, fixture, catalog, family):
    directory.mkdir(parents=True)
    for name in ("NuGet.Config", "Consumer.csproj"):
        shutil.copyfile(fixture / name, directory / name)
    name = {"MySql": "mysql-8.4", "MariaDb": "mariadb-11.8"}[family]
    domain = json.loads((catalog / (name + ".json")).read_bytes())["ProfileDomain"]
    profile = {
        "name": family, "family": family, "minimumVersion": domain["MinimumVersion"],
        "maximumExclusive": domain["MaximumExclusive"], "placeholders": domain["Placeholders"],
        "settings": {**domain["RequiredSettings"], "lower_case_table_names": "0"},
    }
    (directory / "korda-orm.profiles.json").write_text(json.dumps(
        {"formatVersion": 1, "defaultProfiles": [family], "profiles": [profile]}))


def build(directory, mode):
    return subprocess.run(["dotnet", "build", "Consumer.csproj", "-c", "Release", "-m:1",
                           "-p:KordaOrmPrecompileMode=" + mode], cwd=directory,
                          env=dict(os.environ, NUGET_PACKAGES=str((directory.parent / "packages").resolve())),
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)


def verify(directory):
    write(directory)
    # A computed path is not the raw selector read from the declared table.
    column = directory / "CompiledColumnPath.cs"
    source = directory / "ComputedColumnPath.cs"
    source.write_text(column.read_text().split("    internal static string? WithDocument", 1)[0].replace(
        "CompiledColumnPath", "ComputedColumnPath").replace('t.Column("selector", SqlTypes.Text)',
        'Sql.Upper(t.Column("selector", SqlTypes.Text))') + "}\n")
    line = next(i for i, text in enumerate(source.read_text().splitlines(), 1) if "return Sql.Select(" in text)
    diagnostic = re.compile(r"(\w+\.cs)\((\d+),\d+,\d+,\d+\): error (ORMPC\d+): (.*?) \[")
    for mode in ("Auto", "Require"):
        result = build(directory, mode)
        (directory / (mode + ".log")).write_text(result.stdout)
        assert result.returncode != 0 and "error CS" not in result.stdout, result.stdout
        assert set(diagnostic.findall(result.stdout)) == {
            (source.name, str(line), "ORMPC009", "JSON_TABLE requires a fixed path at preparation.")
        }, result.stdout
        assert not list((directory / "obj").rglob("KordaOrm/current.json"))
        print(directory.name, mode, "computed path rejected at its original location")
    source.unlink()
    for mode in ("Auto", "Require"):
        result = build(directory, mode)
        (directory / ("Accepted-" + mode + ".log")).write_text(result.stdout)
        assert result.returncode == 0, result.stdout
    # Every local candidate has the same fixture version. A developer's existing
    # cache can otherwise supply another archive with different path support.
    config = ET.parse(directory / "NuGet.Config")
    source = config.find("./packageSources/add[@key='candidate']")
    assert source is not None
    feed = Path(source.attrib["value"]).resolve()
    archive, = feed.glob("*.nupkg")
    restored, = (directory.parent / "packages/korda.orm").glob("*/*.nupkg")
    assert Path(json.loads((restored.parent / ".nupkg.metadata").read_bytes())["source"]).resolve() == feed
    assert hashlib.sha256(archive.read_bytes()).digest() == hashlib.sha256(restored.read_bytes()).digest()
    pointer, = (directory / "obj").rglob("KordaOrm/current.json")
    manifest = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"] / "manifest.json"
    data = json.loads(manifest.read_bytes())
    accepted = [s for s in data["sites"] if s["source"]["logicalPath"] == "CompiledPathPolicies.cs" and s["classification"] == "Compiled"]
    assert len(accepted) == sum(s["classification"] == "RuntimeExplicit" and s["source"]["logicalPath"] == "OriginalPathPolicies.cs" for s in data["sites"]) == len(AVAILABLE) * len(RECEIVERS) * len(POLICIES)
    assert all(len(s["templates"]) == len(s["candidates"]) == 1 and
               s["candidates"][0]["rejectionReason"] is None for s in accepted)
    stored = [s for s in data["sites"] if s["source"]["logicalPath"] == "CompiledColumnPath.cs"]
    assert len(stored) == 3 and all(s["classification"] == "Compiled" and len(s["templates"]) == 1 for s in stored)
    print(directory.name, "Require", len(accepted), "policy templates and three stored selector/document pairs")



if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path, help="Directory with the exact package Consumer.csproj and NuGet.Config")
    parser.add_argument("profiles", type=Path, help="Installed catalog/profiles directory")
    parser.add_argument("output", type=Path, help="A fresh directory for the selected-profile builds")
    options = parser.parse_args()
    for target in ("MySql", "MariaDb"):
        project = options.output / target
        prepare(project, options.fixture, options.profiles, target)
        verify(project)
