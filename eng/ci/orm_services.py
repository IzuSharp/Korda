"""Prepare pinned client/server tools and own isolated databases for selected ORM checks."""

import argparse
from contextlib import ExitStack, contextmanager
from dataclasses import dataclass, replace
import fcntl
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import platform
import re
import shutil
import signal
import socket
import subprocess
import tarfile
import tempfile
import threading
import time
from urllib.request import urlopen

LOCK = Path(__file__).with_name("orm-services.lock.json")
FAMILIES = ("postgres", "mysql", "mariadb")
MODES = ("NO_BACKSLASH_ESCAPES", "ONLY_FULL_GROUP_BY", "STRICT_TRANS_TABLES")
USER = "korda_orm"
FIXTURE_PASSWORD = "korda_orm_fixture"
START_TIMEOUT = 45
INIT_TIMEOUT = 120
TERM_TIMEOUT = 10
KILL_TIMEOUT = 5


def verify_archive(path, entry):
    if path.stat().st_size != entry["bytes"]:
        raise ValueError(f"{entry['id']}: archive size mismatch")
    with path.open("rb") as stream:
        if hashlib.file_digest(stream, "sha256").hexdigest() != entry["sha256"]:
            raise ValueError(f"{entry['id']}: archive checksum mismatch")


def download(cache, entry, override=None):
    if override:
        archive = Path(override).resolve()
        verify_archive(archive, entry)
        return archive
    directory = cache / "downloads" / entry["id"]
    directory.mkdir(parents=True, exist_ok=True)
    archive = directory / entry["url"].rsplit("/", 1)[-1]
    if archive.exists():
        verify_archive(archive, entry)
        return archive
    with tempfile.NamedTemporaryFile(dir=directory, delete=False) as output:
        temporary = Path(output.name)
    try:
        with urlopen(entry["url"], timeout=60) as response, temporary.open("wb") as output:
            copied = 0
            while chunk := response.read(1024 * 1024):
                copied += len(chunk)
                if copied > entry["bytes"]:
                    raise ValueError(f"{entry['id']}: download exceeds locked size")
                output.write(chunk)
        verify_archive(temporary, entry)
        temporary.replace(archive)
    finally:
        temporary.unlink(missing_ok=True)
    return archive


def unpack_tools(archive, stage):
    """Extract one distribution root, including only links confined to that root."""
    with tarfile.open(archive) as tar:
        root = None
        for member in tar:
            name = PurePosixPath(member.name)
            if name.is_absolute() or ".." in name.parts or not name.parts:
                raise ValueError("Invalid tool archive member path")
            if root is None:
                root = stage / name.parts[0]
            target = stage / name
            if not target.resolve().is_relative_to(root):
                raise ValueError("Archive member escapes its installation root")
            if member.issym() or member.islnk():
                base = target.parent if member.issym() else stage
                if not (base / member.linkname).resolve().is_relative_to(root):
                    raise ValueError("Archive link escapes its installation root")
            tar.extract(member, stage, filter="data")
    if root is None or not root.is_dir():
        raise ValueError("Missing tool distribution root")
    return root


def install(cache, entry, archive, destination, deb=False):
    stamp = destination / ".korda-source"
    digest = hashlib.sha256(LOCK.read_bytes() + Path(__file__).read_bytes()).hexdigest()
    fingerprint = digest + ":" + entry["sha256"]
    if stamp.is_file() and stamp.read_text() == fingerprint:
        return
    with tempfile.TemporaryDirectory(dir=cache) as temp:
        stage = Path(temp)
        if deb:
            extracted = stage / "libaio"
            # dpkg-deb reads a byte-for-byte verified Debian distribution package.
            subprocess.run(["dpkg-deb", "--extract", archive, extracted], check=True)
        else:
            extracted = unpack_tools(archive, stage)
        (extracted / stamp.name).write_text(fingerprint)
        if destination.exists():
            # Hold the prepare lock; recover the previous tool tree on a failed rename.
            previous = stage / "previous"
            destination.rename(previous)
            try:
                extracted.rename(destination)
            except BaseException:
                previous.rename(destination)
                raise
        else:
            extracted.rename(destination)


@dataclass(frozen=True)
class Tools:
    home: Path
    server: Path
    client: Path
    initializer: Path
    env: dict
    version: str


def version_of(executable, env, pattern):
    out = subprocess.check_output(
        [executable, "--version"], env=env, timeout=10, text=True, stderr=subprocess.STDOUT
    )
    match = re.search(pattern, out)
    if not match:
        raise RuntimeError(f"Unexpected server/client version: {executable}")
    return match.group(1)


