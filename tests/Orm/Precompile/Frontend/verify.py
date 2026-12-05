"""Build-host tests for Roslyn binding, evaluation order and scalar template parity."""
import argparse
import os
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument("--suite", choices=("binding", "evaluation", "semantics", "joins", "filters", "select-models", "grouping", "sources", "relation-columns", "retained-values", "record-values", "declared-fragments", "documents", "document-path-policies", "ddl-model", "postgres", "percentiles", "locators", "mutation-collections", "assignment-inputs", "mutation-limits", "mutation-identity", "write-sources", "returning-models", "cte-queries", "session-control", "delta-images", "sampling", "series", "bit-positions", "array-values", "insert-text", "function-outputs", "locks", "query-fields", "record-origins", "subqueries", "routines", "ddl-declarations", "extended-literals", "frozen-atoms", "converted-atoms", "typed-atoms", "parameter-atoms", "explicit-mutations", "command-entries", "schema-contract", "dto-projections", "coverage"), default="all")
if __name__ == "__main__":
    args = parser.parse_args()
    if args.suite == "coverage":
        # Full acceptance also needs the production catalogue and the cross-family corpus.
        coverage = HERE.parents[3] / "eng/orm/catalog/verify.py"
        subprocess.run(["python3", str(coverage), "--strict"], check=True)
    os.environ["KORDA_TEST_OPERATION_CATALOG"] = str(HERE.parents[3] / "src/Orm/Language/Catalog/operations")
    suite = "all" if args.suite == "coverage" else args.suite
    command = ["dotnet", "run", "--configuration", "Release", "--project", str(HERE), "--", suite]
    if suite in ("all", "documents", "document-path-policies"):
        with tempfile.TemporaryDirectory() as temp:
            subprocess.run([sys.executable, HERE.parent / "Corpus/document_path_policies.py", "--write", temp], check=True)
            subprocess.run([*command, temp], check=True)
    else:
        subprocess.run(command, check=True)
