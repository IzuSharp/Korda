"""CLI, archive, SQL readiness, cancellation and process ownership fixtures, CI-23..29."""

from contextlib import ExitStack, redirect_stdout
import hashlib
import io
import json
import os
from pathlib import Path
import signal
import socket
import subprocess
import sys
import tarfile
import tempfile
import unittest
from unittest.mock import patch

CI = Path(__file__).resolve().parents[2] / "eng/ci"
sys.path.insert(0, str(CI))
import orm_services as service
from runner import Context

with patch.object(sys, "path", [str(CI.parents[1] / "tests/Orm/LanguageExpansion"), *sys.path]):
    import server_fixture

# Three real processes exercise the runner's actual initializer, server and SQL-client paths.
FAKE_TOOL = r"""#!/usr/bin/env python3
import json, os, signal, socket, sys, time
from pathlib import Path
role = Path(sys.argv[0]).name
family = os.environ["FAMILY"]
trace = Path(os.environ["TRACE"])
case = os.environ.get("SERVICE_CASE", "")
args = sys.argv[1:]
def record(event, **details):
    with trace.open("a") as f:
        print(json.dumps(dict(event=event, family=family, pid=os.getpid(), **details)), file=f)
def option(name):
    return next(arg.split("=",1)[1] for arg in args if arg.startswith(name+"="))
if role == "init":
    data = args[args.index("-D")+1] if family == "postgres" else option("--datadir")
    record("init", data=data, args=args)
    if case == "init-timeout":
        time.sleep(90)
    Path(data).mkdir()
elif role == "server":
    port = int(args[args.index("-p")+1]) if family == "postgres" else int(option("--port"))
    record("server", args=args, port=port)
    if case == "early":
        sys.exit(23)
    if case == "unix-socket":
        local = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM)
        local.bind(option("--socket"))
    sock = socket.socket()
    sock.bind(("127.0.0.1",port))
    sock.listen(8)
    if case == "stubborn":
        def ignored(sig, frame):
            record("term")
        signal.signal(signal.SIGTERM, ignored)
        pid = os.fork()
        if not pid:
            record("descendant")
            while True: signal.pause()
    while True:
        conn, _ = sock.accept()
        with conn:
            query = conn.recv(1024).decode()
            record("sql",query=query)
            if case == "unhealthy":
                reply = "FAIL"
            elif case == "wrong-identity":
                reply = "other server"
            elif family == "postgres":
                reply = "PostgreSQL 18.0 on x86_64" if query=="SELECT version()" else "CREATE DATABASE"
            else:
                version = "8.4.11" if family=="mysql" else "11.8.10-MariaDB"
                modes = "NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY"
                if case == "wrong-modes": modes = "STRICT_TRANS_TABLES"
                reply = version+"\tkorda_orm@127.0.0.1\t"+modes+"\t+00:00"
            conn.sendall(reply.encode())
else:
    port = int(next(s[2:] for s in args if s.startswith("-p"))) if family=="postgres" else int(option("--port"))
    if family!="postgres" and os.environ["MYSQL_PWD"]!="korda_orm_fixture": sys.exit(7)
    if case == "health-timeout": time.sleep(90)
    with socket.create_connection(("127.0.0.1",port),1) as s:
        s.sendall(args[-1].encode())
        reply = s.recv(4096).decode()
    if reply=="FAIL": sys.exit(17)
    print(reply)
"""


