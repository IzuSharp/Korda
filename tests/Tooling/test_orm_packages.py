from pathlib import Path
import os
import signal
import subprocess
import time
import multiprocessing
import sys
import tempfile
import unittest
from unittest.mock import patch
import zipfile
import xml.etree.ElementTree as ET

FIXTURES = Path(__file__).parent / "fixtures/orm_packages"
sys.path.insert(0, str(FIXTURES))
from cohort import (
    CORE,
    EXEC,
    GEN,
    HEAD,
    IDS,
    LITE,
    MYSQL,
    NUMBER,
    PG,
    PRE,
    SCHEMA,
    TREE,
    manifests,
    module,
    pack_archive,
    pin,
    plan,
    read_json,
    write_json,
)
from orm_package_archives import inspect_archive, provider_metadata_items, verify_build_assets
from orm_package_graph import Cohort
import orm_package_job as job


class PackageTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.catalog = manifests(self.root)
        self.plan = plan()
        self.count = {}
        self.staging = self.root / "staging"
        self.staging.mkdir()
        self.feeds = {
            "target": self.root / "feed",
            "dependency": self.root / "dependencies",
            "consumer": self.root / "fixtures",
        }

    def modify(self, name, action):
        file = self.root / f"packaging/orm/{name}.json"
        doc = read_json(file)
        action(doc)
        write_json(file, doc)

    def graph(self, name):
        return Cohort(self.root, self.catalog, module(name), NUMBER)

    def command(self, argv, env):
        identity = env["NW_PACKAGE"]
        self.count[identity] = self.count.get(identity, 0) + 1
        deps = read_json(env["NW_DEPENDENCY_MANIFEST"])["packages"]
        feed = Path(env["NW_DEPENDENCY_FEED"])
        self.assertEqual({d["archive"] for d in deps}, {p.name for p in feed.iterdir()})
        pack_archive(self.root, env)

    def stage(self, name):
        graph = self.graph(name)
        records = job.stage_owned_dependencies(graph, self.feeds, self.staging, self.plan, HEAD, self.command)
        manifest = self.root / "consumer.json"
        write_json(manifest, job.consumer_manifest(graph, records))
        job.validate_consumer(manifest, graph, records, self.feeds, self.plan["inputs"], HEAD)
        return graph, records, manifest

    def test_eight_archive_cohort_and_fixture_overlap(self):
        graph, records, manifest = self.stage(SCHEMA)
        self.assertEqual(set(records), set(IDS))
        self.assertEqual(self.count, dict.fromkeys(IDS, 1))
        self.assertEqual({p.name for p in self.feeds["target"].iterdir()}, {f"{SCHEMA}.{NUMBER}.nupkg"})
        self.assertEqual(list(self.feeds["dependency"].iterdir()), [])
        self.assertEqual(graph.edges(SCHEMA), {})
        self.assertEqual(graph.edges(LITE), {name: NUMBER for name in [EXEC, GEN, PRE]})
        mysql = next(c for c in graph.contexts if c["id"] == "mysql")
        self.assertEqual(graph.closure(mysql["owned_roots"]), {MYSQL, EXEC, CORE, PRE, GEN})
        self.assertNotIn(PG, graph.closure(mysql["owned_roots"]))
        self.assertEqual(read_json(manifest)["role"], "consumer-fixtures")

    def test_tool_fixture_reuses_tested_archive_once(self):
        graph, records, _ = self.stage(PRE)
        self.assertEqual(self.count[PRE], 1)
        self.assertFalse((self.feeds["consumer"] / records[PRE]["archive"]).exists())
        self.assertEqual(records[PRE]["dependencies"], {})
        self.assertEqual(len(graph.dependencies), 0)

    def test_mutation_rejected_before_restore(self):
        graph, records, path = self.stage(GEN)
        original = read_json(path)
        for key, value in [
            ("version", "1.0.1"),
            ("source_commit", "f" * 40),
            ("inputs", "0" * 64),
            ("upload_archive_sha256", "4" * 64),
            ("archive", "../other.nupkg"),
            ("feed", "dependency"),
        ]:
            with self.subTest(key=key):
                changed = read_json(path)
                changed["packages"][0][key] = value
                write_json(path, changed)
                with self.assertRaises(ValueError):
                    job.validate_consumer(path, graph, records, self.feeds, self.plan["inputs"], HEAD)
                write_json(path, original)
        for field, value in [("role", "publish"), ("roots", []), ("contexts", []), ("other", "")]:
            write_json(path, original | {field: value})
            with self.assertRaises(ValueError):
                job.validate_consumer(path, graph, records, self.feeds, self.plan["inputs"], HEAD)
        write_json(path, original)
        extra = self.feeds["consumer"] / "unexpected.nupkg"
        extra.parent.chmod(0o755)
        extra.write_bytes(b"x")
        with self.assertRaises(ValueError):
            job.validate_consumer(path, graph, records, self.feeds, self.plan["inputs"], HEAD)
        extra.unlink()
        bad = self.feeds["consumer"] / records[LITE]["archive"]
        bad.chmod(0o644)
        with zipfile.ZipFile(bad, "a") as archive:
            archive.writestr("unexpected.dll", b"changed")
        with self.assertRaises(ValueError):
            job.validate_consumer(path, graph, records, self.feeds, self.plan["inputs"], HEAD)
        bad.unlink()
        with self.assertRaises(ValueError):
            job.validate_consumer(path, graph, records, self.feeds, self.plan["inputs"], HEAD)

    def test_exact_versions_and_real_cycles(self):
        self.modify(CORE, lambda m: m["ownedDependencies"].update({GEN: pin(GEN)}))
        self.modify(GEN, lambda m: m["ownedDependencies"].update({CORE: pin(CORE)}))
        with self.assertRaisesRegex(ValueError, "cycle"):
            self.graph(GEN)
        self.modify(CORE, lambda m: m["ownedDependencies"].clear())
        self.modify(GEN, lambda m: m["consumerDependencies"].update({GEN: pin(GEN)}))
        with self.assertRaisesRegex(ValueError, "own fixture"):
            self.graph(GEN)
        self.modify(GEN, lambda m: m["consumerDependencies"].pop(GEN))
        for number in ["1.*", "[1.0.0]", "latest", "(1.0.0,2.0.0)"]:
            self.modify(EXEC, lambda m: m["ownedDependencies"][CORE].update(version=number))
            with self.assertRaisesRegex(ValueError, "exact NuGet version"):
                self.graph(EXEC)
        self.modify(EXEC, lambda m: m["ownedDependencies"][CORE].update(version="1.2.0"))
        with self.assertRaisesRegex(ValueError, "Conflicting version"):
            self.graph(GEN)

    def test_reject_identity_collisions_and_unlisted_context(self):
        path = self.root / f"packaging/orm/{GEN}.json"
        original = path.read_bytes()
        path.write_text(path.read_text().replace(f'"{LITE}": {{', f'"{LITE.lower()}": {{}}, "{LITE}": {{'))
        with self.assertRaisesRegex(ValueError, "case-colliding"):
            self.graph(GEN)
        path.write_bytes(original)
        self.modify(GEN, lambda m: m["consumerContexts"][0]["owned_roots"].append(MYSQL))
        with self.assertRaises(ValueError):
            self.graph(GEN)

    def test_verify_published_source_and_exact_version_survive_staging(self):
        older = "1.0.0"
        old_commit = "c" * 40
        self.modify(EXEC, lambda m: m["ownedDependencies"][CORE].update(version=older))

        def registry_read(name, number, dest, work, root):
            self.assertEqual((name, number), (CORE, older))
            env = dict(
                NW_PACKAGE=name,
                NW_VERSION=number,
                NW_INPUTS=self.plan["inputs"][module(name)],
                NW_FEED=str(dest.parent),
            )
            pack_archive(root, env, commit=old_commit)

        with (
            patch.object(job, "published_archive", side_effect=registry_read),
            patch("orm_package_archives.historical_inputs", return_value=self.plan["inputs"]),
        ):
            graph, records, _ = self.stage(EXEC)
        self.assertEqual(records[CORE]["source_commit"], old_commit)
        self.assertEqual(records[CORE]["origin"], "published")
        self.assertEqual(records[EXEC]["dependencies"], {CORE: older})
        self.assertEqual(set(self.count), {EXEC})

    def test_nuspec_pins_hash_and_tool_assets(self):
        graph = self.graph(LITE)
        work = self.root / "bad"
        work.mkdir()
        for name, kwargs in [
            (LITE, {"override": {EXEC: NUMBER, GEN: NUMBER}}),
            (LITE, {"override": graph.edges(LITE) | {"Unreviewed": "1.0.0"}}),
            (LITE, {"override": graph.edges(LITE) | {PRE: "8.0.0"}}),
            (PRE, {"extra_files": {"lib/net11.0/Microsoft.CodeAnalysis.dll": b"leak"}}),
            (LITE, {"commit": "e" * 40}),
        ]:
            env = dict(
                NW_PACKAGE=name,
                NW_VERSION=NUMBER,
                NW_FEED=str(work),
                NW_INPUTS=self.plan["inputs"][module(name)],
            )
            path = pack_archive(self.root, env, **kwargs)
            with self.assertRaises(ValueError):
                inspect_archive(path, graph, name, env["NW_INPUTS"], HEAD)
            path.unlink()
        env = dict(NW_PACKAGE=LITE, NW_VERSION=NUMBER, NW_FEED=str(work), NW_INPUTS="0" * 64)
        path = pack_archive(self.root, env)
        with self.assertRaisesRegex(ValueError, "inputs"):
            inspect_archive(path, graph, LITE, self.plan["inputs"][module(LITE)], HEAD)
        path.unlink()
        path = pack_archive(self.root, env | {"NW_INPUTS": self.plan["inputs"][module(LITE)]})
        with zipfile.ZipFile(path) as archive:
            contents = {n: archive.read(n) for n in archive.namelist()}
        nuspec = LITE + ".nuspec"
        contents[nuspec] = contents[nuspec].replace(
            f'id="{GEN}"'.encode(), f'id="{GEN}" exclude="Build"'.encode()
        )
        with zipfile.ZipFile(path, "w") as archive:
            for n, v in contents.items():
                archive.writestr(n, v)
        with self.assertRaisesRegex(ValueError, "filtered"):
            inspect_archive(path, graph, LITE, self.plan["inputs"][module(LITE)], HEAD)

    def test_release_only_returns_target_and_ignores_fixture_roots(self):
        graph, records, _ = self.stage(GEN)
        record = dict(schema_version=1, packages=[records[GEN]])
        write_json(self.root / "release.json", record)
        paths = job.validate_release(self.root, self.catalog, self.root, module(GEN), self.plan, NUMBER, HEAD)
        self.assertEqual(set(paths), {GEN})
        write_json(self.root / "release.json", record | {"packages": [records[GEN], records[LITE]]})
        with self.assertRaises(ValueError):
            job.validate_release(self.root, self.catalog, self.root, module(GEN), self.plan, NUMBER, HEAD)

    def test_metadata_only_does_not_invoke_consumers(self):
        self.plan["module_metadata_only"] = [module(GEN)]
        record = job.run_job(
            self.root,
            self.staging,
            self.catalog,
            self.root,
            module(GEN),
            self.plan,
            NUMBER,
            HEAD,
            TREE,
            self.command,
        )
        self.assertEqual(set(self.count), {GEN})
        self.assertEqual([p["id"] for p in record["packages"]], [GEN])

    def test_consumer_failure_cleans_only_owned_staging(self):
        output = self.root / "artifacts/public"
        borrowed = self.root / "outside.nupkg"
        borrowed.write_bytes(b"borrowed")

        def git(*args):
            return HEAD.encode() if args[-1] == "HEAD" else TREE.encode()

        for failure in [subprocess.CalledProcessError(9, "consumer"), KeyboardInterrupt()]:

            def fail_consumer(argv, env):
                if "NW_CONSUMER_FEED" in env:
                    self.assertTrue(Path(env["NW_CONSUMER_FEED"]).is_dir())
                    raise failure
                self.command(argv, env)

            with self.assertRaises(type(failure)):
                job.execute(
                    output,
                    "pack",
                    self.catalog,
                    self.root,
                    module(GEN),
                    self.plan,
                    NUMBER,
                    git,
                    fail_consumer,
                )
            self.assertEqual(list(output.parent.iterdir()), [])
            self.assertEqual(borrowed.read_bytes(), b"borrowed")

    def test_provider_profile_hash_and_required_tool_inputs(self):
        graph, records, _ = self.stage(LITE)
        paths = {name: self.feeds[graph.role(name)] / item["archive"] for name, item in records.items()}
        entries = records[PRE]["unsigned_entries"]
        catalog_path = "tools/net11.0/any/catalog/profiles/sqlite-3.45.json"
        digest = entries[catalog_path]
        entries[catalog_path] = "f" * 64
        with self.assertRaisesRegex(ValueError, "profile catalogue"):
            verify_build_assets(paths, records)
        entries[catalog_path] = digest
        entries.pop(f"buildTransitive/{PRE}.targets")
        with self.assertRaisesRegex(ValueError, "transitive build assets"):
            verify_build_assets(paths, records)

    def test_identical_candidate_retry_revalidates_existing_output(self):
        output = self.root / "artifacts/public"
        self.plan["module_metadata_only"] = [module(GEN)]

        def git(*args):
            if args[0] == "status":
                return b""
            return HEAD.encode() if args[-1] == "HEAD" else TREE.encode()

        for i in range(2):
            job.execute(
                output, "pack", self.catalog, self.root, module(GEN), self.plan, NUMBER, git, self.command
            )
        (output / "release.json").write_text("{}")
        with self.assertRaisesRegex(ValueError, "Different release"):
            job.execute(
                output, "pack", self.catalog, self.root, module(GEN), self.plan, NUMBER, git, self.command
            )
        self.assertEqual(read_json(output / "release.json"), {})

    def test_sigterm_stops_owned_process_and_removes_private_feeds(self):
        import module_job

        started = self.root / "started"
        output = self.root / "artifacts/public"

        def command(argv, env):
            if "NW_CONSUMER_FEED" not in env:
                return self.command(argv, env)
            grandchild = """import os, pathlib, signal, sys, time
signal.signal(signal.SIGTERM, signal.SIG_IGN)
pathlib.Path(sys.argv[1]).write_text(str(os.getpid()))
time.sleep(120)
"""
            wrapper = (
                "import subprocess,sys; subprocess.run([sys.executable, '-c', sys.argv[1], sys.argv[2]])"
            )
            with patch.object(module_job, "GROUP_GRACE_SECONDS", 0.15):
                module_job.owned_command([sys.executable, "-c", wrapper, grandchild, str(started)], env)

        def run():
            job.execute(
                output,
                "pack",
                self.catalog,
                self.root,
                module(GEN),
                self.plan,
                NUMBER,
                lambda *args: HEAD.encode(),
                command,
            )

        proc = multiprocessing.get_context("fork").Process(target=run)
        proc.start()
        try:
            deadline = time.monotonic() + 10
            while not started.exists():
                if not proc.is_alive() or time.monotonic() >= deadline:
                    self.fail("Consumer process did not start")
                time.sleep(0.01)
            os.kill(proc.pid, signal.SIGTERM)
            proc.join(10)
            self.assertEqual(proc.exitcode, 128 + signal.SIGTERM)
            state = Path("/proc") / started.read_text() / "stat"
            # SIGKILL delivery to the orphan can finish after the group leader exits.
            deadline = time.monotonic() + 5
            while True:
                try:
                    process_state = state.read_text().split()[2]
                except FileNotFoundError:
                    break
                if process_state == "Z":
                    break
                if time.monotonic() >= deadline:
                    self.fail(f"Owned consumer is still running after cancellation (state {process_state})")
                time.sleep(0.01)
            self.assertEqual(list(output.parent.iterdir()), [])
        finally:
            if proc.is_alive():
                proc.kill()
                proc.join()

    def test_success_without_real_consumer_restore_is_rejected(self):
        def omit_receipt(argv, env):
            if "NW_CONTEXT_ASSETS" not in env:
                self.command(argv, env)

        with self.assertRaisesRegex(ValueError, "actual project.assets.json"):
            job.run_job(
                self.root,
                self.staging,
                self.catalog,
                self.root,
                module(CORE),
                self.plan,
                NUMBER,
                HEAD,
                TREE,
                omit_receipt,
            )

    def test_published_parent_keeps_its_historical_candidate_edges(self):
        old = "1.0.0"
        self.modify(LITE, lambda m: m["ownedDependencies"][EXEC].update(version=old))
        downloaded = []

        def registry_read(name, number, dest, work, root):
            downloaded.append((name, number))
            env = dict(
                NW_PACKAGE=name,
                NW_VERSION=number,
                NW_INPUTS=self.plan["inputs"][module(name)],
                NW_FEED=str(dest.parent),
            )
            pack_archive(root, env, commit="c" * 40)

        with (
            patch.object(job, "published_archive", side_effect=registry_read),
            patch("orm_package_archives.historical_inputs", return_value=self.plan["inputs"]),
        ):
            graph, records, _ = self.stage(LITE)
        self.assertEqual(downloaded, [(CORE, old), (EXEC, old)])
        self.assertEqual(records[EXEC]["dependencies"], {CORE: old})
        self.assertEqual(records[CORE]["origin"], "published")
        self.assertEqual(records[PRE]["version"], NUMBER)

    def test_family_metadata_must_be_unconditional_in_all_builds(self):
        valid = (
            '<Project><ItemGroup><KordaOrmProviderFamily Include="Sqlite" Family="Sqlite" '
            'ContractVersion="0.4.0"><ProfileCatalogHash>hash</ProfileCatalogHash>'
            "</KordaOrmProviderFamily></ItemGroup></Project>"
        )
        for xml in [
            valid.replace("<ItemGroup>", '<ItemGroup Condition="false">'),
            valid.replace('Include="Sqlite"', 'Include="Sqlite" Condition="true"'),
            valid.replace('Include="Sqlite"', 'Update="Sqlite"'),
            valid.replace('Include="Sqlite"', 'Remove="Sqlite"'),
            valid.replace('Include="Sqlite"', 'Include="$(unverified)"'),
            valid.replace("<ProfileCatalogHash>", '<ProfileCatalogHash Condition="false">'),
            valid.replace('Family="Sqlite"', 'Family="Sqlite" ProfileCatalogHash="other"'),
        ]:
            with self.subTest(xml=xml), self.assertRaises(ValueError):
                list(provider_metadata_items(ET.fromstring(xml), "provider.props"))
        self.assertEqual(
            list(provider_metadata_items(ET.fromstring(valid), "provider.props"))[0]["Family"], "Sqlite"
        )

    def test_publish_inventory_is_bound_to_the_actual_restored_project(self):
        import hashlib
        from orm_package_payload import verify_publishes

        traces = self.root / "publish-inventories"
        receipts = self.root / "receipts"
        traces.mkdir()
        receipts.mkdir()
        project = str(self.root / "Actual.csproj")
        write_json(receipts / "app.json", {"project": {"restore": {"projectPath": project}}})
        digest = hashlib.sha256((receipts / "app.json").read_bytes()).hexdigest()
        marker = traces / "build.assets"
        marker.write_text(digest)
        marker.with_suffix(".project").write_text(str(self.root / "Different.csproj"))
        for stage in ("copy", "publish", "native"):
            marker.with_suffix("." + stage).write_text("a" * 64 + ":/verified/Application.dll")
        contexts = [{"id": "app", "kind": "application"}]
        with self.assertRaisesRegex(ValueError, "Missing actual native publish"):
            verify_publishes(traces, receipts, contexts, {}, self.root / "cache")
        marker.with_suffix(".project").write_text(project)
        verify_publishes(traces, receipts, contexts, {}, self.root / "cache")
        marker.with_suffix(".native").unlink()
        with self.assertRaisesRegex(ValueError, "Missing actual native inventory"):
            verify_publishes(traces, receipts, contexts, {}, self.root / "cache")
