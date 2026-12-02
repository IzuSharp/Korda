"""Stage the source-bound inner joins in the already installed SQLite consumer."""
from pathlib import Path
import json
import shutil
import subprocess
import sys


def prepare(app, root):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    cases = root / "qualified-join-sources"
    subprocess.run([sys.executable, corpus / "qualified_join_sources.py", cases, "Sqlite"], check=True)
    shutil.copyfile(cases / "QualifiedJoinInner.cs", app / "QualifiedJoinInner.cs")
    shutil.copyfile(corpus / "QualifiedJoinConsumer.cs.txt", app / "QualifiedJoinConsumer.cs")
    shutil.copyfile(corpus / "JoinCaptureOrder.cs.txt", app / "JoinCaptureOrder.cs")
    return sum(r["group"] == "QualifiedJoinInner" for r in json.loads((cases / "qualified-joins.json").read_bytes()))


def check_manifest(manifest, expected):
    sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "QualifiedJoinInner.cs"]
    classifications = [s["classification"] for s in sites]
    assert classifications.count("Compiled") == classifications.count("RuntimeExplicit") == expected