class OwnedServices(unittest.TestCase):
    def setUp(self):
        self.stack = ExitStack()
        self.addCleanup(self.stack.close)
        self.root = Path(self.stack.enter_context(tempfile.TemporaryDirectory()))
        self.ctx = Context(self.root / "plan.json")
        self.ctx.variables["root"] = str(self.root)
        self.trace = self.root / "events"
        for role in ("init", "server", "client"):
            p = self.root / role
            p.write_text(FAKE_TOOL)
            p.chmod(0o700)
        self.stack.enter_context(patch.dict(os.environ))
        for f in service.FAMILIES:
            os.environ.pop("KORDA_TEST_" + f.upper(), None)
        # Fake tools can also run inside root-owned developer containers. No real server is launched there.
        self.stack.enter_context(patch.object(service.os, "geteuid", return_value=1001))
        self.stack.enter_context(patch.object(service, "resolve", side_effect=self.tools))
        self.stack.enter_context(patch.object(service, "START_TIMEOUT", 3))
        self.stack.enter_context(patch.object(service, "announce"))
        self.case = ""

    def tools(self, family, root):
        versions = {"postgres": "18.0", "mysql": "8.4.11", "mariadb": "11.8.10"}
        env = os.environ | {"FAMILY": family, "TRACE": str(self.trace), "SERVICE_CASE": self.case}
        return service.Tools(
            self.root, self.root / "server", self.root / "client", self.root / "init", env, versions[family]
        )

    def events(self, event):
        if not self.trace.exists():
            return []
        return [
            obj for line in self.trace.read_text().splitlines() if (obj := json.loads(line))["event"] == event
        ]

    def assert_clean(self):
        for obj in self.events("init"):
            self.assertFalse(Path(obj["data"]).parent.exists())
        for obj in self.events("server") + self.events("descendant"):
            with self.assertRaises(ProcessLookupError):
                os.kill(obj["pid"], 0)

    def test_host_and_sqlite_have_no_external_service(self):
        with service.orm_services(self.ctx, ("dotnet", "native", "pg-tools")):
            self.assertFalse(self.trace.exists())
        self.assertFalse(self.trace.exists())

    def test_language_clients_accept_the_owned_endpoint_and_reject_unmapped_options(self):
        for family in service.FAMILIES:
            with self.subTest(family=family), patch.object(server_fixture, "executable", return_value="client"):
                key = "KORDA_TEST_" + family.upper()
                os.environ[key] = service.endpoint(family, 12345)
                argv, env = server_fixture.connection(family)
                self.assertIn("--host=127.0.0.1", argv)
                self.assertIn("--port=12345", argv)
                if family != "postgres":
                    self.assertEqual(env["MYSQL_PWD"], service.FIXTURE_PASSWORD)
                    self.assertNotIn(service.FIXTURE_PASSWORD, " ".join(argv))
                unexpected = "NoBackslashEscapes" if family == "postgres" else "UnknownClientOption"
                os.environ[key] += ";" + unexpected + "=true"
                with self.assertRaisesRegex(ValueError, "Unmapped " + family + " endpoint option: " + unexpected.lower()):
                    server_fixture.connection(family)

    def test_each_family_owns_only_its_server_and_sql_identity(self):
        for family in service.FAMILIES:
            with self.subTest(family=family):
                self.trace.unlink(missing_ok=True)
                with service.orm_services(self.ctx, {"dotnet", f"orm-{family}-server"}):
                    servers = self.events("server")
                    self.assertEqual([s["family"] for s in servers], [family])
                    port = servers[0]["port"]
                    env_key = "KORDA_TEST_" + family.upper()
                    self.assertEqual(os.environ[env_key], service.endpoint(family, port))
                    self.assertEqual("NoBackslashEscapes=true" in os.environ[env_key].split(";"), family in ("mysql", "mariadb"))
                    self.assertEqual(
                        [f for f in service.FAMILIES if "KORDA_TEST_" + f.upper() in os.environ], [family]
                    )
                    sql = [hit["query"] for hit in self.events("sql")]
                    if family == "postgres":
                        self.assertEqual(sql, ["SELECT version()", "CREATE DATABASE korda_orm"])
                    else:
                        self.assertEqual(sql, ["SELECT VERSION(),CURRENT_USER(),@@sql_mode,@@time_zone"])
                        self.assertNotIn(service.FIXTURE_PASSWORD, " ".join(servers[0]["args"]))
                        self.assertEqual("--mysqlx=0" in servers[0]["args"], family == "mysql")
                self.assertNotIn(env_key, os.environ)
                self.assert_clean()

    def test_mysql_family_socket_in_long_private_data_directory(self):
        parent = self.root / ("long-directory-" * 9)
        parent.mkdir()
        self.case = "unix-socket"
        with patch.object(tempfile, "tempdir", str(parent)):
            for family in ("mysql", "mariadb"):
                with self.subTest(family=family):
                    with service.orm_services(self.ctx, {f"orm-{family}-server"}):
                        data = Path(self.events("init")[-1]["data"])
                        self.assertTrue(data.is_relative_to(parent))
                        self.assertTrue((data / "socket").is_socket())
                    self.assert_clean()

    def test_document_packet_fixture_changes_only_the_owned_server_startup(self):
        for family in ("mysql", "mariadb"):
            with self.subTest(family=family):
                self.trace.unlink(missing_ok=True)
                resources = [f"orm-{family}-server"]
                with service.orm_services(self.ctx, resources) as managed:
                    self.assertEqual(managed, {family})
                    original = os.environ["KORDA_TEST_" + family.upper()]
                    with service.orm_services(self.ctx, resources, low_packet=True) as borrowed:
                        self.assertEqual(borrowed, set())
                        self.assertEqual(os.environ["KORDA_TEST_" + family.upper()], original)
                with service.orm_services(self.ctx, resources, low_packet=True) as managed:
                    self.assertEqual(managed, {family})
                option = "--max-allowed-packet=4096"
                self.assertEqual([option in s["args"] for s in self.events("server")], [False, True])
                self.assertTrue(all(option not in s["args"] for s in self.events("init")))
                self.assert_clean()

    def test_borrowed_endpoint_is_preserved_and_never_logged(self):
        key = "KORDA_TEST_POSTGRES"
        borrowed = "Host=caller.example;Password=redacted-owned-by-test;Database=caller"
        os.environ[key] = borrowed
        output = io.StringIO()
        with redirect_stdout(output), service.orm_services(self.ctx, ["orm-postgres-server"]):
            self.assertEqual(os.environ[key], borrowed)
        self.assertNotIn(borrowed, output.getvalue())
        self.assertFalse(self.trace.exists())
        self.assertEqual(os.environ[key], borrowed)

    def test_fixed_setup_order_and_failed_command_restore_prior_environment(self):
        os.environ["KORDA_TEST_MYSQL"] = ""
        os.environ["NW_TEST_POSTGRES"] = "legacy"
        os.environ["KORDA_TEST_POSTGRES_URL"] = "legacy-url"
        with self.assertRaises(subprocess.CalledProcessError):
            with service.orm_services(self.ctx, [f"orm-{f}-server" for f in reversed(service.FAMILIES)]):
                subprocess.run([sys.executable, "-c", "raise SystemExit(13)"], check=True)
        self.assertEqual([v["family"] for v in self.events("server")], list(service.FAMILIES))
        self.assertEqual(os.environ["KORDA_TEST_MYSQL"], "")
        self.assertNotIn("KORDA_TEST_POSTGRES", os.environ)
        self.assertNotIn("KORDA_TEST_MARIADB", os.environ)
        self.assertEqual(os.environ["NW_TEST_POSTGRES"], "legacy")
        self.assertEqual(os.environ["KORDA_TEST_POSTGRES_URL"], "legacy-url")
        self.assert_clean()

    def test_early_exit_identity_modes_health_and_initialization_failure(self):
        for case, error in (
            ("early", RuntimeError),
            ("wrong-identity", RuntimeError),
            ("wrong-modes", RuntimeError),
            ("unhealthy", TimeoutError),
            ("health-timeout", TimeoutError),
            ("init-timeout", subprocess.TimeoutExpired),
        ):
            with self.subTest(case=case):
                self.case = case
                self.trace.unlink(missing_ok=True)
                with patch.object(service, "START_TIMEOUT", 0.8), patch.object(service, "INIT_TIMEOUT", 0.8):
                    with self.assertRaises(error):
                        with service.orm_services(self.ctx, ["orm-mysql-server"]):
                            self.fail("invalid health reached the test command")
                self.assertNotIn("KORDA_TEST_MYSQL", os.environ)
                self.assert_clean()

    def test_cancel_escalates_only_our_group_and_restores_handler(self):
        before = signal.getsignal(signal.SIGTERM)
        self.case = "stubborn"
        with subprocess.Popen(
            [sys.executable, "-c", "import time;time.sleep(30)"], start_new_session=True
        ) as unrelated:
            try:
                with patch.object(service, "TERM_TIMEOUT", 0.2), self.assertRaises(SystemExit) as cancelled:
                    with service.orm_services(self.ctx, ["orm-postgres-server"]):
                        self.assertIs(signal.getsignal(signal.SIGTERM), service.cancel)
                        os.kill(os.getpid(), signal.SIGTERM)
                self.assertEqual(cancelled.exception.code, 143)
                self.assertIs(signal.getsignal(signal.SIGTERM), before)
                self.assertCountEqual(
                    [v["pid"] for v in self.events("term")],
                    [v["pid"] for v in self.events("server") + self.events("descendant")],
                )
                self.assertEqual(len(self.events("descendant")), 1)
                self.assertIsNone(unrelated.poll())
                self.assertNotIn("KORDA_TEST_POSTGRES", os.environ)
                self.assert_clean()
            finally:
                unrelated.terminate()

    def test_listener_collision_never_runs_sql_against_an_unrelated_listener(self):
        with socket.socket() as external:
            external.bind(("127.0.0.1", 0))
            external.listen(4)
            port = external.getsockname()[1]
            env = os.environ | {"FAMILY": "postgres", "TRACE": str(self.trace)}
            with subprocess.Popen(
                [sys.executable, "-c", "import time;time.sleep(30)"], env=env, start_new_session=True
            ) as server:
                try:
                    with patch.object(service, "START_TIMEOUT", 0.2), open(os.devnull, "wb") as log:
                        with self.assertRaises(TimeoutError):
                            service.wait_ready(
                                "postgres", self.tools("postgres", self.root), server, port, log
                            )
                    external.settimeout(0.05)
                    with self.assertRaises(TimeoutError):
                        external.accept()
                finally:
                    server.terminate()

    def test_cleanup_failure_retains_primary_exception(self):
        primary = KeyError("intentional runner failure")

        def fail_cleanup():
            raise RuntimeError("intentional cleanup failure")

        with self.assertRaises(KeyError) as failure:
            with service.cleanup_with(fail_cleanup):
                raise primary
        self.assertIs(failure.exception, primary)
        self.assertIn("intentional cleanup failure", " ".join(primary.__notes__))
        with self.assertRaisesRegex(RuntimeError, "intentional cleanup failure"):
            with service.cleanup_with(fail_cleanup):
                pass


