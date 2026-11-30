"""Exercise the package-level workflow schedule and the direct ORM test entry point."""
import importlib.util
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "eng/ci"))
from catalog import load_catalog
from orm_test_plan import assign_orm_checks, workflow_plan
from plan_run import require_checks

spec = importlib.util.spec_from_file_location("orm_test_entry", ROOT / "tests/Orm/verify.py")
entry = importlib.util.module_from_spec(spec)
spec.loader.exec_module(entry)


class OrmWorkflowTests(unittest.TestCase):
    def setUp(self):
        self.plan = {
            "build_scopes": ["orm.language.api", "orm.language.scalar.mysql"],
            "resources": {"orm.language.api": ["dotnet"], "orm.language.scalar.mysql": ["dotnet", "native", "orm-mysql-server"]},
            "modules": ["orm-query", "orm-types"], "module_resources": {"orm-query": ["dotnet"], "orm-types": ["native"]},
            "public_checks": [], "candidates": [], "module_packages": [], "languages": ["csharp"],
            "versions": {}, "compose_from": {}, "publication_stages": [[], [], []], "artifacts": {},
            "language_action_reasons": {"orm.language.api": [f"tests/Orm/LanguageExpansion/Case{i}.cs" for i in range(6000)]},
        }

        self.catalog = load_catalog("HEAD")
        self.assign()

    def assign(self):
        selected = set(self.plan["modules"]) | {"orm-language-expansion-tests"}
        self.plan["orm_jobs"] = assign_orm_checks(self.plan, self.catalog, selected)

    def test_large_orm_plan_uses_one_scheduled_job_and_a_file(self):
        self.assertGreater(len(json.dumps(self.plan)), 131072)
        schedule = workflow_plan(self.plan)
        self.assertEqual(schedule["build_scopes"], ["orm"])
        self.assertEqual(schedule["modules"], [])
        self.assertEqual(schedule["resources"], {"orm": ["dotnet", "native", "orm-mysql-server"]})
        self.assertLess(len(json.dumps(schedule)), 4096)
        with tempfile.TemporaryDirectory() as work:
            path = Path(work) / "plan.json"
            path.write_text(json.dumps(self.plan))
            with patch.object(entry, "run") as call:
                entry.verify(path)
            self.assertEqual([c.args[2:] for c in call.call_args_list], [
                ("module-check", path, "orm-query"), ("module-check", path, "orm-types"),
                ("run", path, "orm.language.api"), ("run", path, "orm.language.scalar.mysql"),
            ])

    def test_direct_command_runs_the_package_even_on_a_clean_checkout(self):
        received = []
        def record(path, package):
            received.append(entry.orm_checks(json.loads(path.read_text()), package))
        with patch.object(sys, "argv", ["verify.py"]), patch.object(entry, "verify", side_effect=record):
            entry.main()
        groups, modules = received[0]
        self.assertIn("orm.language.api", groups)
        self.assertIn("orm-language-expansion-tests", modules)

    def test_enabled_packages_run_their_checks_and_pack_on_the_same_worker(self):
        core, execution = "orm-package-core", "orm-package-execution"
        self.catalog.packages.update({core: "Korda.Orm", execution: "Korda.Orm.Execution"})
        self.plan["modules"].append("orm-execution-core")
        self.plan["module_resources"].update({core: ["dotnet"], execution: ["dotnet"], "orm-execution-core": ["native"]})
        self.plan["module_packages"] = [core, execution]
        self.plan["compose_from"] = {core: ["orm-query"], execution: []}
        self.plan["artifacts"] = {"orm-query": "artifacts/query"}
        self.plan["build_scopes"].append("postgresql")
        self.plan["resources"]["postgresql"] = ["pg-server"]
        self.assign()
        schedule = workflow_plan(self.plan)
        self.assertEqual(schedule["build_scopes"], ["postgresql", core, execution])
        self.assertEqual(schedule["resources"], {
            "postgresql": ["pg-server"], core: ["dotnet", "native", "orm-mysql-server"], execution: ["dotnet", "native"],
        })
        self.assertEqual(schedule["build_packages"], [core, execution])
        self.assertEqual(schedule["module_packages"], [core, execution])
        self.assertEqual(schedule["module_package_jobs"], [])
        self.assertFalse(schedule["orm_outputs"])
        self.assertEqual(entry.orm_checks(self.plan, execution), ([], ["orm-execution-core"]))
        self.assertEqual(entry.orm_checks(self.plan, core), (self.plan["build_scopes"][:2], ["orm-query", "orm-types"]))
        results = {name: {"result": "success"} for name in ("plan", "security", "build")}
        results["modules"] = {"result": "skipped"}
        artifacts = {"candidate-" + p for p in [core, execution]}
        require_checks(schedule, results, artifacts)
        with self.assertRaisesRegex(ValueError, "Missing verified package"):
            require_checks(schedule, results, artifacts - {"candidate-" + execution})

        # The release allowlist and package fingerprints survive projection on a main push.
        self.plan.update(publication_stages=[[{"module": core}], [{"module": execution}], []],
                         inputs={core: "a", execution: "b"}, payload_inputs={}, module_metadata_only=[])
        release = workflow_plan(self.plan)
        for key in ("module_packages", "public_checks", "inputs", "versions", "payload_inputs", "module_metadata_only"):
            self.assertEqual(release[key], self.plan[key])

        # Test-only changes retain the package boundary and never produce a candidate.
        self.plan.update(module_packages=[], compose_from={}, artifacts={})
        self.assign()
        schedule = workflow_plan(self.plan)
        self.assertEqual(schedule["build_scopes"], ["postgresql", core, execution])
        self.assertEqual(schedule["build_packages"], [])

    def test_partially_enabled_packages_preserve_dormant_product_boundaries(self):
        core = "orm-package-core"
        self.catalog.packages[core] = "Korda.Orm"
        inactive = ["orm-execution-core", "orm-postgres-driver", "orm-generator"]
        self.plan["modules"].extend(inactive)
        self.plan["module_resources"].update({m: ["dotnet"] for m in inactive})
        self.plan["module_resources"]["orm-postgres-driver"] = ["orm-postgres-server"]
        self.assign()
        schedule = workflow_plan(self.plan)
        self.assertEqual(schedule["build_scopes"], ["orm", core])
        self.assertEqual(entry.orm_checks(self.plan, "orm"), ([], inactive))
        self.assertNotIn("orm-postgres-server", schedule["resources"][core])

    def test_non_orm_package_is_rejected_at_the_test_entry_point(self):
        self.plan["module_packages"] = ["unrelated"]
        with tempfile.TemporaryDirectory() as work:
            path = Path(work) / "plan.json"
            path.write_text(json.dumps(self.plan))
            with self.assertRaisesRegex(ValueError, "No selected ORM package"):
                entry.verify(path, "unrelated")

    def test_shared_internal_output_is_built_once_before_its_consumers(self):
        core, execution = "orm-package-core", "orm-package-execution"
        self.catalog.packages.update({core: "Korda.Orm", execution: "Korda.Orm.Execution"})
        self.plan["module_packages"] = [core, execution]
        self.plan["compose_from"] = {core: ["orm-query"], execution: ["orm-query"]}
        self.plan["artifacts"] = {"orm-query": "artifacts/query"}
        self.plan["module_resources"].update({core: ["dotnet"], execution: ["dotnet"]})
        self.assign()
        schedule = workflow_plan(self.plan)
        self.assertEqual(schedule["build_scopes"], ["orm"])
        self.assertEqual(schedule["module_packages"], [core, execution])
        self.assertEqual(schedule["module_package_jobs"], [core, execution])
        self.assertTrue(schedule["orm_outputs"])
        self.assertEqual(entry.orm_checks(self.plan, "orm"), ([], ["orm-query"]))
        self.assertEqual(entry.orm_checks(self.plan, core), (self.plan["build_scopes"], ["orm-types"]))
