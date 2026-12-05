"""Route real Git trees through the production plan and execute registered process arguments."""

import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "eng/ci"))
from modules.orm_language_servers import SERVER_SUITES
from modules.orm import FAMILIES, NATIVE, SAMPLE_CASES, recipes, sample_profiles
from fixtures.orm_routes import activate
from orm_test_plan import workflow_plan


def git(root, *args):
    return subprocess.check_output(
        [
            "git",
            "-c",
            "user.name=ORM CI Fixture",
            "-c",
            "user.email=ci@example.invalid",
            "-c",
            "core.hooksPath=/dev/null",
            *args,
        ],
        cwd=root,
        text=True,
    ).strip()


def actions(plan):
    return {step for group in plan["actions"].values() for step in group}


class OrmImpactTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory(prefix="korda-orm-ci-")
        cls.addClassCleanup(temp.cleanup)
        cls.repo = Path(temp.name) / "repo"
        git(ROOT, "clone", "--quiet", "--local", "--no-hardlinks", "--no-checkout", str(ROOT), str(cls.repo))
        git(cls.repo, "checkout", "--quiet", "--detach", git(ROOT, "rev-parse", "HEAD"))
        for name in (
            "catalog.py",
            "impact.py",
            "orm_test_plan.py",
            "facts.py",
            "database_plan.py",
            "worker.py",
            "modules/orm.py",
            "modules/orm_language.py",
            "modules/orm_language_servers.py",
            "modules/orm.json",
        ):
            shutil.copyfile(ROOT / "eng/ci" / name, cls.repo / "eng/ci" / name)
        cls.spec = activate(cls.repo)
        cls.registry = cls.repo / "eng/ci/modules/orm.json"
        for path in (
            "src/Orm/Providers/PostgreSql/SessionFactory.cs",
            "src/Orm/Execution/MultipleResults/BatchPlan.Results.cs",
        ):
            source = cls.repo / path
            source.parent.mkdir(parents=True, exist_ok=True)
            source.touch()
        # The real package harness is enabled by its delivery commit. This probe exercises its route in isolation.
        package_probe = cls.repo / "tests/Tooling/fixtures/orm_packages/verify.py"
        package_probe.parent.mkdir(parents=True, exist_ok=True)
        if not package_probe.is_file():
            package_probe.write_text(
                'raise SystemExit("Use the package staging fixture for archive verification")\n'
            )
        cls.spec["orm-packaging-tests"].update(
            run=["python3", "tests/Tooling/fixtures/orm_packages/verify.py"], resources=["dotnet", "native"]
        )
        cls.registry.write_text(json.dumps(cls.spec))
        git(cls.repo, "add", "-A")
        git(cls.repo, "commit", "--quiet", "--no-gpg-sign", "-m", "Register ORM process and package fixtures")
        cls.base = git(cls.repo, "rev-parse", "HEAD")
        subprocess.run([sys.executable, "eng/ci/worker.py", "check-index"], cwd=cls.repo, check=True)

    def setUp(self):
        git(self.repo, "checkout", "--quiet", "--force", "--detach", self.base)

    def commit(self, *paths):
        for path in paths:
            target = self.repo / path
            target.parent.mkdir(parents=True, exist_ok=True)
            with target.open("a", encoding="utf-8") as out:
                out.write("\n")
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "--quiet", "--no-gpg-sign", "-m", "Change routing fixture inputs")

    def output(self, *args, check=True):
        return subprocess.run(
            [sys.executable, "eng/ci/impact.py", *args],
            cwd=self.repo,
            capture_output=True,
            text=True,
            check=check,
        )

    def plan(self, *paths):
        self.commit(*paths)
        return json.loads(self.output("HEAD^").stdout)

    def profile(self, plan, family):
        expected = {r for r in FAMILIES[family][2] if r.startswith("orm-")}
        actual = {r for group in plan["resources"].values() for r in group if r.startswith("orm-")}
        self.assertEqual(actual, expected)

    def no_legacy(self, plan):
        self.assertEqual(plan["packages"], [])
        self.assertTrue(all(m.startswith("orm-") for m in plan["modules"] + plan["module_packages"]))
        self.assertTrue(all(a.startswith("orm.") for a in actions(plan)))

    def test_dto_mapping_sources_select_the_frontend_that_compiles_them(self):
        for path in (
            "src/Orm/Generation/Analysis/RowPlanBuilder.cs",
            "src/Orm/Generation/Analysis/TerminalMappingAnalyzer.cs",
            "src/Orm/Generation/Discovery/ResultUsageDiscovery.cs",
            "src/Orm/Generation/Emission/RegistrationWriter.cs",
        ):
            with self.subTest(path=path):
                p = self.plan(path)
                self.assertIn("orm-generator", p["modules"])
                self.assertEqual("orm.precompile.frontend.binding" in actions(p), "/Emission/" not in path)
                self.no_legacy(p)

    def test_nested_mapping_fixture_selects_its_native_consumer(self):
        module = "orm-nested-mapping-tests"
        for path, expected in (
            ("tests/Orm/Nested/Rendering/GeneratedReadChecks.cs", {module}),
            ("tests/Orm/Generation/Mappings/MappingServices.cs", {module, "orm-generator", "orm-nested-mariadb-tests"}),
            ("tests/Orm/Nested/Rendering/Rules.cs", {module, "orm-nested-mariadb-tests"}),
            ("tests/Orm/Nested/MariaDb/Program.cs", {"orm-nested-mariadb-tests"}),
            ("tests/Orm/Nested/BudgetTests.cs", {"orm-nested"}),
        ):
            with self.subTest(path=path):
                plan = self.plan(path)
                self.assertEqual(set(plan["modules"]), expected)
                self.assertFalse(plan["module_packages"] or plan["packages"] or actions(plan))
                self.assertFalse(plan["resources"])
                if "orm-nested-mariadb-tests" in expected:
                    self.assertEqual(set(plan["module_resources"]["orm-nested-mariadb-tests"]), {"dotnet", "native", "orm-mariadb-server"})
                if module in expected:
                    self.assertEqual(set(plan["module_resources"][module]), {"dotnet", "native"})

    def test_docs_and_benchmark(self):
        for path in [
            "docs/orm/guide.md",
            "docs/orm/research/evidence.md",
            "samples/orm/01-render-only/README.md",
        ]:
            with self.subTest(path=path):
                p = self.plan(path)
                self.assertEqual((p["modules"], p["module_packages"], actions(p)), ([], [], set()))
        p = self.plan("benchmarks/Orm/run.py")
        self.assertEqual(p["modules"], ["orm-performance"])
        argv = self.spec["orm-performance"]["run"]
        self.assertEqual(argv[argv.index("--mode") + 1], "smoke")
        self.assertFalse(actions(p))

    def test_postgres_tool_build_rechecks_only_its_orm_driver(self):
        plan = self.plan("tests/Orm/Providers/PostgreSql/prepare_contrib.py")
        self.assertEqual(actions(plan), {"orm.postgres.driver"})
        self.assertFalse(plan["packages"] or plan["module_packages"])
        self.assertIn("orm-postgres-server", plan["resources"]["orm.postgres.driver"])

    def test_provider_ownership_and_family_services(self):
        p = self.plan("tests/Orm/Providers/PostgreSql/Fixture.cs")
        self.assertEqual(actions(p), {"orm.postgres.driver"})
        self.assertFalse(p["module_packages"])
        self.profile(p, "postgres")
        p = self.plan("src/Orm/Providers/PostgreSql/SessionFactory.cs")
        self.assertNotIn("orm-performance", p["modules"])
        self.assertIn("orm.postgres.integration", actions(p))
        self.assertIn("orm-package-schema-tool", p["module_packages"])
        self.assertIn("orm-package-postgres", p["module_packages"])
        self.assertNotIn("orm-package-sqlite", p["module_packages"])
        self.assertNotIn("orm.mysql.driver", actions(p))
        self.assertIn("orm.postgres.acquire", actions(p))
        self.assertNotIn("orm.mysql.acquire", actions(p))
        self.assertNotIn("orm.mariadb.acquire", actions(p))
        self.profile(p, "postgres")
        self.no_legacy(p)
        for path in (
            "src/Orm/SchemaTool/Program.cs",
            "src/Orm/SchemaTool/Korda.Orm.SchemaTool.csproj",
            "tests/Orm/SchemaTool/check.sh",
        ):
            with self.subTest(path=path):
                p = self.plan(path)
                self.assertTrue({f"orm.{family}.acquire" for family in FAMILIES} <= actions(p))
                self.assertIn("orm.schema.offline", actions(p))
        p = self.plan("src/Orm/SchemaTool/Commands/GenerateCommand.cs")
        self.assertIn("orm.precompile.build.schema-staging", actions(p))
        p = self.plan("tests/Orm/SchemaTool/offline.py")
        self.assertNotIn("orm.precompile.build.schema-staging", actions(p))
        self.assertEqual(actions(p), {"orm.schema.offline"})
        self.assertFalse(p["module_packages"])
        p = self.plan("tests/Orm/SchemaTool/live.py")
        self.assertEqual(actions(p), {f"orm.{family}.acquire" for family in FAMILIES})
        self.assertFalse(p["module_packages"])
        p = self.plan("tests/Orm/SchemaTool/PostgreSql/Acquire.cs")
        self.assertEqual(actions(p), {"orm.postgres.acquire"})
        self.profile(p, "postgres")
        p = self.plan("tests/Orm/Providers/MySql/Common.cs")
        self.assertEqual(actions(p), {"orm.mysql.driver", "orm.mariadb.driver"})
        for family, folder in [("mysql", "MySql"), ("mariadb", "MariaDb")]:
            p = self.plan(f"tests/Orm/Providers/MySql/{folder}/Case.cs")
            self.assertEqual(actions(p), {f"orm.{family}.driver"})
            self.profile(p, family)

    def test_reused_consumer_fixtures_select_only_their_test_suites(self):
        for path, module in [
            ("tests/Orm/Contracts/ValueChecks.cs", "orm-types"),
            ("tests/Orm/Contracts/Surface.Reference/Language/Operators.cs", "orm-types"),
            ("tests/Orm/Contracts/Surface.Reference/Consumer/Negative/TypedInsertWrongField.cs", "orm-dml"),
        ]:
            with self.subTest(path=path):
                p = self.plan(path)
                self.assertEqual(set(p["modules"]), {"orm-foundation-tests", module})
                self.assertFalse(p["module_packages"] or p["packages"] or actions(p))
                self.assertEqual(set(p["module_resources"][module]), {"dotnet", "native"})

    def test_foundation_and_shared_inputs(self):
        paths = [
            "src/Orm/Compiler/Model/CompiledSitePlan.cs",
            "src/Orm/Precompile.Build/Protocol/CompilerRequest.cs",
            "src/Orm/Language/Semantics/SqlSemanticBuilder.cs",
            "tests/Orm/Contracts/Program.cs",
        ]
        for changed in [[s] for s in paths] + [paths]:
            with self.subTest(changed=changed):
                p = self.plan(*changed)
                self.assertEqual(p["modules"].count("orm-foundation-tests"), 1)
                self.no_legacy(p)
                if changed == [paths[-1]]:
                    self.assertEqual(p["modules"], ["orm-foundation-tests"])
                    self.assertFalse(actions(p) or p["module_packages"])
        p = self.plan("src/Orm/Contracts/Identity.cs")
        self.assertIn("orm-generator", p["modules"])
        self.assertEqual(set(p["module_packages"]), {n for n in self.spec if n.startswith("orm-package-")})
        for path in ["global.json", "Directory.Build.props", "NuGet.Config"]:
            with self.subTest(path=path):
                p = self.plan(path)
                self.assertIn("orm-foundation-tests", p["modules"])
                self.assertIn("orm-package-core", p["module_packages"])
                self.assertCountEqual(p["packages"], ["postgresql", "sqlite"])
        sln = self.repo / "Korda.slnx"
        sln.write_text(
            sln.read_text().replace('    <Project Path="src/Orm/Types/Korda.Orm.Types.csproj" />\n', "")
        )
        p = self.plan()
        self.assertIn("orm-foundation-tests", p["modules"])
        self.assertFalse(p["packages"])
        p = self.plan("tests/Tooling/test_planner.py")
        self.assertNotIn("orm-packaging-tests", p["modules"])
        for path in [
            "eng/ci/module_job.py",
            "eng/ci/orm_package_restore.py",
            "eng/ci/orm_package_payload.py",
            "eng/ci/orm_package_payload.targets",
            "eng/ci/validate_public.py",
            "tests/Tooling/fixtures/orm_packages/Consumer.cs",
        ]:
            with self.subTest(path=path):
                self.assertIn("orm-packaging-tests", self.plan(path)["modules"])

    def test_renames_multicommit_and_invalid_graphs(self):
        old = "src/Orm/Providers/PostgreSql/SessionFactory.cs"
        new = "src/Orm/Providers/Sqlite/Transferred.cs"
        git(self.repo, "mv", old, new)
        self.commit()
        self.commit("src/Orm/Dialects/MySql/Profile.cs")
        p = json.loads(self.output(self.base).stdout)
        self.assertEqual(p["reasons"]["orm-postgres-driver"], [old])
        self.assertEqual(p["reasons"]["orm-sqlite-driver"], [new])
        self.assertIn("orm-mysql-dialect", p["reasons"])
        self.assertEqual(len(p["modules"]), len(set(p["modules"])))
        p = self.plan("tests/Orm/RawSql/Native/MySqlFamily/NetworkChecks.cs")
        self.assertEqual(actions(p), {"orm.rawsql.mysql.native", "orm.rawsql.mariadb.native"})
        self.assertFalse(p["module_packages"])
        p = self.plan("src/Orm/Execution/MultipleResults/BatchPlan.Results.cs")
        self.assertIn("orm-multiresult", p["reasons"])
        git(self.repo, "rm", "--quiet", "src/Orm/Execution/MultipleResults/BatchPlan.Results.cs")
        self.commit()
        result = self.output("HEAD^", check=False)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("deleted explicitly registered source", result.stderr)
        spec = json.loads(self.registry.read_bytes())
        spec["orm-multiresult"]["sources"].remove("src/Orm/Execution/MultipleResults/BatchPlan.Results.cs")
        self.registry.write_text(json.dumps(spec))
        self.commit()
        repaired = json.loads(self.output("HEAD~2").stdout)
        self.assertIn("orm-multiresult", repaired["reasons"])
        self.assertIn("orm.multiresult.contracts.native", actions(repaired))
        for kind, expected in [
            ("project", "missing referenced project"),
            ("fixture-ref", "missing referenced project"),
            ("solution", "missing referenced project"),
            ("identity", "registered package identity"),
            ("unknown", "Unregistered CI path"),
            ("ambiguous", "Ambiguous ownership"),
            ("cycle", "Invalid module dependency"),
            ("stale", "Invalid CI action"),
        ]:
            with self.subTest(kind=kind):
                self.setUp()
                spec = json.loads(self.registry.read_bytes())
                if kind == "project":
                    git(self.repo, "rm", "--quiet", "src/Orm/Contracts/Korda.Orm.Contracts.csproj")
                elif kind == "fixture-ref":
                    fixture = self.repo / "tests/Orm/Contracts/Bad.csproj"
                    fixture.write_text(
                        '<Project><ItemGroup><ProjectReference Include="missing.csproj" /></ItemGroup></Project>'
                    )
                elif kind == "solution":
                    sln = self.repo / "Korda.slnx"
                    sln.write_text(
                        sln.read_text().replace(
                            "</Solution>", '<Project Path="tests/Orm/Gone.csproj" /></Solution>'
                        )
                    )
                elif kind == "identity":
                    manifest = self.repo / "packaging/orm/Korda.Orm.json"
                    data = json.loads(manifest.read_text())
                    data["module"] = "orm-package-wrong"
                    manifest.write_text(json.dumps(data))
                elif kind == "unknown":
                    (self.repo / "src/Orm/unregistered.cs").touch()
                elif kind == "ambiguous":
                    spec["orm-types"]["sources"].append("src/Orm/Contracts/")
                elif kind == "cycle":
                    spec["orm-contracts"]["depends"] = ["orm-types"]
                else:
                    spec["orm-types"]["checks"] = ["orm.no-such-check"]
                self.registry.write_text(json.dumps(spec))
                self.commit()
                result = self.output("HEAD^", check=False)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn(expected, result.stderr)

    def test_language_compiler_and_linked_sources(self):
        p = self.plan("src/Orm/Language/Dml/Mutation.cs")
        self.assertIn("orm-dml", p["modules"])
        self.assertNotIn("orm-query", p["modules"])
        p = self.plan("src/Orm/Language/Korda.Orm.Language.csproj")
        self.assertTrue(
            {"orm-query", "orm-expressions", "orm-dml", "orm-relational", "orm-language-expansion"}
            <= set(p["modules"])
        )
        p = self.plan("src/Orm/Language/Catalog/Operation.cs")
        self.assertTrue({"orm-language-expansion", "orm-language-expansion-tests"} <= set(p["modules"]))
        self.assertTrue({"orm-package-core", "orm-package-precompile"} <= set(p["module_packages"]))
        for path in ["src/Orm/Schema/Model/Schema.cs", "src/Orm/Generation/Emission/SchemaSourceEmitter.cs"]:
            p = self.plan(path)
            self.assertIn("orm-generator", p["modules"])
            self.assertIn("orm.schema.offline", actions(p))
            self.assertIn("orm.precompile.build.schema-staging", actions(p))
        p = self.plan("src/Orm/Generation/Korda.Orm.Generators.csproj")
        self.assertTrue({"orm-package-generator", "orm-package-precompile"} <= set(p["module_packages"]))
        p = self.plan("src/Orm/Compiler/Emission/Emitter.cs")
        self.assertIn("orm-precompile-emit", p["modules"])
        self.assertIn("orm.precompile.build.incremental", actions(p))
        self.assertNotIn("orm.precompile.frontend.binding", actions(p))
        p = self.plan("src/Orm/Compiler/Korda.Orm.Compiler.csproj")
        self.assertIn("orm.precompile.frontend.binding", actions(p))
        self.assertIn("orm.precompile.coverage", actions(p))
        p = self.plan("src/Orm/Precompile.Build/Protocol/CompilerRequest.cs")
        self.assertIn("orm.precompile.verify.build", actions(p))
        self.assertIn("orm-package-precompile", p["module_packages"])
        p = self.plan("src/Orm/Precompile.Build/buildTransitive/Korda.Orm.Precompile.targets")
        self.assertIn("orm.precompile.build.failures", actions(p))
        self.assertNotIn("orm.precompile.frontend.binding", actions(p))
        p = self.plan("tests/Orm/Precompile/Coverage/Names.cs")
        self.assertEqual(actions(p), {"orm.precompile.coverage"})
        self.assertEqual(p["resources"]["orm.precompile.coverage"], ["dotnet"])
        for name in ("IntegerCaptures.json", "fixed_row_fields.py", "fixed_row_comparisons.py"):
            path = "tests/Orm/Precompile/Corpus/" + name
            p = self.plan(path)
            self.assertEqual(p["reasons"]["orm-precompile-coverage"], [path])
            self.assertIn("orm.precompile.coverage", actions(p))
            self.assertEqual(p["module_packages"], [])
            self.no_legacy(p)
        p = self.plan("tests/Orm/Precompile/Corpus/case.json")
        self.assertNotIn("orm-precompile-coverage", p["reasons"])
        self.assertIn("orm.precompile.coverage", actions(p))
        self.assertTrue({f"orm.precompile.{f}.native" for f in FAMILIES} <= actions(p))

    def test_document_policy_admission_routes_only_to_coverage(self):
        path = "tests/Orm/Precompile/Corpus/document_path_admission.py"
        plan = self.plan(path)
        self.assertEqual(plan["reasons"]["orm-precompile-coverage"], [path])
        self.assertEqual(actions(plan), {"orm.precompile.coverage"})
        self.assertEqual(plan["resources"]["orm.precompile.coverage"], ["dotnet"])
        self.assertFalse(plan["module_packages"])
        self.no_legacy(plan)

    def test_document_path_policy_corpus_selects_frontend(self):
        for name in ("DocumentPathPolicyChecks.cs.txt", "DocumentPathPolicyProgram.cs.txt",
                     "document_path_policies.py", "document_path_policy_profiles.py"):
            path = "tests/Orm/Precompile/Corpus/" + name
            with self.subTest(path=path):
                plan = self.plan(path)
                self.assertEqual(plan["reasons"]["orm-precompile-frontend"], [path])
                self.assertIn("orm-precompile-frontend", plan["modules"])
                self.assertFalse(plan["module_packages"])
                self.no_legacy(plan)

    def test_precompile_build_fixture_ownership(self):
        for directory, selector in [("Integrated", "native"), ("SchemaIntegration", "schema-staging"),
                                    ("Outputs", "failures"), ("Request", "protocol")]:
            with self.subTest(directory=directory):
                p = self.plan(f"tests/Orm/Precompile/Build/{directory}/case.cs")
                action = "orm.precompile.build." + selector
                self.assertEqual(actions(p), {action})
                self.assertFalse(p["module_packages"])
                self.assertEqual(p["resources"][action], ["dotnet", "native"] if selector == "native" else ["dotnet"])

    def test_expansion_fixture_and_family_selection(self):
        plan = self.plan("tests/Orm/LanguageExpansion/Templates/Program.cs")
        self.assertEqual(plan["modules"], ["orm-language-expansion-tests"])
        self.assertEqual(actions(plan), {"orm.language.templates"})
        self.assertEqual(plan["module_resources"]["orm-language-expansion-tests"], [])
        self.assertEqual(plan["resources"]["orm.language.templates"], sorted(NATIVE))
        self.assertFalse(plan["module_packages"] or plan["packages"])
        path = "src/Orm/Language/Catalog/operations/E01.json"
        plan = self.plan(path, "src/Orm/Language/Extended/Scalar/Sql.E01.cs")
        self.assertEqual({a for a in actions(plan) if a.startswith("orm.language.")},
                         {"orm.language.api", "orm.language.scalar", "orm.language.scalar.postgres",
                          "orm.language.scalar.mysql", "orm.language.scalar.mariadb"})
        self.assertIn(path, plan["language_action_reasons"]["orm.language.scalar"])
        self.no_legacy(plan)

    def test_expansion_shared_row_and_series_consumers(self):
        for path, required in [
            ("src/Orm/Rendering/Expansion/RecursiveSeriesWriter.cs", {"tables", "nested", "lowering"}),
            ("src/Orm/Language/Catalog/operations/N01.json", {"api", "nested", "rows", "lowering", "nested.mysql", "nested.mariadb"}),
            ("src/Orm/Language/Catalog/operations/M02.json", {"api", "update", "insert"}),
            ("src/Orm/Language/Catalog/operations/E07.json", {"api", "aggregates", "atoms", "operands",
                                                                      "aggregates.postgres", "aggregates.mysql", "aggregates.mariadb"}),
        ]:
            with self.subTest(path=path):
                plan = self.plan(path)
                suites = {step.removeprefix("orm.language.") for step in actions(plan) if step.startswith("orm.language.")}
                self.assertEqual(suites, required)
                self.assertTrue(all(path in plan["language_action_reasons"]["orm.language." + name] for name in required))

    def test_expansion_profile_only_change_routes_the_actual_operation(self):
        path = "src/Orm/Language/Catalog/profiles/postgresql-18.json"
        file = self.repo / path
        profile = json.loads(file.read_text())
        next(row for row in profile["Entries"] if row["OperationId"] == "arithmetic.add")["ReasonId"] = "fixture"
        file.write_text(json.dumps(profile))
        plan = self.plan(path, "src/Orm/Language/Extended/ExpansionCatalog.cs", "src/Orm/Language/Catalog/catalog.json")
        self.assertEqual({a for a in actions(plan) if a.startswith("orm.language.")}, {"orm.language.scalar"})
        self.assertEqual(plan["language_action_reasons"]["orm.language.scalar"], [path])
        self.assertEqual(plan["resources"]["orm.language.scalar"], sorted(NATIVE))

    def test_aggregate_profile_change_starts_only_its_database(self):
        path = "src/Orm/Language/Catalog/profiles/mariadb-11.8.json"
        target = self.repo / path
        profile = json.loads(target.read_text())
        next(row for row in profile["Entries"] if row["OperationId"] == "aggregate.corr")["ReasonId"] = "fixture"
        target.write_text(json.dumps(profile))
        plan = self.plan(path)
        self.assertEqual({a for a in actions(plan) if a.startswith("orm.language.")},
                         {"orm.language.aggregates", "orm.language.aggregates.mariadb", "orm.language.operands"})
        self.assertEqual(set(plan["resources"]["orm.language.aggregates.mariadb"]), set(FAMILIES["mariadb"][2]))
        self.assertEqual(plan["language_action_reasons"]["orm.language.aggregates.mariadb"], [path])

    def test_values_wire_routes_only_the_selected_server(self):
        for profile, server in (("mysql-8.4", "mysql"), ("mariadb-11.8", "mariadb"),
                                ("postgresql-18", "postgres"), ("sqlite-3.45", None)):
            with self.subTest(profile=profile):
                path = f"src/Orm/Language/Catalog/profiles/{profile}.json"
                file = self.repo / path
                data = json.loads(file.read_text())
                row = next(r for r in data["Entries"] if r["OperationId"] == "relation.values" and r["AvailabilityId"] == "int16")
                row["RequiredCodecIds"] = ["fixture.checked"]
                file.write_text(json.dumps(data))
                plan = self.plan(path)
                suites = {key for key in actions(plan) if key.startswith("orm.language.tables.")}
                self.assertEqual(suites, {"orm.language.tables." + server} if server else set())
                if server:
                    self.assertEqual(set(plan["resources"][suites.pop()]), set(FAMILIES[server][2]))

    def test_q03_changes_select_only_values_wire_consumers(self):
        path = "src/Orm/Language/Catalog/operations/Q03.json"
        file = self.repo / path
        family = json.loads(file.read_text())
        for op, expected in (("relation.values", True), ("relation.rowid", False)):
            with self.subTest(op=op):
                next(row for row in family["Operations"] if row["OperationId"] == op)["NullRule"] += " changed"
                file.write_text(json.dumps(family))
                suites = {a for a in actions(self.plan(path)) if a.startswith("orm.language.tables.")}
                self.assertEqual(suites, {"orm.language.tables." + family for family in ("mysql", "mariadb", "postgres")} if expected else set())

    def test_only_postgres_atomic_ddl_and_constraint_owners_select_their_service(self):
        for family, operation, physical in (
            ("D01", "d01.create-table-element-list.table-elements", True),
            ("D08", "public.d08.comment.constraint", True),
            ("D01", "d01.entry.truncate", False),
        ):
            with self.subTest(operation=operation):
                self.setUp()
                path = f"src/Orm/Language/Catalog/operations/{family}.json"
                target = self.repo / path
                document = json.loads(target.read_text())
                row = next(row for row in document["Operations"] if row["OperationId"] == operation)
                row["NullRule"] += " changed"
                target.write_text(json.dumps(document))
                self.assertEqual("orm.language.ddl.postgres" in actions(self.plan(path)), physical)

    def test_only_physically_replayed_atom_declarations_select_servers(self):
        path = "src/Orm/Language/Catalog/operations/A01.json"
        target = self.repo / path
        for operation, expected in [
            ("metadata.collation.getname", set()),
            ("atom.a01.field.position", {"atoms.mysql", "atoms.mariadb", "atoms.postgres"}),
        ]:
            with self.subTest(operation=operation):
                self.setUp()
                document = json.loads(target.read_text())
                next(row for row in document["Operations"] if row["OperationId"] == operation)["TypeRule"] += " changed"
                target.write_text(json.dumps(document))
                plan = self.plan(path)
                servers = {a.removeprefix("orm.language.") for a in actions(plan)
                           if a.startswith("orm.language.") and a.count(".") == 3}
                self.assertEqual(servers, expected)

    def test_field_position_capability_runs_only_its_server(self):
        path = "src/Orm/Language/Catalog/profiles/mysql-8.4.json"
        target = self.repo / path
        profile = json.loads(target.read_text())
        next(row for row in profile["Entries"] if row["OperationId"] == "atom.a01.field.position")["ReasonId"] = "fixture"
        target.write_text(json.dumps(profile))
        plan = self.plan(path)
        servers = {a for a in actions(plan) if a.startswith("orm.language.") and a.count(".") == 3}
        self.assertEqual(servers, {"orm.language.atoms.mysql"})
        self.assertEqual(set(plan["resources"]["orm.language.atoms.mysql"]), set(FAMILIES["mysql"][2]))

    def test_mysql_json_value_profile_routes_prepared_fixture(self):
        path = "src/Orm/Language/Catalog/profiles/mysql-8.4.json"
        target = self.repo / path
        profile = json.loads(target.read_text())
        row = next(row for row in profile["Entries"] if row["AvailabilityId"] == "mysql.json-value.parameter-path")
        row["ReasonId"] = "changed-path-reason"
        target.write_text(json.dumps(profile))
        plan = self.plan(path)
        self.assertEqual({a for a in actions(plan) if a.startswith("orm.language.")},
                         {"orm.language.documents", "orm.language.documents.mysql"})
        self.assertEqual(set(plan["resources"]["orm.language.documents.mysql"]), set(FAMILIES["mysql"][2]))
        self.assertEqual(plan["language_action_reasons"]["orm.language.documents.mysql"], [path])

    def test_document_path_profile_routes_its_own_service(self):
        for ruleset, engine in (("mysql-8.4", "mysql"), ("mariadb-11.8", "mariadb")):
            with self.subTest(engine=engine):
                path = f"src/Orm/Language/Catalog/profiles/{ruleset}.json"
                target = self.repo / path
                profile = json.loads(target.read_text())
                row = next(r for r in profile["Entries"] if r["OperationId"] == "document.json-value" and
                           r["AvailabilityId"] == "json-value.singular-path.scalar-json")
                row["ValidatorIds"].append("changed-path-condition")
                target.write_text(json.dumps(profile))
                plan = self.plan(path)
                group = "orm.language.documents." + engine
                self.assertEqual({a for a in actions(plan) if a.startswith("orm.language.")}, {"orm.language.documents", group})
                self.assertEqual(sum(group in job["groups"] for job in plan["orm_jobs"].values()), 1)
                self.assertEqual(set(plan["resources"][group]), set(FAMILIES[engine][2]))

    def test_expansion_rename_runs_both_fixtures_across_commits(self):
        source = "tests/Orm/LanguageExpansion/Atoms/Program.cs"
        target = "tests/Orm/LanguageExpansion/Rows/RenamedCase.cs"
        git(self.repo, "mv", source, target)
        self.commit(target)
        self.commit("tests/Orm/LanguageExpansion/Rows/Program.cs")
        plan = json.loads(self.output(self.base).stdout)
        self.assertEqual(actions(plan), {"orm.language.atoms", "orm.language.rows", "orm.language.atoms.postgres",
                                         "orm.language.atoms.mysql", "orm.language.atoms.mariadb"})
        self.assertIn(source, plan["language_action_reasons"]["orm.language.atoms"])
        self.assertIn(target, plan["language_action_reasons"]["orm.language.rows"])
        self.no_legacy(plan)

    def test_dedicated_language_fixtures_start_only_their_servers(self):
        user = "tests/Orm/LanguageExpansion/"
        for paths, jobs in [
            ([user+"Declared/server_cases.py", user+"Declared/DeclaredDdlCases.cs"],
             {"declared.mysql", "declared.mariadb", "declared.postgres"}),
            (["tests/Orm/Rendering/Program.cs"], {"declared.mysql", "declared.mariadb", "declared.postgres"}),
            (["tests/Orm/Rendering/verify.py"], set()),
            (["src/Orm/Rendering/Expansion/SqlFragmentWriter.cs"],
             {"templates", "declared.mysql", "declared.mariadb", "declared.postgres"}),
            ([user+"Ddl/server_cases.py"], {"ddl.postgres"}),
            ([user+"Ddl/CapabilityCases.Table.cs"], {"ddl", "ddl.postgres"}),
            (["src/Orm/Rendering/Expansion/DdlStatementRenderer.TableBlocks.cs"], {"ddl", "ddl.postgres"}),
            ([user+"Ddl/GetterProfileCases.cs"], {"ddl"}),
            ([user+"Documents/maria_json.py"], {"documents.mariadb"}),
            ([user+"Scalar/ServerCases.cs", user+"Scalar/server_checks.py"],
             {"scalar.postgres", "scalar.mysql", "scalar.mariadb"}),
            ([user+"Documents/Program.cs", user+"Documents/Documents.csproj"],
             {"documents", "documents.mariadb", "documents.mysql", "documents.postgres"}),
            (["src/Orm/Rendering/Expansion/Documents/MariaJsonAggregateWriter.cs"],
             {"documents", "documents.mysql", "documents.mariadb", "aggregates.mariadb"}),
            ([user+"Scalar/Program.cs", user+"Scalar/Scalar.Tests.csproj"],
             {"scalar", "scalar.postgres", "scalar.mysql", "scalar.mariadb"}),
            ([user+"Scalar/SqliteMathCases.cs"], {"scalar"}),
            ([user+"server_fixture.py"], set(SERVER_SUITES)),
            ([user+"Nested/server_cases.py", user+"Nested/DistinctMultisetCases.cs"], {"nested.mysql", "nested.mariadb"}),
            (["src/Orm/Rendering/Expansion/Nested/MultisetDistinctLowering.cs"], {"nested", "nested.mysql", "nested.mariadb"}),
            ([user+"Nested/LexicalCases.cs"], {"nested"}),

            ([user+"Tables/server_cases.py"], {"tables.postgres", "tables.mysql", "tables.mariadb"}),
            ([user+"Tables/NarrowValuesCases.cs", user+"Tables/narrow_values.py"],
             {"tables", "tables.postgres", "tables.mysql", "tables.mariadb"}),
            ([user+"Tables/verify.py"], {"tables"}),
            (["src/Orm/Rendering/Expansion/ValuesSqlWriter.cs"],
             {"tables", "lowering", "tables.postgres", "tables.mysql", "tables.mariadb"}),
            ([user+"Atoms/DeclarationProfiles.cs"], {"atoms", "atoms.postgres", "atoms.mysql", "atoms.mariadb"}),
            ([user+"Atoms/ColumnTypeCases.cs"], {"atoms"}),
            ([user+"Aggregates/WindowStatisticCases.cs"], {"aggregates"}),
            ([user+"Aggregates/OrderedGroupCases.cs", user+"Aggregates/checked_concat.py"], {"aggregates.mysql", "aggregates.mariadb"}),
            ([user+"Aggregates/ProductCases.cs"], {"aggregates", "aggregates.postgres", "aggregates.mysql", "aggregates.mariadb"}),
            (["src/Orm/Rendering/Expansion/MariaProductFrames.cs"], {"aggregates", "aggregates.mariadb"}),
            ([user+"Documents/OrderedJsonArrayCases.cs", user+"Documents/ordered_json_arrays.py"],
             {"documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonUtcResult.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/DocumentAggregateWriter.cs"],
             {"documents", "documents.mysql", "documents.mariadb", "documents.postgres"}),
            (["src/Orm/Rendering/Expansion/Documents/PostgresJsonPathDefaults.cs",
              "src/Orm/Rendering/Expansion/Documents/PostgresIntegerRangeResult.cs"], {"documents", "documents.postgres"}),
            ([user+"Documents/postgres_json_value_defaults.py"], {"documents.postgres"}),
            ([user+"Documents/SqliteJsonDecimalCases.cs"], {"documents", "documents.postgres"}),
            ([user+"Documents/SqliteJsonTemporalItemCases.cs"], {"documents", "documents.postgres"}),
            ([user+"Documents/SqliteJsonConstructedIntervalCases.cs"], {"documents", "documents.postgres"}),
            ([user+"Documents/sqlite_json_constructed_intervals.py"], {"documents", "documents.postgres"}),
            ([user+"Documents/sqlite_json_temporal_items.py"], {"documents", "documents.postgres"}),
            *[([user + "Documents/" + name], {"documents", "documents.postgres"}) for name in (
                "SqliteJsonLiteralResultCases.cs", "SqliteJsonStoredIntegerCases.cs", "SqliteJsonStoredFloatCases.cs",
                "sqlite_json_stored_integer.py", "sqlite_json_stored_float.py", "sqlite_json_absolute_date.py")],
            *[(["src/Orm/Rendering/Expansion/Documents/" + name], {"documents", "documents.postgres"}) for name in (
                "SqliteJsonInputDomain.cs", "SqliteJsonStoredFloat.cs", "SqliteJsonStoredInteger.cs", "SqliteJsonFloatingNumber.cs", "SqliteJsonFloatingResult.cs",
                "SqliteJsonIntegerWriter.cs", "SqliteJsonTemporalReturning.cs", "SqliteJsonNumericStep.cs", "SqliteJsonFilter.cs",
                "SqliteJsonAbsoluteDate.cs", "SqliteJsonObjectMembers.cs", "SqliteJsonOrderedComparison.cs",
                "SqliteJsonPathWriter.cs", "SqliteJsonBoundInterval.cs")],
            (["src/Orm/Contracts/Compilation/SqlJsonElapsedInput.cs"],
             {"documents", "documents.postgres", "documents.mysql", "documents.mariadb"}),
            ([user+"Documents/mysql_stored_paths.py"], {"documents.postgres", "documents.mysql", "documents.mariadb"}),
            ([user+"Documents/MySqlDocumentPathCases.cs"], {"documents.mysql", "documents.mariadb"}),
            ([user+"Documents/MySqlJsonQueryTemporalCases.cs"], {"documents.mysql", "documents.mariadb"}),
            ([user+"Documents/MySqlJsonUtcLiteralCases.cs"], {"documents.mysql", "documents.mariadb"}),
            ([user+"Documents/SqlJsonIntervalCases.cs"], {"documents", "documents.postgres", "documents.mysql", "documents.mariadb"}),
            ([user+"Documents/mysql_json_query_temporals.py"], {"documents.postgres", "documents.mysql", "documents.mariadb"}),
            ([user+"Documents/mysql_json_utc_literals.py"], {"documents.postgres", "documents.mysql", "documents.mariadb"}),
            ([user+"Documents/sql_json_intervals.py"], {"documents", "documents.postgres", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonIntervalResult.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            *[(["src/Orm/Rendering/Expansion/Documents/" + name],
               {"documents", "documents.postgres", "documents.mysql", "documents.mariadb"})
              for name in ("SqliteJsonLiteralInput.cs", "SqliteJsonFixedInput.cs", "SqlJsonIntervalLiteral.cs")],
            ([user+"Documents/mysql_document_paths.py"], {"documents.mysql", "documents.mariadb", "documents.postgres"}),
            ([user+"Documents/MySqlTemporalPrecisionCases.cs"], {"documents.mysql", "documents.mariadb"}),
            ([user+"Documents/mysql_temporal_precision.py"], {"documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/SqliteJsonTemporalLiteral.cs"],
             {"documents", "documents.postgres", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonPacket.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlDocumentPathWriter.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            ([user+"Documents/MySqlJsonValueCases.cs", user+"Documents/mysql_json_value.py"], {"documents.mysql"}),
            ([user+"Scalar/OffsetTimeCases.cs"], {"scalar", "scalar.postgres", "scalar.mysql", "scalar.mariadb"}),
            (["src/Orm/Rendering/Expansion/Scalar/ServerTranslateWriter.cs"], {"scalar", "scalar.mysql", "scalar.mariadb"}),
            (["src/Orm/Rendering/Expansion/Scalar/TemporalExtractWriter.cs"], {"scalar", "scalar.mysql", "scalar.mariadb", "scalar.postgres"}),
            (["src/Orm/Rendering/Expansion/Scalar/PortableTextWriter.cs"], {"scalar"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonValueWriter.cs"], {"documents", "documents.mysql"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonScalarOutcomeWriter.cs"], {"documents", "documents.mysql"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonPathDefaults.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            *[(["src/Orm/Rendering/Expansion/Documents/" + name], {"documents", "documents.mysql", "documents.mariadb"})
              for name in ("MySqlJsonScalarScope.cs", "MySqlBoundJsonPath.cs", "MySqlJsonConstructedResult.cs",
                           "MySqlJsonExactLiteral.cs", "MySqlJsonExactNumberResult.cs", "MySqlJsonNumericDocument.cs", "MySqlJsonNumericRadixLimit.cs",
                           "MySqlJsonNumericValueInput.cs", "MySqlJsonQueryNumberWriter.cs", "MySqlJsonQueryTemporal.cs",
                           "MySqlJsonScalarText.cs")],
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonMemberChain.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonMemberWriter.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonSubscriptWriter.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonObjectWildcard.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/SqlJsonSubscripts.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/SingleTargetJsonPath.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MariaJsonColumnMembers.cs"], {"documents", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonTemporal.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MySqlJsonOutcome.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MariaJsonTemporalWriter.cs"], {"documents", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/MariaJsonNumberWriter.cs"], {"documents", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/JsonNumberTarget.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/JsonNumberDigits.cs"], {"documents", "documents.mysql", "documents.mariadb"}),
            (["src/Orm/Rendering/Expansion/Documents/JsonFunctionWriter.cs"], {"documents", "documents.mysql", "documents.mariadb", "documents.postgres"}),
            (["src/Orm/Rendering/Expansion/Documents/JsonArrayQueryWriter.cs"], {"documents", "documents.mariadb"}),
        ]:
            with self.subTest(paths=paths):
                plan = self.plan(*paths)
                language = {action for action in actions(plan) if action.startswith("orm.language.")}
                self.assertEqual(language, {"orm.language." + job for job in jobs})
                for job in jobs:
                    key = "orm.language." + job
                    expected = FAMILIES[job.split(".")[1]][2] if "." in job else NATIVE
                    self.assertEqual(set(plan["resources"][key]), set(expected))
                    self.assertEqual(sorted(plan["language_action_reasons"][key]), sorted(paths))
                self.no_legacy(plan)

    def test_registered_postgres_document_result_carriers(self):
        for name in ("PostgresResultArrays", "PostgresExtensionTypes"):
            with self.subTest(source=name):
                plan = self.plan("src/Orm/Language/Extended/Documents/" + name + ".cs")
                language = {key: set(plan["resources"][key]) for key in actions(plan) if key.startswith("orm.language.")}
                self.assertEqual(language, {"orm.language.api": {"dotnet"}, "orm.language.documents": set(NATIVE),
                                            "orm.language.documents.postgres": set(FAMILIES["postgres"][2])})
                self.no_legacy(plan)

    def test_expansion_shared_verifier_runs_every_registered_suite(self):
        plan = self.plan("tests/Orm/LanguageExpansion/verify.py")
        self.assertEqual(actions(plan), {action for action in self.spec["orm-language-expansion-tests"]["checks"]
                                         if action.count(".") == 2})
        self.assertFalse(plan["module_packages"] or plan["packages"])

    def test_shared_command_entries_belong_to_execution_core(self):
        paths = ["src/Orm/Execution/" + name + ".cs" for name in
                 ("ExecutionCommand", "ExecutionCommandExtensions", "ParameterTarget", "IExecutionArguments",
                  "DdlExecutionExtensions", "SqlStatementExecutionExtensions", "IExecutionReaderLease", "DeclaredExecutionResult", "DeclaredNonQueryFactory", "PendingOutputValues",
                  "OutputValue", "SingleExecutionContext", "ParameterNameRules", "ProviderExecutionCapabilities")]
        plan = self.plan(*paths)
        self.assertEqual(set(plan["reasons"]["orm-execution-core"]), set(paths))
        self.assertNotIn("orm-language-expansion-tests", plan["modules"])
        self.no_legacy(plan)
        shared = self.plan("tests/Orm/Rendering/RenderProfiles.cs")
        self.assertEqual(set(shared["modules"]), {"orm-render", "orm-execution-core", "orm-generator", "orm-language-expansion-tests"})
        self.assertIn("orm.batch.contracts.native", actions(shared))
        self.assertFalse(shared["module_packages"])
        fixture = self.plan("tests/Orm/Execution/LifecycleChecks.cs")
        self.assertEqual(fixture["modules"], ["orm-execution-core"])
        self.assertFalse(fixture["module_packages"] or actions(fixture))
        self.assertEqual(set(fixture["module_resources"]["orm-execution-core"]), set(NATIVE))

    def test_execution_leaves_and_host_only_fixtures(self):
        p = self.plan("src/Orm/Execution/Korda.Orm.Execution.csproj")
        self.assertIn("orm-execution-core", p["modules"])
        self.assertTrue(
            {"orm.batch.contracts.native", "orm.multiresult.contracts.native", "orm.rawsql.contracts"}
            <= actions(p)
        )
        p = self.plan("src/Orm/Execution/Compiled/CompiledQuery.cs")
        self.assertIn("orm-execution-core", p["modules"])
        self.assertTrue({"orm.postgres.driver", "orm.mysql.integration", "orm.mariadb.driver"} <= actions(p))
        p = self.plan("src/Orm/Execution/Batch/BatchPlan.cs")
        self.assertTrue({"orm.multiresult.contracts.native", "orm.rawsql.generator"} <= actions(p))
        self.assertIn("orm-package-execution", p["module_packages"])
        self.assertNotIn("orm-execution-core", p["modules"])
        self.no_legacy(p)
        p = self.plan("tests/Orm/Batch/Contracts.cs")
        self.assertEqual(actions(p), {"orm.batch.contracts.native"})
        self.assertFalse(p["module_packages"])
        self.assertEqual(p["resources"]["orm.batch.contracts.native"], sorted(NATIVE))
        p = self.plan("tests/Orm/Batch/RecordingBatchConnection.cs")
        self.assertEqual(actions(p), {"orm.batch.contracts.native", "orm.multiresult.contracts.native"})
        self.assertFalse(p["module_packages"] or p["packages"])
        p = self.plan("tests/Orm/RawSql/Generator/External/ProducerA/ProducerA.cs")
        self.assertEqual(actions(p), {"orm.rawsql.sqlite.native"})
        self.profile(p, "sqlite")
        self.assertFalse(p["module_packages"] or p["packages"])
        for filename in ("NetworkChecks.cs", "WireCases.cs"):
            p = self.plan(f"tests/Orm/RawSql/Native/MySqlFamily/{filename}")
            self.assertEqual(actions(p), {"orm.rawsql.mysql.native", "orm.rawsql.mariadb.native"})
            for server in ("mysql", "mariadb"):
                self.assertEqual(p["resources"][f"orm.rawsql.{server}.native"], sorted((*NATIVE, f"orm-{server}-server")))
            self.assertFalse(p["module_packages"] or p["packages"])
        p = self.plan("src/Orm/Execution/MultipleResults/BatchPlan.Results.cs")
        self.assertNotIn("orm.batch.contracts.native", actions(p))
        self.assertIn("orm.rawsql.contracts", actions(p))
        p = self.plan("src/Orm/Generation/Raw/RawEmitter.cs")
        self.assertIn("orm-generator", p["modules"])
        self.assertTrue({"orm.rawsql.generator", "orm.rawsql.sqlite.native"} <= actions(p))
        for family, folder in [
            ("sqlite", "Sqlite"),
            ("postgres", "Postgres"),
            ("mysql", "MySql"),
            ("mariadb", "MariaDb"),
        ]:
            for leaf, root in [("batch", "Batch"), ("multiresult", "MultipleResults"), ("rawsql", "RawSql")]:
                p = self.plan(f"tests/Orm/{root}/Native/{folder}/One.cs")
                self.assertEqual(actions(p), {f"orm.{leaf}.{family}.native"})
                self.profile(p, family)
            p = self.plan(f"tests/Orm/Batch/Native/{folder}/ProviderSession.cs")
            self.assertEqual(actions(p), {f"orm.batch.{family}.native", f"orm.multiresult.{family}.native"})
            self.profile(p, family)
            self.assertFalse(p["module_packages"] or p["packages"])
            parent = "MySql/" if family in {"mysql", "mariadb"} else ""
            p = self.plan(f"tests/Orm/Precompile/Native/{parent}{folder}/One.cs")
            self.assertEqual(actions(p), {f"orm.precompile.{family}.native"})
        p = self.plan("tests/Orm/MultipleResults/ProcedureOutputCases.cs")
        self.assertEqual(actions(p), {"orm.multiresult.contracts.native", "orm.multiresult.postgres.native",
                                     "orm.multiresult.mysql.native", "orm.multiresult.mariadb.native"})
        self.assertFalse(p["module_packages"] or p["packages"])
        p = self.plan("tests/Orm/Precompile/Native/MySql/Common.cs")
        self.assertEqual(actions(p), {"orm.precompile.mysql.native", "orm.precompile.mariadb.native"})
        for scope in ["Contracts", "Generator"]:
            p = self.plan(f"tests/Orm/RawSql/{scope}/One.cs")
            self.assertEqual(actions(p), {"orm.rawsql." + scope.lower()})
            self.assertEqual(list(p["resources"].values()), [["dotnet"]])

    def test_raw_archive_and_performance_cli_only_run_host_checks(self):
        archive = "orm-rawsql-archive-cli"
        performance = "orm-rawsql-performance-cli"
        for path, expected in (("Archive/check.py", [archive]), ("Performance/check.py", [performance]),
                               ("Archive/check_cli.py", [archive, performance])):
            plan = self.plan("tests/Orm/RawSql/" + path)
            self.assertEqual(plan["modules"], expected)
            self.assertFalse(actions(plan) or plan["module_packages"] or plan["packages"])
            self.assertFalse(any(plan["module_resources"].values()))
        plan = self.plan("tests/Orm/RawSql/check.sh")
        self.assertTrue({archive, performance} <= set(plan["modules"]))

    def test_package_test_jobs_follow_the_registered_payloads(self):
        plan = self.plan("tests/Orm/Query/Projection.cs", "tests/Orm/Generation/Consumer.cs")
        schedule = workflow_plan(plan | {"publication_stages": [[], [], []]})
        self.assertEqual(schedule["build_scopes"], ["orm-package-core", "orm-package-generator"])
        self.assertEqual(schedule["build_packages"], [])
        self.assertEqual(plan["orm_jobs"]["orm-package-core"]["modules"], ["orm-query"])
        self.assertEqual(plan["orm_jobs"]["orm-package-generator"]["modules"], ["orm-generator"])

    def test_archive_metadata_and_provider_props(self):
        for module, identity in [("core", "Korda.Orm"), ("precompile", "Korda.Orm.Precompile")]:
            key = "orm-package-" + module
            p = self.plan(f"packaging/orm/{identity}/description.txt")
            self.assertEqual(p["module_packages"], [key])
            self.assertEqual(p["module_metadata_only"], [key])
            self.assertEqual(p["module_resources"], {key: ["dotnet"]})
            self.assertFalse(actions(p))
            self.assertFalse(p["modules"])
            schedule = workflow_plan(p | {"publication_stages": [[], [], []]})
            self.assertEqual(schedule["build_scopes"], [key])
            self.assertEqual(schedule["build_packages"], [key])
            self.assertEqual(schedule["resources"], {key: ["dotnet"]})
        manifest = self.repo / "packaging/orm/Korda.Orm.json"
        record = json.loads(manifest.read_text())
        record["description"] = "New description without a managed input change"
        manifest.write_text(json.dumps(record))
        p = self.plan()
        self.assertEqual(p["module_metadata_only"], ["orm-package-core"])
        self.assertEqual(p["module_packages"], ["orm-package-core"])
        self.assertFalse(actions(p))
        record["assemblies"] = ["Korda.Orm.Contracts"]
        manifest.write_text(json.dumps(record))
        p = self.plan()
        self.assertFalse(p["module_metadata_only"])
        self.assertIn("orm-package-execution", p["module_packages"])
        p = self.plan("packaging/orm/assets/Providers/PostgreSql/Korda.Orm.PostgreSql.props")
        self.assertEqual(p["module_packages"], ["orm-package-postgres"])
        self.assertFalse(p["module_metadata_only"])
        self.assertIn("orm.docs.dto-query.postgres", actions(p))
        self.assertNotIn("orm.docs.dto-query.mysql", actions(p))

    def test_sample_scope_and_profile_matrix(self):
        p = self.plan("samples/orm/manifest.json")
        self.assertEqual(p["modules"], ["orm-docs"])
        self.assertEqual(self.spec["orm-docs"]["run"], ["bash", "samples/orm/check.sh", "--all"])
        self.assertEqual(len(SAMPLE_CASES), 18)
        for i, case in enumerate(SAMPLE_CASES, 1):
            with self.subTest(case=case):
                p = self.plan(f"samples/orm/{i:02}-{case}/config.json")
                expected = {"orm.docs." + case + ("." + f if f else "") for f in sample_profiles(case)}
                self.assertEqual(actions(p), expected)
                for f in sample_profiles(case):
                    suffix = "." + f if f else ""
                    action = recipes()["orm.docs." + case + suffix]
                    command = ["bash", "samples/orm/check.sh", "--case", case]
                    resources = NATIVE
                    if f:
                        command.extend(("--profile", FAMILIES[f][0]))
                        resources = FAMILIES[f][2]
                    self.assertEqual(action.commands, (tuple(command),))
                    self.assertEqual(tuple(action.resources), resources)
        p = self.plan("samples/orm/12-precompile-fixed/Profiles/postgres/schema.json")
        self.assertEqual(actions(p), {"orm.docs.precompile-fixed.postgres"})
        self.profile(p, "postgres")

    def test_ownership_transfer_without_a_file_edit(self):
        path = "tests/Orm/Providers/MySql/Common.cs"
        self.commit(path)
        spec = json.loads(self.registry.read_bytes())
        spec["orm-rawsql-native-mysql"]["tests"].append(path)
        self.registry.write_text(json.dumps(spec))
        p = self.plan()
        self.assertEqual(actions(p), {"orm.mysql.driver", "orm.mariadb.driver", "orm.rawsql.mysql.native"})
        self.assertEqual(p["reasons"]["orm-rawsql-native-mysql"], [path])
        self.assertEqual(p["reasons"]["orm-mysql-driver"], [path])
        self.assertFalse(p["module_packages"])
        spec["orm-rawsql-native-postgres"]["tests"].append("tests/Orm/Providers/MySql/NotYetImplemented.cs")
        self.registry.write_text(json.dumps(spec))
        p = self.plan()
        self.assertFalse(actions(p))
        self.assertFalse(p["module_packages"])
        # Reclassifying an existing test as a source must reach its actual consumers and packages.
        spec["orm-rawsql-native-mysql"]["tests"].remove(path)
        spec["orm-mysql-driver"]["sources"].append(path)
        self.registry.write_text(json.dumps(spec))
        p = self.plan()
        self.assertIn("orm-package-mysql", p["module_packages"])
        self.assertNotIn("orm-package-postgres", p["module_packages"])
        self.assertIn("orm.rawsql.mysql.native", actions(p))

    def test_duplicate_keys_in_committed_registry(self):
        path = "eng/ci/modules/zz-duplicate-fixture.json"
        same_file = [
            ('{"orm-fixture": {}, "orm-fixture": {}}', "orm-fixture"),
            ('{"orm-fixture": {"checks": [], "checks": []}}', "checks"),
        ]
        for document, key in same_file:
            with self.subTest(key=key):
                self.setUp()
                fixture = self.repo / path
                fixture.write_text(document)
                self.commit()
                # The index retains the malformed committed blob even when the working copy has been repaired.
                fixture.write_text("{}")
                result = subprocess.run(
                    [sys.executable, "eng/ci/worker.py", "check-index"],
                    cwd=self.repo,
                    capture_output=True,
                    text=True,
                )
                self.assertNotEqual(result.returncode, 0)
                self.assertIn(f"{path}: duplicate key {key!r}", result.stderr)
        self.setUp()
        (self.repo / path).write_text('{"orm-oracle": {}}')
        self.commit()
        (self.repo / path).write_text("{}")
        result = subprocess.run(
            [sys.executable, "eng/ci/worker.py", "check-index"], cwd=self.repo, capture_output=True, text=True
        )
        self.assertNotEqual(result.returncode, 0)
        self.assertIn(f"Duplicate module in {path}", result.stderr)

    def test_changed_registry_edges_and_invalid_resources(self):
        s = json.loads(self.registry.read_bytes())
        s["orm-precompile-native-sqlite"]["checks"] = ["orm.precompile.postgres.native"]
        self.registry.write_text(json.dumps(s))
        p = self.plan()
        self.assertIn("orm.precompile.postgres.native", actions(p))
        self.assertNotIn("orm.precompile.mysql.native", actions(p))
        self.assertIn("orm-foundation-tests", p["modules"])
        s["orm-types"]["depends"] = ["orm-contracts"]
        # Add a new, non-transitive peer check dependency.
        s["orm-precompile-native-sqlite"]["depends"].append("orm-mysql-driver")
        self.registry.write_text(json.dumps(s))
        p = self.plan()
        self.assertIn("orm.precompile.postgres.native", actions(p))
        s["orm-types"]["resources"] = ["dotnet"]
        s["orm-postgres-driver"]["api_checks"] = ["orm.postgres.driver"]
        self.registry.write_text(json.dumps(s))
        p = self.plan()
        self.assertIn("orm.postgres.driver", actions(p))
        self.assertIn("orm-types", p["modules"])
        self.assertEqual(p["module_resources"]["orm-types"], ["dotnet"])
        s["orm-types"]["resources"] = ["orm-unregistered-service"]
        self.registry.write_text(json.dumps(s))
        self.commit()
        self.assertIn("unknown runner resources", self.output("HEAD^", check=False).stderr)

    def test_recipe_arguments_reach_a_real_process(self):
        # Use the production Command and Context. The endpoint lifecycle is exercised in test_orm_services.
        selected = [
            "orm.rawsql.postgres.native",
            "orm.batch.postgres.native",
            "orm.mariadb.driver",
            "orm.precompile.frontend.binding",
            "orm.precompile.verify.catalog",
            "orm.docs.precompile-policy.sqlite",
        ]
        expected = [
            ["--mode", "native", "--provider", "postgresql"],
            ["--mode", "native", "--provider", "postgres"],
            ["--profile", "mariadb-11.8", "--mode", "native", "--connection-env", "KORDA_TEST_MARIADB"],
            ["--suite", "binding"],
            [
                "--lane",
                "catalog",
                "--profile",
                "all",
                "--native",
                "false",
                "--configuration",
                "Release",
                "--output",
                "artifacts/precompile-catalog",
            ],
            ["--case", "precompile-policy", "--profile", "sqlite-3.45"],
        ]
        cases = [
            "tests/Orm/RawSql/Native/Postgres/Case.cs",
            "tests/Orm/Batch/Native/Postgres/Case.cs",
            "tests/Orm/Providers/MySql/MariaDb/Case.cs",
            "tests/Orm/Precompile/Frontend/Case.cs",
            "tests/Orm/Precompile/Conformance/Case.cs",
            "samples/orm/14-precompile-policy/config.json",
            "tests/Orm/Providers/Sqlite/Case.cs",
        ]
        plan = self.plan(*cases)
        with tempfile.TemporaryDirectory() as tmp:
            log = Path(tmp) / "args.jsonl"
            path = Path(tmp) / "plan.json"
            path.write_text(json.dumps(plan))
            env = os.environ | {
                "ORM_ARGV_LOG": str(log),
                "KORDA_TEST_POSTGRES": "borrowed-route-fixture",
                "KORDA_TEST_MARIADB": "borrowed-route-fixture",
            }
            for action in selected:
                subprocess.run(
                    [sys.executable, "eng/ci/worker.py", "run", str(path), action],
                    cwd=self.repo,
                    env=env,
                    check=True,
                    capture_output=True,
                )
            subprocess.run(
                [sys.executable, "eng/ci/worker.py", "module-check", str(path), "orm-sqlite-driver"],
                cwd=self.repo,
                env=env,
                check=True,
                capture_output=True,
            )
            self.assertEqual(
                [json.loads(line) for line in log.read_text().splitlines()], expected + [["--mode", "native"]]
            )
