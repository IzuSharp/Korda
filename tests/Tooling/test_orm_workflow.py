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
from orm_test_plan import workflow_plan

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
            "versions": {}, "publication_stages": [[], [], []], "artifacts": {},
            "language_action_reasons": {"orm.language.api": [f"tests/Orm/LanguageExpansion/Case{i}.cs" for i in range(6000)]},
        }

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
        def record(path):
            received.append(entry.orm_checks(json.loads(path.read_text())))
        with patch.object(sys, "argv", ["verify.py"]), patch.object(entry, "verify", side_effect=record):
            entry.main()
        groups, modules = received[0]
        self.assertIn("orm.language.api", groups)
        self.assertIn("orm-language-expansion-tests", modules)

    def test_packages_remain_separate_from_test_groups(self):
        self.plan["build_scopes"].append("postgresql")
        self.plan["resources"]["postgresql"] = ["pg-server"]
        self.plan["module_packages"] = ["orm-package-core", "orm-package-schema"]
        self.plan["module_resources"].update({p: ["dotnet"] for p in self.plan["module_packages"]})
        schedule = workflow_plan(self.plan)
        self.assertEqual(schedule["build_scopes"], ["postgresql", "orm"])
        self.assertEqual(schedule["resources"]["postgresql"], ["pg-server"])
        self.assertEqual(schedule["module_packages"], self.plan["module_packages"])
        self.assertEqual(schedule["module_resources"], {p: ["dotnet"] for p in self.plan["module_packages"]})
        self.plan.update(build_scopes=[], modules=[])
        self.assertEqual(workflow_plan(self.plan)["build_scopes"], [])
