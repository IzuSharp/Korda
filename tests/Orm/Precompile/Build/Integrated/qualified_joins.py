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
    predicates = root / "join-predicate-sources"
    subprocess.run([sys.executable, corpus / "join_predicate_sources.py", predicates, "Sqlite"], check=True)
    shutil.copyfile(predicates / "PredicateExtendPredicate.cs", app / "PredicateExtendPredicate.cs")
    return {
        "QualifiedJoinInner.cs": sum(r["group"] == "QualifiedJoinInner" for r in json.loads((cases / "qualified-joins.json").read_bytes())),
        "PredicateExtendPredicate.cs": sum(r["group"] == "PredicateExtendPredicate" for r in json.loads((predicates / "join-predicates.json").read_bytes())),
    }


def check_manifest(manifest, expected):
    for source, count in expected.items():
        classifications = [s["classification"] for s in manifest["sites"] if s["source"]["logicalPath"] == source]
        assert classifications.count("Compiled") == classifications.count("RuntimeExplicit") == count, source
