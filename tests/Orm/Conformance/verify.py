"""Validate the maintained corpus and execute its Native AOT consumer without network access."""

import argparse
import json
import os
from pathlib import Path
import platform
import subprocess
import tempfile

from schema_check import read, validate
from sqlite_reference import observations


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--corpus", type=Path, default=HERE,
                        help="corpus root for offline tests (defaults to the committed fixtures)")
    args = parser.parse_args()
    corpus_root = args.corpus.resolve()
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Oracle native validation requires Linux x64.")
    schema = read(HERE / "conformance.schema.json")
    corpus = {}
    for path in sorted((corpus_root / "cases").rglob("*.json")):
        case = read(path)
        try:
            validate(schema, case, schema)
        except ValueError as error:
            raise ValueError(f"{path.name}: {error}") from None
        if case["id"] in corpus:
            raise ValueError(f"Duplicate case {case['id']}")
        corpus[case["id"]] = case
    observed = observations(corpus_root, corpus)
    output = ROOT / "artifacts/orm/conformance"
    output.mkdir(parents=True, exist_ok=True)
    project = HERE / "NativeConsumer/Korda.Orm.Conformance.csproj"
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true")
    with tempfile.TemporaryDirectory(dir=output) as scratch:
        work = Path(scratch)
        observed_file = work / "sqlite.json"
        observed_file.write_text(json.dumps(observed, allow_nan=False))
        config = work / "NuGet.Config"
        config.write_text("<configuration><packageSources><clear/></packageSources></configuration>")
        # The runner provisions the locked SDK/AOT packs before this offline check.
        artifacts = ["--artifacts-path", str(work / "artifacts")]
        subprocess.run(["dotnet", "restore", project, "-p:RuntimeIdentifier=linux-x64", "-p:PublishAot=true", "--locked-mode",
                        "--configfile", config, *artifacts], cwd=ROOT, env=env, check=True)
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true",
                        "--no-restore", "-o", work / "app", *artifacts], cwd=ROOT, env=env, check=True)
        subprocess.run([work / "app/Korda.Orm.Conformance", corpus_root, observed_file],
                       cwd=ROOT, env=env, check=True)
    print("Direct SQLite inspected metadata on an empty reader. Dapper empty-result mapping awaits integration.")


if __name__ == "__main__":
    main()