def resolve(family, root):
    env = os.environ.copy()
    if family == "postgres":
        directory = Path(env.get("NW_POSTGRES_BIN", root / "artifacts/postgres-tools/install/bin")).resolve()
        server, client, initializer = (directory / name for name in ("postgres", "psql", "initdb"))
        version_pattern = r"\(PostgreSQL\) (18(?:\.\d+)+)(?![\d.])"
        version = version_of(server, env, version_pattern)
        if (
            version_of(client, env, version_pattern) != version
            or version_of(initializer, env, version_pattern) != version
        ):
            raise RuntimeError("PostgreSQL tool versions differ")
        return Tools(directory.parent, server, client, initializer, env, version)

    if (platform.system(), platform.machine()) != ("Linux", "x86_64"):
        raise ValueError("Pinned ORM database tools require Linux x64")
    lock = json.loads(LOCK.read_text())
    if lock["schema_version"] != 1 or lock["platform"] != "linux-x64":
        raise ValueError("Unsupported ORM service tools lock")
    entry = lock["archives"][family]
    cache = root / "artifacts/orm-service-tools"
    cache.mkdir(parents=True, exist_ok=True)
    with (cache / "prepare.lock").open("a") as guard:
        fcntl.flock(guard, fcntl.LOCK_EX)
        if family == "mysql":
            dep = lock["archives"]["libaio"]
            archive = download(cache, dep, env.get("KORDA_ORM_LIBAIO_ARCHIVE"))
            libroot = cache / "libaio-root"
            install(cache, dep, archive, libroot, deb=True)
            libraries = list(libroot.rglob("libaio.so.1"))
            if len(libraries) != 1 or not libraries[0].resolve(strict=True).is_relative_to(libroot):
                raise RuntimeError("Missing private libaio.so.1")
            private_lib = libraries[0]
            env["LD_LIBRARY_PATH"] = str(private_lib.parent)
        override = env.get(f"KORDA_ORM_{family.upper()}_HOME")
        if override:
            home = Path(override).resolve(strict=True)
        else:
            archive = download(cache, entry)
            home = cache / entry["id"]
            install(cache, entry, archive, home)
    if family == "mysql":
        server = home / "bin/mysqld"
        client = home / "bin/mysql"
        initializer = server
        deps = subprocess.check_output(["ldd", server], env=env, timeout=10, text=True)
        binding = re.search(r"libaio\.so\.1 => (\S+)", deps)
        if not binding or Path(binding.group(1)).resolve() != private_lib.resolve():
            raise RuntimeError("MySQL does not resolve the pinned private libaio.so.1")
    else:
        server = home / "bin/mariadbd"
        client = home / "bin/mariadb"
        initializer = home / "scripts/mariadb-install-db"
    for tool in (server, client, initializer):
        if not tool.is_file() or not os.access(tool, os.X_OK):
            raise RuntimeError(f"Missing {family} tool: {tool}")
    expected = entry["version"]
    pattern = r"(?<![\d.])(" + re.escape(expected) + r")(?![\d.])"
    version_of(server, env, pattern)
    version_of(client, env, pattern)
    return Tools(home, server, client, initializer, env, expected)


def announce(family, tools):
    print(
        f"ORM {family} {tools.version}: server={tools.server} client={tools.client} init={tools.initializer}",
        flush=True,
    )


def group_alive(process):
    process.poll()  # Reap our direct child before checking for remaining descendants.
    try:
        os.killpg(process.pid, 0)
    except ProcessLookupError:
        return False
    return True


def stop_group(process):
    for sig, timeout in ((signal.SIGTERM, TERM_TIMEOUT), (signal.SIGKILL, KILL_TIMEOUT)):
        if not group_alive(process):
            return
        try:
            os.killpg(process.pid, sig)
        except ProcessLookupError:
            process.wait(timeout=timeout)
            return
        deadline = time.monotonic() + timeout
        while group_alive(process) and time.monotonic() < deadline:
            time.sleep(0.05)
    if group_alive(process):
        raise RuntimeError("Owned database process group did not exit")


@contextmanager
def cleanup_with(callback):
    try:
        yield
    except BaseException as primary:
        try:
            callback()
        except BaseException as extra:
            primary.add_note(f"Additional ORM cleanup failure: {extra}")
        raise
    else:
        callback()


