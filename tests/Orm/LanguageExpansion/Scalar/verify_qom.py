"""Reconcile the scalar model role vectors against the pinned Java declarations."""
import argparse
import json
from pathlib import Path
import re
import subprocess


PIN = "3c58109e7ab69772de75e640852935ee7e284177"


def verify(checkout):
    current = subprocess.check_output(["git", "-C", str(checkout), "rev-parse", "HEAD"], text=True).strip()
    if current != PIN:
        raise ValueError("Scalar QOM audit requires the pinned jOOQ revision")
    base = checkout / "jOOQ/src/main/java/org/jooq"
    qom = (base / "impl/QOM.java").read_text()
    ranges = list(re.finditer(r"\binterface\s+(\w+)\b", qom))
    classes = {m[1]: qom[m.start():ranges[i + 1].start() if i + 1 < len(ranges) else len(qom)] for i, m in enumerate(ranges)}
    roles = json.loads(Path(__file__).with_name("qom_roles.json").read_text())
    methods = 0
    for family, models in roles.items():
        ledger = json.loads((Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations" / (family + ".json")).read_text())
        lookup = {(r["DeclaringType"].rsplit(".", 1)[-1], r["Id"].split(".")[-2][1:], not r["Signature"].endswith("()"))
                  for r in ledger["Signatures"] if ".QOM." in r["DeclaringType"] and r["Disposition"] != "source-unavailable"}
        expected = set()
        for owner, properties in models.items():
            for role, (ordinal, optional, kind) in properties.items():
                declarations = [line for line in classes[owner].splitlines() if re.search(r"\$" + role + r"\(", line)]
                if not declarations:
                    raise ValueError(f"Missing source model {owner}.{role}")
                for line in declarations:
                    getter = ("$" + role + "()") in line
                    marker = re.search(r"\$arg(\d+)\(", line)
                    if owner == "Extract":
                        # Extract declares its two getters directly and uses immutable field/datePart members.
                        if ordinal != {"field": 0, "datePart": 1}[role] or not getter:
                            raise ValueError("Incorrect directly implemented Extract property")
                        implementation = (base / "impl/Extract.java").read_text()
                        if not re.search(r"\$" + role + r"\(\)\s*\{\s*return " + role + ";", implementation):
                            raise ValueError("QOM.Extract accessor no longer returns the declared property")
                    elif marker is None or int(marker[1]) - 1 != ordinal:
                        raise ValueError(f"Wrong source ordinal for {owner}.{role}")
                    if getter and optional != ("@Nullable" in line):
                        raise ValueError(f"Wrong optionality for {owner}.{role}")
                    if getter and (kind == "list") != ("UnmodifiableList" in line):
                        raise ValueError(f"Wrong collection shape for {owner}.{role}")
                    expected.add((owner, role, not getter))
                    methods += 1
        if lookup != expected:
            raise ValueError(f"{family} source fixture and pinned methods diverge: {lookup ^ expected}")
    if methods != 290:
        raise ValueError(f"Expected 290 visible scalar QOM methods, found {methods}")
    print(f"Verified {methods} direct scalar QOM getter/replacement declarations at {PIN}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("checkout", type=Path)
    verify(parser.parse_args().checkout)
