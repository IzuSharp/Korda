"""Stage the source-bound inner joins in the already installed SQLite consumer."""
from collections import Counter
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
    shutil.copyfile(corpus / "DivisionCaptureOrder.cs.txt", app / "DivisionCaptureOrder.cs")
    predicates = root / "join-predicate-sources"
    subprocess.run([sys.executable, corpus / "join_predicate_sources.py", predicates, "Sqlite"], check=True)
    shutil.copyfile(predicates / "PredicateExtendPredicate.cs", app / "PredicateExtendPredicate.cs")
    keys = root / "relationship-join-sources"
    subprocess.run([sys.executable, corpus / "join_key_sources.py", keys], check=True)
    key_rows = json.loads((keys / "join-keys.json").read_bytes())
    key_counts = Counter(row["group"] + ".cs" for row in key_rows)
    for filename in key_counts:
        shutil.copyfile(keys / filename, app / filename)
    divisions = root / "division-sources"
    subprocess.run([sys.executable, corpus / "join_division_sources.py", divisions, "Sqlite"], check=True)
    division_counts = Counter(row["group"] + ".cs" for row in json.loads((divisions / "join-division.json").read_bytes()))
    for filename in division_counts:
        shutil.copyfile(divisions / filename, app / filename)
    models = root / "join-models"
    subprocess.run([sys.executable, corpus / "join_model_sources.py", models], check=True)
    model_rows = json.loads((models / "join-models.json").read_bytes())
    model_counts = Counter(row["group"] + ".cs" for row in model_rows if row["group"] in {
        "ModelGetForeignKey", "ModelGetForeignKeyFields", "ModelGetForeignKeyFieldsArray", "ModelToKeyword",
        "ModelQualified", "ModelGetPartitionBy1", "ModelDistinctOn", "ModelWithTable1"
    })
    for filename in model_counts:
        shutil.copyfile(models / filename, app / filename)
    return {
        **model_counts,
        **division_counts,
        **key_counts,
        "QualifiedJoinInner.cs": sum(r["group"] == "QualifiedJoinInner" for r in json.loads((cases / "qualified-joins.json").read_bytes())),
        "PredicateExtendPredicate.cs": sum(r["group"] == "PredicateExtendPredicate" for r in json.loads((predicates / "join-predicates.json").read_bytes())),
    }


def check_manifest(manifest, expected):
    for source, count in expected.items():
        classifications = [s["classification"] for s in manifest["sites"] if s["source"]["logicalPath"] == source]
        assert classifications.count("Compiled") == classifications.count("RuntimeExplicit") == count, source
