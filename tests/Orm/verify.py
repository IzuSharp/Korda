"""Run the registered ORM package tests on one Linux host, optionally limited by an impact plan."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
CI = ROOT / "eng/ci"
sys.path.insert(0, str(CI))
from impact import plan_tree
from orm_test_plan import orm_checks


def run(*command, env=None):
    print("+", *command, flush=True)
    subprocess.run(command, cwd=ROOT, env=env, check=True)


def verify(path, package=None):
    plan = json.loads(path.read_text())
    if package and package not in plan["orm_jobs"]:
        if not package.startswith("orm-package-") or package not in plan["module_packages"]:
            raise ValueError(f"No selected ORM package named {package!r}")
    groups, modules = orm_checks(plan, package)
    print(f"Running {len(groups)} selected ORM action groups and {len(modules)} modules.", flush=True)
    for module in modules:
        if module == "orm-oracle":
            run("dotnet", "restore", "tests/Orm/Conformance/NativeConsumer/Korda.Orm.Conformance.csproj",
                "-p:RuntimeIdentifier=linux-x64", "-p:PublishAot=true", "--locked-mode")
        run(sys.executable, CI / "worker.py", "module-check", path, module)
        if module in plan["artifacts"]:
            source = ROOT / plan["artifacts"][module]
            folder = "modules" if package and package != "orm" else "orm-module-outputs"
            target = ROOT / "artifacts" / folder / module
            if source == target:
                if not target.is_dir():
                    raise ValueError(f"Missing module output directory {target}")
            elif source.is_dir():
                shutil.copytree(source, target, dirs_exist_ok=True)
            else:
                target.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, target)
    with tempfile.TemporaryDirectory(prefix="orm-package-fixtures-") as work:
        env = dict(os.environ, KORDA_ORM_TEST_RUN_DIRECTORY=work)
        for group in groups:
            run(sys.executable, CI / "worker.py", "run", path, group, env=env)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    selection = parser.add_mutually_exclusive_group()
    selection.add_argument("--plan", type=Path, help="Use an existing impact plan")
    selection.add_argument("--base", help="Limit tests to those selected by changes from this revision to HEAD")
    parser.add_argument("--package", help="Run only the selected checks assigned to this ORM package")
    args = parser.parse_args()
    if args.plan:
        verify(args.plan.resolve(), args.package)
    else:
        with tempfile.TemporaryDirectory(prefix="korda-orm-checks-") as work:
            path = Path(work) / "plan.json"
            plan = plan_tree(args.base or "HEAD", full=args.base is None)
            path.write_text(json.dumps(plan))
            verify(path, args.package)


if __name__ == "__main__":
    main()
