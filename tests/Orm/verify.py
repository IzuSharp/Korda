"""Run the ORM checks selected for this checkout on one Linux host."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
CI = ROOT / "eng/ci"
sys.path.insert(0, str(CI))
from orm_test_plan import orm_checks


def run(*command):
    print("+", *command, flush=True)
    subprocess.run(command, cwd=ROOT, check=True)


def verify(path):
    plan = json.loads(path.read_text())
    groups, modules = orm_checks(plan)
    print(f"Running {len(groups)} selected ORM action groups and {len(modules)} modules.", flush=True)
    for module in modules:
        if module == "orm-oracle":
            run("dotnet", "restore", "tests/Orm/Conformance/NativeConsumer/Korda.Orm.Conformance.csproj",
                "-p:RuntimeIdentifier=linux-x64", "-p:PublishAot=true", "--locked-mode")
        run(sys.executable, CI / "worker.py", "module-check", path, module)
        if module in plan["artifacts"]:
            source = ROOT / plan["artifacts"][module]
            target = ROOT / "artifacts/orm-module-outputs" / module
            if source.is_dir():
                shutil.copytree(source, target, dirs_exist_ok=True)
            else:
                target.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, target)
    for group in groups:
        run(sys.executable, CI / "worker.py", "run", path, group)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    selection = parser.add_mutually_exclusive_group()
    selection.add_argument("--plan", type=Path, help="Use an existing impact plan")
    selection.add_argument("--base", default="origin/korda-orm", help="Compare this Git revision with HEAD")
    args = parser.parse_args()
    if args.plan:
        verify(args.plan.resolve())
    else:
        with tempfile.TemporaryDirectory(prefix="korda-orm-checks-") as work:
            path = Path(work) / "plan.json"
            run(sys.executable, CI / "impact.py", args.base, "--tree", "HEAD", "--output", path)
            verify(path)


if __name__ == "__main__":
    main()
