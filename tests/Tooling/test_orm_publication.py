from pathlib import Path
from contextlib import chdir, redirect_stdout
import io
import os
import json
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "eng/ci"))
from plan_run import main as run_event, require_checks
from publication import publication_stages, verify_owned_dependencies
from validate_public import compat


class PublicationTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.directory = Path(temp.name)
        self.identities = {
            "core": "Korda.Orm",
            "execution": "Korda.Orm.Execution",
            "tools": "Korda.Orm.Generators",
            "provider": "Korda.Orm.Sqlite",
            "sqlite": "Korda.Database.Sqlite",
        }
        self.edges = {
            "core": {},
            "execution": {"core": "candidate"},
            "tools": {},
            "provider": {"execution": "candidate", "tools": "candidate"},
        }
        self.graph = SimpleNamespace(packages=self.identities, modules={"sqlite": {}})
        for module in self.edges:
            self.graph.modules[module] = {"package_manifest": module + ".json"}
        self.write_manifests()
        self.plan = {
            "releases": [{"module": key, "database": key == "sqlite"} for key in sorted(self.identities)],
            "versions": dict.fromkeys(self.identities, "0.1.0-preview.1"),
        }
        self.env = {
            "event": "push",
            "repository": "IzuSharp/Korda",
            "ref": "refs/heads/main",
            "enabled": "true",
        }
        self.enterContext(patch("publication.load_catalog", return_value=self.graph))
        self.enterContext(patch("publication.ROOT", self.directory))

    def write_manifests(self):
        for module, edges in self.edges.items():
            data = {
                "ownedDependencies": {
                    self.identities[other]: {"module": other, "version": version}
                    for other, version in edges.items()
                },
                "consumerDependencies": {"provider": "candidate"},
            }
            (self.directory / (module + ".json")).write_text(json.dumps(data))

    def stages(self, **env):
        result = publication_stages(self.plan, **(self.env | env))
        return [[row["module"] for row in stage] for stage in result]

    def test_trusted_main_schedules_exact_dependencies_in_order(self):
        self.assertEqual(self.stages(), [["core", "sqlite", "tools"], ["execution"], ["provider"]])
        for changes in (
            {"event": "pull_request"},
            {"ref": "refs/heads/korda-orm"},
            {"event": "schedule"},
            {"repository": "other/Korda"},
            {"enabled": "false"},
        ):
            with self.subTest(changes=changes):
                self.assertEqual(self.stages(**changes), [[], [], []])
        self.plan["versions"]["execution"] = "0.1.0-preview.2"
        with self.assertRaisesRegex(ValueError, "cohort version"):
            self.stages()
        self.plan["releases"] = []
        self.assertEqual(self.stages(), [[], [], []])

    def test_exact_previously_published_edge_does_not_force_newer_core(self):
        self.edges["execution"]["core"] = "0.1.0-preview.5"
        self.plan["versions"]["core"] = "0.1.0-preview.6"
        self.write_manifests()
        self.assertEqual(self.stages(), [["core", "execution", "sqlite", "tools"], ["provider"], []])
        self.edges["core"]["provider"] = "candidate"
        self.edges["execution"]["core"] = "candidate"
        self.plan["versions"]["core"] = self.plan["versions"]["execution"]
        self.write_manifests()
        with self.assertRaisesRegex(ValueError, "cycle"):
            self.stages()

    def test_workflow_gates_all_waves_on_verify_and_trusted_main(self):
        ci = (ROOT / ".github/workflows/ci.yml").read_text()
        for stage, name in enumerate(("publish", "publish-execution", "publish-providers")):
            job = ci.split(f"\n  {name}:\n", 1)[1].split("\n  publish-", 1)[0]
            condition = " ".join(job.split("    if: >-\n")[1].split("    strategy:")[0].split())
            prerequisites = [
                "",
                "needs.publish.result == 'success' && ",
                "needs.publish.result == 'success' && needs.publish-execution.result == 'success' && ",
            ]
            self.assertEqual(
                condition,
                "!cancelled() && needs.verify.result == 'success' && github.event_name == 'push' && "
                "github.ref == 'refs/heads/main' && github.repository == 'IzuSharp/Korda' && "
                f"{prerequisites[stage]}fromJSON(needs.plan.outputs.plan).publication_stages[{stage}][0] != null && "
                "vars.NUGET_PUBLISH_ENABLED == 'true'",
            )
            self.assertIn(
                f"include: ${{{{ fromJSON(needs.plan.outputs.plan).publication_stages[{stage}] }}}}", job
            )
            self.assertIn("uses: ./.github/workflows/release.yml", job)
        self.assertIn("needs: [plan, verify, publish]", ci)
        self.assertIn("needs: [plan, verify, publish, publish-execution]", ci)
        release = (ROOT / ".github/workflows/release.yml").read_text()
        self.assertIn("name: ci-plan\n          path: artifacts", release)
        self.assertLess(release.index("name: ci-plan"), release.index("python3 eng/ci/validate_public.py"))
        self.assertNotIn("inputs.plan", release)
        self.assertLess(release.index("python3 eng/ci/publication.py"), release.index("NuGet/login@"))
        self.assertLess(release.index("NuGet/login@"), release.index("dotnet nuget push"))
        results = {
            name: {"result": result}
            for name, result in (
                ("plan", "success"),
                ("security", "failure"),
                ("modules", "success"),
                ("build", "skipped"),
            )
        }
        plan = {
            "build_scopes": [],
            "modules": ["example"],
            "module_packages": ["provider"],
            "public_checks": [],
            "candidates": ["provider"],
        }
        with self.assertRaisesRegex(ValueError, "security"):
            require_checks(plan, results, {"candidate-provider"})
        results["security"]["result"] = "success"
        with self.assertRaisesRegex(ValueError, "Missing verified package"):
            require_checks(plan, results, set())

    def test_real_git_events_reconcile_only_the_main_push(self):
        # Two real commits and GitHub's proposed two-parent merge use the production event adapter.
        repo = self.directory / "events"
        repo.mkdir()

        def git(*args, data=None):
            return subprocess.check_output(["git", *args], cwd=repo, text=True, input=data).strip()

        git("init", "-q", "-b", "main")
        git("config", "user.name", "Fixture")
        git("config", "user.email", "fixture@example.invalid")
        modules = repo / "eng/ci/modules"
        modules.mkdir(parents=True)
        (modules / "fixture.json").write_text(
            json.dumps(
                {
                    "ci": {"tests": ["eng/ci/"]},
                    "core": {
                        "sources": ["src/"],
                        "package": self.identities["core"],
                        "pack": ["dotnet", "pack"],
                        "consume": ["dotnet", "restore"],
                    },
                }
            )
        )
        source = repo / "src/fixture.cs"
        source.parent.mkdir()
        source.write_text("public class First {}")
        git("add", ".")
        git("commit", "-qm", "base")
        base = git("rev-parse", "HEAD")
        source.write_text("public class Second {}")
        git("add", ".")
        git("commit", "-qm", "candidate")
        head = git("rev-parse", "HEAD")
        proposed = git("commit-tree", "HEAD^{tree}", "-p", base, "-p", head, data="proposed merge")
        payload = self.directory / "event.json"
        payload.write_text(
            json.dumps({"before": base, "after": head, "pull_request": {"base": {"sha": base}}})
        )
        empty_registry = {"core": {"version": None, "inputs": None}}
        with (
            patch("catalog.ROOT", repo),
            patch("impact.public_heads", return_value=empty_registry) as registry,
        ):
            for event, ref, flag, sha, expected in (
                ("pull_request", "refs/pull/1/merge", "true", proposed, False),
                ("push", "refs/heads/korda-orm", "true", head, False),
                ("push", "refs/heads/main", "false", head, False),
                ("push", "refs/heads/main", "true", head, True),
            ):
                with self.subTest(event=event, ref=ref, flag=flag):
                    git("checkout", "-q", "--detach", sha)
                    env = {
                        "GITHUB_EVENT_PATH": str(payload),
                        "GITHUB_EVENT_NAME": event,
                        "GITHUB_REF": ref,
                        "GITHUB_REPOSITORY": "IzuSharp/Korda",
                        "NUGET_PUBLISH_ENABLED": flag,
                        "GITHUB_OUTPUT": str(self.directory / "output"),
                        "GITHUB_STEP_SUMMARY": str(self.directory / "summary"),
                    }
                    registry.reset_mock()
                    with chdir(repo), patch.dict(os.environ, env), redirect_stdout(io.StringIO()):
                        run_event()
                    result = json.loads((repo / "artifacts/plan.json").read_text())
                    self.assertEqual(result["module_packages"], ["core"])
                    self.assertEqual(any(result["publication_stages"]), expected)
                    route = json.loads((self.directory / "output").read_text().splitlines()[-1].removeprefix("plan="))
                    if expected:
                        self.assertEqual(route["publication_stages"], result["publication_stages"])
                        self.assertIn("core", result["inputs"])
                        for key in ("inputs", "payload_inputs", "module_metadata_only"):
                            self.assertIn(key, result)
                            self.assertNotIn(key, route)
                    self.assertEqual(registry.called, event == "push" and ref == "refs/heads/main")

    def test_prelogin_reads_exact_owned_archive_and_rejects_missing_or_changed_registry_bytes(self):
        # The test registry supplies real archive bytes. Only the external signer is replaced.
        import hashlib

        version = "0.1.0-preview.1"
        identity = self.identities["core"]
        folder = self.directory / "candidate"
        feed = folder / "dependencies"
        feed.mkdir(parents=True)
        archive = feed / f"{identity}.{version}.nupkg"

        def write(path, payload):
            with zipfile.ZipFile(path, "w") as out:
                out.writestr(
                    identity + ".nuspec",
                    f"<package><metadata><id>{identity}</id><version>{version}</version></metadata></package>",
                )
                out.writestr("lib/net11.0/fixture.txt", payload)

        write(archive, "accepted")
        item = {
            "id": identity,
            "version": version,
            "dependencies": {},
            "unsigned_entries": compat.package_entries(archive),
            "upload_archive_sha256": hashlib.sha256(archive.read_bytes()).hexdigest(),
            "source_commit": "1" * 40,
        }
        record = {"packages": [{"id": self.identities["execution"]}, item]}
        (folder / "release.json").write_text(json.dumps(record))
        # The pre-login check only reads this existing signature policy.
        policy = self.directory / "tests/Verification.Compatibility/signature-policy.json"
        policy.parent.mkdir(parents=True)
        policy.write_text("{}")
        registry = {(identity, version): archive.read_bytes()}

        def read(name, wanted):
            return registry[(name, wanted)]

        def verify(local, downloaded, expected, policy, logs):
            self.assertEqual(
                compat.package_payload(local, expected), compat.package_payload(downloaded, expected)
            )
            return {"verified": True}

        verify_owned_dependencies(folder, "execution", download=read, verify=verify)
        with self.assertRaises(KeyError):
            registry.clear()
            verify_owned_dependencies(folder, "execution", download=read, verify=verify)
        foreign = self.directory / "other.nupkg"
        write(foreign, "changed")
        registry[(identity, version)] = foreign.read_bytes()
        with self.assertRaisesRegex(Exception, "accepted unsigned entries"):
            verify_owned_dependencies(folder, "execution", download=read, verify=verify)
