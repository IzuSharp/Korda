"""Check renderer and no-type file ownership against the pinned Design appendices."""
from collections import defaultdict
from hashlib import sha256
from pathlib import Path
import json


def verify_file_families(catalog):
    # Korda-Design 524bf3d7, precompile-coverage.md appendices D, E.1 and E.2.
    # Hash each reviewed filename plus its sorted family IDs, one record per line.
    expected = {
        "renderer": (173, "b171686910fe86731031f02c1978847d8f1886c94f727fe545234a2cb4010461"),
        "jooq": (74, "dd50d920bec27d24f26349ddf244d0435b82abdd7aab4202bfbabe64a560c671"),
        "impl": (124, "d18f244abd2e4d4c82a56fce65bf7f2fa9d306b9596175fdd5338d321c334c2b"),
    }
    assigned = {section: defaultdict(set) for section in expected}
    qom = set()
    for family in sorted((catalog / "operations").glob("*.json")):
        for row in json.loads(family.read_bytes())["SourceEntries"]:
            file = Path(row["File"])
            if row["Kind"] == "qom":
                qom.add(row["Symbol"].rsplit(".", 1)[-1])
            elif row["Kind"] in {"renderer-candidate", "no-type-file"}:
                section = "renderer" if row["Kind"] == "renderer-candidate" else file.parent.name
                if row["Kind"] == "no-type-file":
                    disposition = "non-language" if row["Id"] == "no-type.public.package-info" else "source-unavailable"
                    if row["Symbol"] is not None or row["Disposition"] != disposition:
                        raise ValueError(f"Unexpected type declaration or disposition in {file}.")
                assigned[section][file.stem].update([family.stem, *row["RelatedFamilies"]])
    for name in qom:
        assigned["renderer"].pop(name, None)
    for section, names in assigned.items():
        contents = "".join(f"{name}|{','.join(sorted(names[name]))}\n" for name in sorted(names))
        if (len(names), sha256(contents.encode()).hexdigest()) != expected[section]:
            raise ValueError(f"The reviewed filenames or family assignments differ in the {section} index.")
