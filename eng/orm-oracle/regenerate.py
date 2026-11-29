"""Render one independently constructed jOOQ fixture and write a review diff to scratch."""

import argparse
import difflib
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import urllib.request
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
CASES = ROOT / "tests/Orm/Conformance/cases"
CENTRAL = "https://repo.maven.apache.org/maven2/"
SOURCE = "3c58109e7ab69772de75e640852935ee7e284177"
PROFILES = ("postgres-18", "sqlite-3.45", "mysql-8.4", "mariadb-11.8")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def dependencies(cache):
    lock = json.loads((HERE / "dependencies.lock.json").read_text())
    ns = "{http://maven.apache.org/POM/4.0.0}"
    declared = {":".join(d.findtext(ns + field) for field in ("groupId", "artifactId", "version"))
                for d in ET.parse(HERE / "pom.xml").findall(f"{ns}dependencies/{ns}dependency")}
    entries = lock["artifacts"]
    if lock["schemaVersion"] != 1 or len(entries) != len(declared) or {e["coordinates"] for e in entries} != declared:
        raise ValueError("Maven and oracle lock dependency sets differ")
    paths = []
    for entry in entries:
        group, artifact, version = entry["coordinates"].split(":")
        if not all(re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]*", part) for part in (group, artifact, version)):
            raise ValueError("Invalid locked coordinates")
        filename = f"{artifact}-{version}.jar"
        url = f"{CENTRAL}{group.replace('.', '/')}/{artifact}/{version}/{filename}"
        if entry["url"] != url or not re.fullmatch(r"[a-f0-9]{64}", entry["sha256"]):
            raise ValueError(f"Invalid lock entry for {artifact}")
        path = cache / filename
        if not path.exists():
            with tempfile.NamedTemporaryFile(dir=cache, delete=False) as temp:
                staged = Path(temp.name)
            try:
                with urllib.request.urlopen(url, timeout=45) as response, staged.open("wb") as target:
                    if response.geturl() != url:
                        raise ValueError("Dependency download redirected away from its locked URL")
                    while chunk := response.read(1024 * 1024):
                        target.write(chunk)
                if digest(staged) != entry["sha256"]:
                    raise ValueError(f"Dependency checksum mismatch: {filename}")
                staged.replace(path)
            finally:
                staged.unlink(missing_ok=True)
        if digest(path) != entry["sha256"]:
            raise ValueError(f"Dependency checksum mismatch: {filename}")
        paths.append(path)
    return paths


def compile_runner(jars, classes):
    sources = sorted((HERE / "src/main/java").rglob("*.java"))
    subprocess.run(["javac", "--release", "21", "-proc:none", "-encoding", "UTF-8", "-classpath",
                    os.pathsep.join(map(str, jars)), "-d", str(classes), *map(str, sources)], check=True)
    return os.pathsep.join(map(str, [classes, *jars]))


def fixture(identifier, profile):
    matches = []
    for path in CASES.rglob("*.json"):
        data = json.loads(path.read_text())
        if data["id"] == identifier:
            matches.append(data)
    if len(matches) != 1:
        raise ValueError(f"Expected one maintained case for {identifier}, found {len(matches)}")
    case = matches[0]
    if case["upstream"]["commit"] != SOURCE or profile not in case["profiles"]:
        raise ValueError("Case source or profile differs from requested oracle cell")
    return case


def write_file(path, data):
    # Replace a complete receipt without following an old file symlink or leaving partial output.
    with tempfile.NamedTemporaryFile(dir=path.parent, mode="w", encoding="utf-8", delete=False) as stream:
        staged = Path(stream.name)
        try:
            stream.write(data)
        except BaseException:
            staged.unlink(missing_ok=True)
            raise
    try:
        staged.replace(path)
    finally:
        staged.unlink(missing_ok=True)


def output_json(value):
    return json.dumps(value, indent=2, ensure_ascii=False, sort_keys=True) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", required=True)
    parser.add_argument("--profile", choices=PROFILES, required=True)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    case = fixture(args.case, args.profile)
    output = args.output.resolve()
    if output.is_relative_to(ROOT):
        raise ValueError("Choose a scratch output outside the product checkout")
    cache = output / "dependencies"
    cache.mkdir(exist_ok=True, parents=True)
    if not cache.resolve().is_relative_to(output):
        raise ValueError("Dependency directory escapes the selected scratch output")
    jars = dependencies(cache)
    # A fresh class directory prevents stale classes in scratch from shadowing the locked jars.
    with tempfile.TemporaryDirectory(prefix="classes-", dir=output) as classes:
        classpath = compile_runner(jars, classes)
        process = subprocess.run(["java", "-Dorg.jooq.no-logo=true", "-Dorg.jooq.no-tips=true",
                                  "-cp", classpath, "korda.oracle.OracleMain", args.case,
                                  case["construction"], args.profile], check=True, stdout=subprocess.PIPE,
                                 text=True, encoding="utf-8")
    result = json.loads(process.stdout)
    if result["case"] != args.case or result["profile"] != args.profile or result["construction"] != case["construction"]:
        raise ValueError("Unexpected oracle response")
    cell = output / (args.case + "." + args.profile)
    if not cell.resolve().is_relative_to(output):
        raise ValueError("Case directory escapes the selected scratch output")
    cell.mkdir(exist_ok=True)
    write_file(cell / "jooq.json", output_json(result))
    maintained = {"sql": case["expectedSql"][args.profile], "bindings": case["parameters"]}
    rendered = {"sql": result.get("sql"), "bindings": result.get("bindings")}
    diff = "".join(difflib.unified_diff(output_json(maintained).splitlines(True),
                                        output_json(rendered).splitlines(True),
                                        fromfile="maintained-korda", tofile="pinned-jooq"))
    write_file(cell / "review.diff", diff)
    write_file(cell / "review.json", output_json({"expectedDiagnostic": case["expectedDiagnostic"],
                                                "difference": case["difference"],
                                                "oracleStatus": result["status"]}))
    print(f"{args.case} {args.profile}: {result['status']}; " +
          ("review differences in " + str(cell / "review.diff") if diff else "SQL and ordered bindings match"))


if __name__ == "__main__":
    main()