def command(argv, env, log, timeout, *, capture=False):
    process = subprocess.Popen(
        argv,
        stdin=subprocess.DEVNULL,
        stdout=subprocess.PIPE if capture else log,
        stderr=log,
        env=env,
        start_new_session=True,
    )
    with process, cleanup_with(lambda: stop_group(process)):
        try:
            out, _ = process.communicate(timeout=timeout)
        except subprocess.TimeoutExpired:
            # Initialization and health probes have hard time budgets of their own.
            try:
                os.killpg(process.pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
            raise
    return process.returncode, out.decode("utf-8", "replace").strip() if capture else ""


def owns_listener(pid, port):
    """Only contact this process's listening socket; a port collision is never a fixture."""
    try:
        inodes = set()
        with open(f"/proc/{pid}/net/tcp", encoding="ascii") as tcp:
            for row in list(tcp)[1:]:
                fields = row.split()
                if fields[1] == f"0100007F:{port:04X}" and fields[3] == "0A":
                    inodes.add("socket:[" + fields[9] + "]")
        if inodes:
            for entry in Path(f"/proc/{pid}/fd").iterdir():
                try:
                    if os.readlink(entry) in inodes:
                        return True
                except FileNotFoundError:
                    continue
    except (FileNotFoundError, ProcessLookupError):
        pass
    return False


def init_and_start(family, tools, temp, port, log, *, low_packet=False):
    data = temp / "data"
    if family == "postgres":
        init = [tools.initializer, "-D", data, "-U", USER, "-A", "trust", "--no-locale", "--encoding=UTF8"]
        start = [
            tools.server,
            "-D",
            data,
            "-h",
            "127.0.0.1",
            "-p",
            str(port),
            "-c",
            "unix_socket_directories=",
            "-c",
            "max_connections=20",
            "-c",
            "shared_buffers=32MB",
            "-c",
            "standard_conforming_strings=on",
        ]
    else:
        base = ["--no-defaults", f"--basedir={tools.home}", f"--datadir={data}"]
        if family == "mysql":
            init = [tools.initializer, *base, "--initialize-insecure"]
        else:
            init = [tools.initializer, *base, "--auth-root-authentication-method=normal", "--skip-test-db"]
        bootstrap = temp / "init.sql"
        bootstrap.write_text(
            "CREATE DATABASE korda_orm CHARACTER SET utf8mb4 COLLATE utf8mb4_bin;\n"
            f"CREATE USER '{USER}'@'127.0.0.1' IDENTIFIED BY '{FIXTURE_PASSWORD}';\n"
            "GRANT ALL ON korda_orm.* TO 'korda_orm'@'127.0.0.1';\n"
        )
        start = [
            tools.server,
            *base,
            "--bind-address=127.0.0.1",
            f"--port={port}",
            # bind(2) limits the Unix socket name to 107 bytes on Linux. TCP clients use the private port.
            "--socket=socket",
            f"--pid-file={temp}/server.pid",
            f"--log-error={temp}/server.log",
            f"--init-file={bootstrap}",
            "--max-connections=20",
            "--innodb-buffer-pool-size=64M",
            "--performance-schema=OFF",
            "--skip-name-resolve",
            "--sql-mode=" + ",".join(MODES),
            "--default-time-zone=+00:00",
            "--character-set-server=utf8mb4",
            "--collation-server=utf8mb4_bin",
        ]
        if low_packet:
            # The initializer needs its normal packet budget to build the system tables.
            start.append("--max-allowed-packet=4096")
        if family == "mysql":
            start.append("--mysqlx=0")

    code, _ = command(init, tools.env, log, INIT_TIMEOUT)
    if code:
        raise RuntimeError(f"{family} initialization failed (exit {code})")
    return subprocess.Popen(
        start, cwd=data if family != "postgres" else None,
        stdin=subprocess.DEVNULL, stdout=log, stderr=log, env=tools.env, start_new_session=True
    )


def wait_ready(family, tools, server, port, log):
    if family == "postgres":
        client = [tools.client, "--no-psqlrc", "-h127.0.0.1", f"-p{port}", f"-U{USER}", "-dpostgres", "-Atc"]
        query = "SELECT version()"
        child = tools.env
    else:
        client = [
            tools.client,
            "--no-defaults",
            "--protocol=TCP",
            "--host=127.0.0.1",
            f"--port={port}",
            f"--user={USER}",
            "--batch",
            "--skip-column-names",
            "-e",
        ]
        query = "SELECT VERSION(),CURRENT_USER(),@@sql_mode,@@time_zone"
        child = tools.env | {"MYSQL_PWD": FIXTURE_PASSWORD}
    deadline = time.monotonic() + START_TIMEOUT
    while (remaining := deadline - time.monotonic()) > 0:
        if server.poll() is not None:
            raise RuntimeError(f"{family} exited before readiness (exit {server.returncode})")
        if owns_listener(server.pid, port):
            try:
                code, result = command([*client, query], child, log, min(3, remaining), capture=True)
            except subprocess.TimeoutExpired:
                code, result = 1, ""
            if code == 0 and server.poll() is None and owns_listener(server.pid, port):
                if family == "postgres":
                    if not result.startswith(f"PostgreSQL {tools.version} "):
                        raise RuntimeError("Unexpected PostgreSQL server identity")
                    code, _ = command(
                        [*client, "CREATE DATABASE korda_orm"],
                        child,
                        log,
                        min(3, max(0, deadline - time.monotonic())),
                    )
                    if code:
                        raise RuntimeError("Could not create private PostgreSQL database")
                else:
                    parts = result.split("\t")
                    if len(parts) != 4:
                        raise RuntimeError(f"Unexpected {family} SQL health response")
                    version, user, modes, zone = parts
                    if (
                        version.split("-", 1)[0] != tools.version
                        or user != USER + "@127.0.0.1"
                        or not set(MODES).issubset(modes.split(","))
                        or zone != "+00:00"
                    ):
                        raise RuntimeError(f"Unexpected {family} server identity, modes or time zone")
                return
        time.sleep(min(0.1, max(0, deadline - time.monotonic())))
    raise TimeoutError(f"{family} readiness deadline exceeded")


def endpoint(family, port):
    if family == "postgres":
        return (
            f"Host=127.0.0.1;Port={port};Database=korda_orm;Username=korda_orm;SSL Mode=Disable;Pooling=false"
        )
    return (
        f"Server=127.0.0.1;Port={port};Database=korda_orm;User ID=korda_orm;Password={FIXTURE_PASSWORD};"
        "SslMode=None;Pooling=false;AllowPublicKeyRetrieval=True;TreatTinyAsBoolean=false;GuidFormat=None;"
        "DateTimeKind=Unspecified;AllowZeroDateTime=false;ConvertZeroDateTime=false;IgnoreCommandTransaction=false;"
        "NoBackslashEscapes=true"
    )


@contextmanager
def owned(family, root, key, *, low_packet=False):
    tools = resolve(family, root)
    announce(family, tools)
    if os.geteuid() == 0:
        raise RuntimeError("Owned ORM servers require a nonprivileged process")
    directory = tempfile.TemporaryDirectory(prefix=f"korda-{family}-")
    with cleanup_with(directory.cleanup):
        temp = Path(directory.name)
        # libpq option files and inherited service/session settings must not redirect fixture clients.
        child_env = {
            name: value for name, value in tools.env.items() if not name.startswith(("PG", "MYSQL_"))
        }
        tools = replace(tools, env=child_env | {"TMPDIR": str(temp)})
        with socket.socket() as listener:
            listener.bind(("127.0.0.1", 0))
            port = listener.getsockname()[1]
        with (temp / "process.log").open("ab") as log:
            process = init_and_start(family, tools, temp, port, log, low_packet=low_packet)
            with cleanup_with(lambda: stop_group(process)):
                wait_ready(family, tools, process, port, log)
                old = os.environ.get(key)
                os.environ[key] = endpoint(family, port)
                try:
                    yield
                finally:
                    if old is None:
                        os.environ.pop(key, None)
                    else:
                        os.environ[key] = old


@contextmanager
def orm_services(ctx, resources, *, low_packet=False):
    """Enter exactly the selected family scopes; caller-supplied endpoints are borrowed."""
    with ExitStack() as stack:
        managed = set()
        handles_term = False
        for family in FAMILIES:
            key = "KORDA_TEST_" + family.upper()
            if "orm-" + family + "-server" not in resources or os.environ.get(key):
                continue
            if not handles_term and threading.current_thread() is threading.main_thread():
                # Turn normal CI cancellation into stack unwinding before restoring the caller's handler.
                previous = signal.signal(signal.SIGTERM, cancel)
                stack.callback(signal.signal, signal.SIGTERM, previous)
                handles_term = True
            stack.enter_context(owned(family, Path(ctx.variables["root"]), key, low_packet=low_packet))
            managed.add(family)
        yield managed


def cancel(signum, _frame):
    raise SystemExit(128 + signum)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    prepare = commands.add_parser("prepare")
    prepare.add_argument("--family", choices=("mysql", "mariadb"), required=True)
    args = parser.parse_args()
    announce(args.family, resolve(args.family, Path.cwd()))


if __name__ == "__main__":
    main()