class ToolPreparation(unittest.TestCase):
    def test_tampered_cached_archive_fails_before_unpack_or_use(self):
        fixture = b"pinned distribution"
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            entry = {
                "id": "mariadb-test",
                "version": "11.8.10",
                "bytes": len(fixture),
                "sha256": hashlib.sha256(fixture).hexdigest(),
                "url": "https://example.invalid/archive",
            }
            lock = root / "lock.json"
            lock.write_text(
                json.dumps({"schema_version": 1, "platform": "linux-x64", "archives": {"mariadb": entry}})
            )
            cache = root / "artifacts/orm-service-tools/downloads/mariadb-test"
            cache.mkdir(parents=True)
            archive = cache / "archive"
            with (
                patch.object(service, "LOCK", lock),
                patch.dict(os.environ, {"KORDA_ORM_MARIADB_HOME": ""}),
                patch.object(service, "install") as install,
                patch.object(service, "version_of") as execute,
            ):
                for contents, problem in ((b"short", "size"), (fixture[::-1], "checksum")):
                    archive.write_bytes(contents)
                    with self.assertRaisesRegex(ValueError, problem):
                        service.resolve("mariadb", root)
                install.assert_not_called()
                execute.assert_not_called()

    def test_distribution_root_confines_members_and_links(self):
        for name, link in (("../outside", None), ("dist/../outside", None), ("dist/link", "../../outside")):
            with self.subTest(name=name), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp)
                archive = root / "archive.tar"
                with tarfile.open(archive, "w") as tar:
                    member = tarfile.TarInfo(name)
                    if link:
                        member.type = tarfile.SYMTYPE
                        member.linkname = link
                    tar.addfile(member)
                stage = root / "stage"
                stage.mkdir()
                with self.assertRaises(ValueError):
                    service.unpack_tools(archive, stage)
                self.assertFalse((root / "outside").exists())
