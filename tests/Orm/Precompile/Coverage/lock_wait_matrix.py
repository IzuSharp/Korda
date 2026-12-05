"""Prepare and check an installed Korda.Orm SDK consumer for Q10 row-lock wait setters."""
import argparse
import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory

CORPUS = Path(__file__).resolve().parents[1] / "Corpus"
PROFILES = {"PostgreSql": "postgresql-18", "Sqlite": "sqlite-3.45", "MySql": "mysql-8.4", "MariaDb": "mariadb-11.8"}
OFF = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary lock-wait query with its compiled query.")]'
CASES = ("Explicit", "Immediate", "Replaced", "Bounded", "ReplacedBounded", "NamedShare")


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    source = (CORPUS / "LockWaitSetters.cs.txt").read_text()
    (directory / "Compiled.cs").write_text(source)
    (directory / "Original.cs").write_text(source.replace("internal static class LockWaitSetters", OFF + "\ninternal static class Ordinary"))
    (directory / "Program.cs").write_bytes((CORPUS / "LockWaitProgram.cs.txt").read_bytes())


def check(directory, profiles):
    manifest = json.loads((directory / "manifest.json").read_bytes())
    hashes = {entry["logicalPath"]: entry["sourceChecksum"] for entry in manifest["sourceCoverage"]}
    sites = {}
    with TemporaryDirectory() as temporary:
        generated = Path(temporary)
        write(generated)
        for name in ("Program.cs", "Original.cs", "Compiled.cs"):
            data = (directory / "consumer" / name).read_bytes()
            if data != (generated / name).read_bytes() or hashlib.sha256(data).hexdigest() != hashes[name]:
                raise ValueError(f"Staged {name} does not match the installed SDK manifest.")
            if name != "Program.cs":
                entries = sorted((s for s in manifest["sites"] if s["source"]["logicalPath"] == name), key=lambda s: s["source"]["startLine"])
                if len(entries) != len(CASES):
                    raise ValueError(f"Expected six independent lock-wait sites in {name}.")
                for case, entry in zip(CASES, entries):
                    line = entry["source"]["startLine"]
                    declaration = next(text for text in reversed(data.decode().splitlines()[:line]) if "static List<int>" in text)
                    if f" {case}(" not in declaration:
                        raise ValueError(f"Wrong source declaration for {case}.")
                    if name == "Original.cs":
                        if entry["classification"] != "RuntimeExplicit" or entry["templates"]:
                            raise ValueError(f"Rewritten ordinary control for {case}.")
                    else:
                        sites[case] = entry
    for family, file in PROFILES.items():
        provenance = "catalog:" + hashlib.sha256((profiles / (file + ".json")).read_bytes()).hexdigest()
        for case, entry in sites.items():
            rejection = None
            if family == "Sqlite":
                rejection = "lock.sqlite"
            elif case == "Bounded" and family != "MariaDb":
                rejection = "lock.wait.multiple-statements"
            elif case == "NamedShare" and family == "MariaDb":
                rejection = "lock.of"
            candidates = [c for c in entry["candidates"] if c["provenance"] == provenance]
            templates = {t["profileIdentity"] for t in entry["templates"]}
            if entry["classification"] != "Compiled" or not candidates or any(
                    c["rejectionReason"] != rejection or ((c["profileIdentity"] in templates) != (rejection is None)) for c in candidates):
                raise ValueError(f"Wrong installed {family} templates or refusal for {case}.")
        lines = (directory / (family + ".log")).read_text().splitlines()
        expected = {(mode, case, state) for mode in ("ordinary", "auto") for case in CASES
                    for state in (("released",) if family == "Sqlite" else ("held", "released"))}
        if family in ("PostgreSql", "MySql"):
            expected.update((mode, case, "shared") for mode in ("ordinary", "auto") for case in ("NamedShare", "Immediate"))
        observed = {tuple(line.split("\t")[1:4]): line.split("\t")[4] for line in lines if line.startswith("lock-wait\t")}
        if observed.keys() != expected or any(observed[mode, case, state] != observed["ordinary", case, state] for mode, case, state in expected):
            raise ValueError(f"Incomplete ordinary and Auto physical comparisons for {family}.")
        if not lines[-1].startswith(family + " ") or not lines[-1].endswith(" dynamic=False lock waits verified"):
            raise ValueError(f"Missing Native AOT completion for {family}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--write", type=Path)
    action.add_argument("--check", type=Path)
    parser.add_argument("--profiles", type=Path)
    args = parser.parse_args()
    if args.write:
        write(args.write)
    elif args.profiles is None:
        parser.error("--check requires the installed --profiles directory.")
    else:
        check(args.check, args.profiles)
