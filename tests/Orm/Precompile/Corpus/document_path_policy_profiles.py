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
    expected = {receiver + policy + path: path for receiver in RECEIVERS
                for policy in POLICIES for path in PATHS if path not in AVAILABLE}
    write(directory)
    rejected = {}
    for num, line in enumerate((directory / "CompiledPathPolicies.cs").read_text().splitlines(), 1):
        method = re.search(r"internal static string\? (\w+)\(", line)
        if method and method[1] in expected:
            rejected[num] = expected[method[1]]
    assert len(rejected) == len(expected)
    diagnostic = re.compile(r"CompiledPathPolicies\.cs\((\d+),\d+,\d+,\d+\): error (ORMPC\d+): (.*?) \[")
    for mode in ("Auto", "Require"):
        result = build(directory, mode)
        (directory / (mode + ".log")).write_text(result.stdout)
        assert result.returncode != 0 and "error CS" not in result.stdout, result.stdout
        errors = {int(row): (code, message) for row, code, message in diagnostic.findall(result.stdout)}
        assert set(rejected) == set(errors), errors
        for row, path in rejected.items():
            message = ("JSON_TABLE requires a fixed path at preparation." if path == "Runtime" else
                       "An array wildcard, range or unverified path may select a sequence.")
            assert errors[row] == ("ORMPC009", message), (row, path, errors[row])
        assert not list((directory / "obj").rglob("KordaOrm/current.json"))
        print(directory.name, mode, len(errors), "original source diagnostics")
    write(directory, AVAILABLE)
    result = build(directory, "Require")
    (directory / "Accepted.log").write_text(result.stdout)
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
    accepted = [s for s in data["sites"] if s["classification"] == "Compiled"]
    assert len(accepted) == sum(s["classification"] == "RuntimeExplicit" for s in data["sites"]) == len(AVAILABLE) * len(RECEIVERS) * len(POLICIES)
    assert all(len(s["templates"]) == len(s["candidates"]) == 1 and
               s["candidates"][0]["rejectionReason"] is None for s in accepted)
    print(directory.name, "Require", len(accepted), "selected templates")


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
