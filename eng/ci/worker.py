"""Run a checked plan on this host. All product executions use the normal build tools."""

import argparse
from contextlib import contextmanager
import json
import os
import socket
from pathlib import Path
import sys
import tempfile

from catalog import ROOT, git, load_catalog
from database_plan import all_recipes, catalog_steps
from facts import files
from runner import Context


def check_index():
    tree = git("write-tree").decode().strip()
    graph = load_catalog(tree)
    actions = all_recipes()
    allowed = set(actions) | {"bundle.check", "consumer.check"}
    tracked = files(tree)
    for name, spec in graph.modules.items():
        unknown = (set(spec.get("checks", ())) | set(spec.get("api_checks", ()))) - allowed
        if unknown:
            raise ValueError(f"{name}: unknown checks {sorted(unknown)}")
        if name.startswith("orm-"):
            commands = [spec[field] for field in ("run", "pack", "consume", "integration") if field in spec]
            for check in set(spec.get("checks", ())) | set(spec.get("api_checks", ())):
                commands.extend(actions[check].commands)
            for command in commands:
                if len(command) > 1 and command[0] in {"python3", "bash"} and command[1] not in tracked:
                    raise ValueError(f"{name}: untracked check entry point {command[1]}")
    for path in tracked:
        graph.owner(path)


@contextmanager
def postgres(ctx, required):
    if not required or os.environ.get("NW_TEST_POSTGRES"):
        yield
        return
    binary = Path(os.environ.get("NW_POSTGRES_BIN", "artifacts/postgres-tools/install/bin")).resolve()
    with tempfile.TemporaryDirectory(prefix="nw-pg-") as temp:
        data = Path(temp) / "data"
        ctx.call(
            [
                binary / "initdb",
                "-D",
                data,
                "-U",
                "korda",
                "-A",
                "trust",
                "--no-locale",
                "--encoding=UTF8",
            ]
        )
        with socket.socket() as listener:
            listener.bind(("127.0.0.1", 0))
            port = listener.getsockname()[1]
        ctx.call(
            [
                binary / "pg_ctl",
                "-D",
                data,
                "-l",
                Path(temp) / "postgres.log",
                "-o",
                f"-k {temp} -h 127.0.0.1 -p {port}",
                "-w",
                "start",
            ]
        )
        url = f"postgresql://korda@127.0.0.1:{port}/postgres"
        keys = ("NW_TEST_POSTGRES", "KORDA_TEST_POSTGRES_URL")
        old = {k: os.environ.get(k) for k in keys}
        os.environ.update(dict.fromkeys(keys, url))
        try:
            yield
        finally:
            ctx.call([binary / "pg_ctl", "-D", data, "-m", "fast", "-w", "stop"])
            for key, value in old.items():
                if value is None:
                    os.environ.pop(key, None)
                else:
                    os.environ[key] = value


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("check-index")
    commands.add_parser("interop-native")
    for cmd in ("run", "module-check", "module-pack"):
        sub = commands.add_parser(cmd)
        sub.add_argument("plan", type=Path)
        sub.add_argument("group")
    args = parser.parse_args()
    if args.command == "check-index":
        check_index()
        return
    if args.command == "interop-native":
        import subprocess

        os.environ["NW_CMAKE_PRESET"] = "interop"
        sys.path.insert(0, str(ROOT / "tests"))
        from native_build import prepare

        def run(label, argv):
            print(label, flush=True)
            return subprocess.check_output(argv, text=True)

        prepare(run)
        return
    from orm_services import orm_services

    plan = json.loads(args.plan.read_text())
    ctx = Context(args.plan.resolve())
    if args.command in ("module-check", "module-pack"):
        resources = plan["module_resources"][args.group]
        with postgres(ctx, "pg-server" in resources), orm_services(ctx, resources):
            if args.command == "module-pack":
                version = plan["versions"][args.group]
                ctx.call(
                    [
                        sys.executable,
                        "eng/ci/module_job.py",
                        "pack",
                        args.group,
                        args.plan,
                        version,
                    ]
                )
            else:
                field = plan["run_steps"][args.group]
                if field not in ("run", "integration"):
                    raise ValueError(f"Unexpected check {field}")
                ctx.call(
                    load_catalog().modules[args.group][field],
                    env={"NW_MODULE": args.group},
                )
        return
    names = plan["actions"][args.group]
    steps = catalog_steps(args.group)
    if len(set(names)) != len(names) or any(
        dep not in names[:i] for i, name in enumerate(names) for dep in steps[name].needs
    ):
        raise ValueError("Plan is missing a prerequisite")
    resources = plan["resources"][args.group]
    documents = {family: f"orm.language.documents.{family}" for family in ("mysql", "mariadb")
                 if f"orm.language.documents.{family}" in names}
    with tempfile.TemporaryDirectory(prefix="nw-native-check-") as session:
        os.environ["NW_NATIVE_CHECK_SESSION"] = session
        # Package runs already share a publish across their serial worker processes.
        # A standalone Documents worker also reuses its publish for the packet pass.
        shared = bool(documents) and "KORDA_ORM_TEST_RUN_DIRECTORY" not in os.environ
        if shared:
            os.environ["KORDA_ORM_TEST_RUN_DIRECTORY"] = session
        try:
            with postgres(ctx, "pg-server" in resources), orm_services(ctx, resources) as managed:
                ctx.execute(steps, names)
            for family, action in documents.items():
                if family in managed:
                    # A borrowed endpoint has no managed-family entry. Only a new
                    # private server booted for this action gets the smaller limit.
                    with orm_services(ctx, {f"orm-{family}-server"}, low_packet=True):
                        command, = steps[action].commands
                        ctx.call([*command, "--low-packet"])
        finally:
            if shared:
                os.environ.pop("KORDA_ORM_TEST_RUN_DIRECTORY", None)
            os.environ.pop("NW_NATIVE_CHECK_SESSION", None)


if __name__ == "__main__":
    main()
