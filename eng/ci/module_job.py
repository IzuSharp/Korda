"""Execute one registered module on Linux; hand the verified candidate to release.yml."""

import argparse
import json
import os
import signal
import subprocess
import tempfile
import time
import zipfile
from pathlib import Path

from catalog import ROOT, git, load_catalog
from orm_package_job import execute as execute_owned, stage_owned_dependencies

OUT = ROOT / "artifacts/public"
GROUP_GRACE_SECONDS = 5


def command(argv, env):
    subprocess.run(argv, cwd=ROOT, env=os.environ | env, check=True)


def owned_command(argv, env):
    # Cancellation must stop the pack/consumer and any compiler processes it owns.
    with subprocess.Popen(argv, cwd=ROOT, env=os.environ | env, start_new_session=True) as child:
        try:
            result = child.wait()
        finally:
            # A wrapper can exit on TERM before a grandchild that ignores it.
            # Reap the leader and check the whole process group during the grace
            # period, including on a failed command that left a helper behind.
            try:
                os.killpg(child.pid, signal.SIGTERM)
                deadline = time.monotonic() + GROUP_GRACE_SECONDS
                while time.monotonic() < deadline:
                    child.poll()
                    os.killpg(child.pid, 0)
                    time.sleep(0.05)
                os.killpg(child.pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
        if result:
            raise subprocess.CalledProcessError(result, argv)


def consume(spec, env):
    with tempfile.TemporaryDirectory(prefix="korda-consumer-") as cache:
        command(spec["consume"], env | {"NUGET_PACKAGES": cache})


def execute(action, name, plan, version):
    catalog = load_catalog()
    spec = catalog.modules[name]
    if "package_manifest" in spec:
        return execute_owned(OUT, action, catalog, ROOT, name, plan, version, git, owned_command)
    env = {"NW_MODULE": name, "NW_VERSION": version}
    if action == "public":
        if name not in plan["module_packages"]:
            raise ValueError("Unexpected public consumer: " + name)
        consume(
            spec,
            env
            | {
                "NW_PACKAGE": spec["package"],
                "NW_FEED": "https://api.nuget.org/v3/index.json",
            },
        )
        return
    if name not in plan["module_packages"]:
        raise ValueError("Package not selected in the plan: " + name)

    from validate_public import compat

    identity = spec["package"]
    feed = OUT / "feed"
    feed.mkdir(parents=True)
    fingerprint = plan["inputs"][name]
    env.update(NW_PACKAGE=identity, NW_FEED=str(feed), NW_INPUTS=fingerprint)
    command(spec["pack"], env)
    path = feed / f"{identity}.{version}.nupkg"
    if list(feed.iterdir()) != [path]:
        raise ValueError(f"{name}: pack must produce exactly {path.name}")
    with zipfile.ZipFile(path) as archive:
        if json.loads(archive.read("korda/public.json"))["inputs"] != fingerprint:
            raise ValueError("The candidate must embed its module input fingerprint")
    commit = git("rev-parse", "HEAD").decode().strip()
    record = dict(
        schema_version=1,
        source_tree=git("rev-parse", "HEAD^{tree}").decode().strip(),
        source_commit=commit,
        source_dirty=False,
        inputs=plan["inputs"],
        packages=[
            dict(
                id=identity,
                version=version,
                source_commit=commit,
                dependencies={},
                upload_archive_sha256=compat.file_hash(path),
                unsigned_entries=compat.package_entries(path),
            )
        ],
    )
    compat.validate_closure(record, {identity: path})
    consume(spec, env)
    if (
        git("status", "--porcelain").strip()
        or compat.file_hash(path) != record["packages"][0]["upload_archive_sha256"]
    ):
        raise ValueError("Module check changed the candidate or source tree")
    (OUT / "release.json").write_text(json.dumps(record, indent=2) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["pack", "public"])
    parser.add_argument("module")
    parser.add_argument("plan", type=Path)
    parser.add_argument("version")
    args = parser.parse_args()
    execute(args.action, args.module, json.loads(args.plan.read_text()), args.version)
