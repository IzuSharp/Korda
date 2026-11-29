"""Exercise the actual Foundation CI route on single-input and combined Git commits."""

import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[3]
SUITE = "orm-foundation-tests"
SOURCES = (
    "src/Orm/Contracts/Identity.cs",
    "src/Orm/Compiler/Model/CompiledSitePlan.cs",
    "src/Orm/Precompile.Build/Protocol/CompilerRequest.cs",
    "src/Orm/Language/Semantics/SqlSemanticBuilder.cs",
)
CASES = (
    *(([path], True) for path in SOURCES),
    (["src/Orm/Providers/PostgreSql/Korda.Orm.PostgreSql.csproj"], True),
    (["src/Orm/Generation/packages.lock.json"], True),
    (["tests/Orm/Contracts/Program.cs"], True),
    (["eng/ci/modules/orm.json"], True),
    (list(SOURCES), True),
    (["tests/Orm/Types/Fixture.cs"], False),
    (["tests/Data.Sqlite/Program.cs"], False),
    (["README.md"], False),
)


def git(root, *args):
    return subprocess.check_output(["git", "-c", "user.name=Foundation CI", "-c",
                                    "user.email=ci@example.invalid", "-c", "core.hooksPath=/dev/null",
                                    *args], cwd=root, text=True).strip()


def check_plan(paths, plan, expected):
    count = plan["modules"].count(SUITE)
    if count != int(expected):
        raise ValueError(f"{paths}: expected {int(expected)} Foundation check, got {plan['modules']}")
    if expected:
        if plan["module_resources"][SUITE] != ["dotnet", "native"]:
            raise ValueError(f"{paths}: Foundation resource mismatch: {plan['module_resources'][SUITE]}")
        steps = [step for group in plan["actions"].values() for step in group]
        other = [name for name in plan["modules"] + plan["module_packages"] if not name.startswith("orm-")]
        other.extend(step for step in steps if not step.startswith("orm."))
        if other or plan["packages"]:
            raise ValueError(f"{paths}: unrelated product jobs selected: {other}, {plan['packages']}")


def main():
    with tempfile.TemporaryDirectory(prefix="orm-foundation-route-") as directory:
        repo = Path(directory) / "repo"
        # Temporary storage can be on a different filesystem from the checkout.
        git(ROOT, "clone", "--quiet", "--local", "--no-hardlinks", "--no-checkout", str(ROOT), str(repo))
        git(repo, "checkout", "--quiet", "--detach", git(ROOT, "rev-parse", "HEAD"))
        registry = Path("eng/ci/modules/orm.json")
        # Also exercise registry edits when running this check before committing.
        if (ROOT / registry).read_bytes() != (repo / registry).read_bytes():
            shutil.copyfile(ROOT / registry, repo / registry)
            git(repo, "add", str(registry))
            git(repo, "commit", "--quiet", "--no-gpg-sign", "-m", "Candidate Foundation registry")
        for paths, expected in CASES:
            for path in paths:
                target = repo / path
                target.parent.mkdir(parents=True, exist_ok=True)
                with target.open("a", encoding="utf-8") as stream:
                    stream.write("\n")
            git(repo, "add", "--", *paths)
            git(repo, "commit", "--quiet", "--no-gpg-sign", "-m", "Fixture: " + ", ".join(paths))
            result = subprocess.check_output([sys.executable, "eng/ci/impact.py", "HEAD^", "--tree", "HEAD"],
                                             cwd=repo, text=True)
            check_plan(paths, json.loads(result), expected)
    print("Foundation routing passed on individual, combined, sibling-test, legacy and documentation diffs")


if __name__ == "__main__":
    main()
