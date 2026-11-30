"""Select the matched P7/P10 Raw paths in the final ORM-PERFORMANCE campaign."""
import argparse
import os
from pathlib import Path
import shlex
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[4]
SERVICES = {"sqlite": None, "postgresql": "KORDA_TEST_POSTGRES", "mysql": "KORDA_TEST_MYSQL", "mariadb": "KORDA_TEST_MARIADB"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--provider", required=True, choices=SERVICES)
    parser.add_argument("--list", action="store_true")
    args = parser.parse_args()
    profile = "postgres" if args.provider == "postgresql" else args.provider
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    default = Path(tempfile.gettempdir()) / "korda-raw-performance" / head / profile
    output = Path(os.environ.get("KORDA_ORM_PERF_OUTPUT", default)).absolute()
    argv = ["python3", "benchmarks/Orm/run.py", "--profile", profile, "--mode", "campaign", "--native", "true",
            "--paths", "P7,P10", "--workloads", "W00,W01,W02,W10,W100,W-RAW0,W-RAW2,W-RAW8,W-RAW-SHAPE"]
    if service := SERVICES[args.provider]:
        argv.extend(("--connection-env", service))
    argv.extend(("--output", str(output)))
    if args.list:
        print(shlex.join(argv))
        return
    if not (ROOT / argv[1]).is_file():
        parser.exit(1, "ORM-PERFORMANCE must provide benchmarks/Orm/run.py with matched P7/P10 campaign support.\n")
    if output.resolve().is_relative_to(ROOT) or (output.exists() and (not output.is_dir() or any(output.iterdir()))):
        parser.exit(1, "Set KORDA_ORM_PERF_OUTPUT to an empty scratch directory outside the worktree.\n")
    if service and not os.environ.get(service):
        parser.exit(1, f"The selected profile requires {service}.\n")
    output.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(argv, cwd=ROOT, check=True)
    if not any(path.is_file() and path.stat().st_size for path in output.rglob("*")):
        parser.exit(1, "The P7/P10 campaign did not write any measurements to its scratch output.\n")


if __name__ == "__main__":
    main()
