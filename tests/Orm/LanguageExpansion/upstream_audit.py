"""Cross-check maintained declarations against a local checkout of the pinned open jOOQ source."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys

from source_catalog import FAMILIES, PIN, ROOT


def check(checkout):
    actual = subprocess.check_output(["git", "-C", checkout, "rev-parse", "HEAD"], text=True).strip()
    if actual != PIN:
        raise ValueError(f"The source audit requires jOOQ at {PIN}.")
    upstream = Path("jOOQ/src/main/java/org/jooq")
    subprocess.run(["git", "-C", checkout, "diff", "--quiet", "HEAD", "--", upstream], check=True)
    untracked = subprocess.check_output(["git", "-C", checkout, "ls-files", "--others", "--exclude-standard", "--", upstream])
    if untracked:
        raise ValueError("The audited Java source contains untracked files.")
    stdout = subprocess.check_output(["java", "-Xmx1200m", Path(__file__).with_name("SourceInventory.java"), checkout], text=True)
    signatures = defaultdict(set)
    qom = set()
    renderers = set()
    classes = set()
    qom_types = {}
    public_types = {}
    annotations = defaultdict(list)
    for line in stdout.splitlines():
        kind, filename, *fields = line.split("\t")
        if kind == "qom-type":
            owner, visibility, parameters, bases = fields
            qom_types[owner] = (visibility, parameters.split("|") if parameters else [], bases.split("|") if bases else [])
        elif kind == "public-type":
            owner, declaration, parameters, bases, constants = fields
            public_types[owner] = [declaration, *[item.split("|") if item else [] for item in (parameters, bases, constants)]]
        elif kind == "annotation-member":
            annotations[fields[0]].append(fields[2])
        elif kind in {"method", "qom-method"}:
            owner, name, signature = fields
            digest = sha256(signature.encode()).hexdigest()[:24]
            signatures[owner].add((f"{owner}.{name}.{digest}", signature))
        elif kind == "qom":
            qom.add("qom." + fields[0])
        elif kind == "renderer":
            renderers.add(("renderer." + fields[0], filename))
        elif kind == "class":
            classes.add(filename)
    by_owner = defaultdict(set)
    recorded_qom = set()
    recorded_renderers = set()
    recorded_empty = set()
    boundaries = []
    recorded_types = {}
    recorded_qom_types = {}
    for family in FAMILIES:
        data = json.loads((ROOT / "operations" / f"{family}.json").read_text())
        for row in data["Signatures"]:
            by_owner[row["DeclaringType"]].add((row["Id"], row["Signature"]))
        for row in data["SourceEntries"]:
            if row["Kind"] == "public-type":
                recorded_types[row["Symbol"]] = [row[k] for k in ("DeclarationKind","TypeParameters","SuperTypes","EnumConstants","AnnotationMembers")]
            elif row["Kind"] in {"qom", "qom-helper"}:
                recorded_qom_types[row["Symbol"]] = ("public" if row["Kind"] == "qom" else "internal", row["TypeParameters"], row["SuperTypes"])
                if row["Kind"] == "qom":
                    recorded_qom.add(row["Id"])
            elif row["Kind"] == "documented-boundary":
                boundaries.append(row)
            elif row["Kind"] == "renderer-candidate":
                recorded_renderers.add((row["Id"], row["File"]))
            elif row["Kind"] == "no-type-file":
                recorded_empty.add(row["File"])
    for owner, rows in signatures.items():
        if rows != by_owner.get(owner):
            raise ValueError(f"Declared signature mismatch for {owner}.")
    if set(by_owner) != set(signatures):
        raise ValueError("Extra or missing pinned declaring owner.")
    for owner, declaration in public_types.items():
        declaration.append(sorted(annotations[owner]))
    if public_types != recorded_types or qom_types != recorded_qom_types:
        raise ValueError("Public type or QOM inheritance/operand metadata differs from the Java AST.")
    paths = {p.relative_to(checkout).as_posix() for directory in (upstream, upstream / "impl")
             for p in (checkout / directory).glob("*.java")}
    if recorded_qom != qom or recorded_renderers != renderers or recorded_empty != paths - classes:
        raise ValueError("The QOM, renderer or no-type source classification differs from the Java AST.")
    for row in boundaries:
        path = row["File"]
        if path not in paths:
            raise ValueError(f"Missing pinned evidence file for {row['Id']}.")
        if row["Disposition"] == "source-unavailable":
            if row["Id"].startswith("boundary.transform."):
                text = (checkout / path).read_text()
                method = row["Symbol"].rsplit(".", 1)[-1]
                if method + "(" not in text or "configuration.requireCommercial(" not in text:
                    raise ValueError(f"Missing commercial transform evidence for {method}.")
            elif path not in recorded_empty:
                raise ValueError(f"Expected a placeholder without a type for {row['Id']}.")
        if row["Id"] == "boundary.unpivot" and "TODO UNPIVOT" not in (checkout / path).read_text():
            raise ValueError("The pinned UNPIVOT absence evidence has changed.")
    print(f"javac verified {sum(map(len, by_owner.values()))} complete signatures, {len(public_types)} top-level public declarations, {len(qom)} public QOM interfaces, "
          f"{len(set(p for _, p in renderers))} renderer files and {len(recorded_empty)} no-type files.")


if __name__ == "__main__":
    check(Path(sys.argv[1]).resolve())
