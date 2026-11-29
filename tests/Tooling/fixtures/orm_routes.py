"""Attach executable routing probes to the planned module graph in a disposable checkout."""

import json
import shlex
from pathlib import Path

from modules.orm import FAMILIES, HOST, NATIVE, SAMPLE_CASES, recipes, sample_profiles


def activate(repo):
    registry = repo / "eng/ci/modules/orm.json"
    modules = json.loads(registry.read_bytes())
    actions = recipes()
    ordinary = {}

    def run(name, argv, resources=NATIVE):
        spec = modules["orm-" + name]
        spec.update(run=list(argv), resources=list(resources))
        ordinary[argv[1]] = argv[0]

    def checks(name, *names):
        modules["orm-" + name]["checks"] = ["orm." + action for action in names]

    for name, folder in {
        "types": "Types",
        "query": "Query",
        "expressions": "Expressions",
        "dml": "Dml",
        "relational": "Relational",
        "render": "Rendering",
        "advanced-types": "AdvancedTypes",
        "nested": "Nested",
        "parser": "Parser",
        "postgres-dialect": "Dialects/PostgreSql",
        "sqlite-dialect": "Dialects/Sqlite",
        "mysql-dialect": "Dialects/MySql",
        "mariadb-dialect": "Dialects/MariaDb",
    }.items():
        run(name, ["python3", f"tests/Orm/{folder}/verify.py"])
    run("execution-core", ["python3", "tests/Orm/Execution/check.py", "--mode", "native"])
    run("sqlite-driver", ["python3", "tests/Orm/Providers/Sqlite/check.py", "--mode", "native"])
    run("schema", ["bash", "tests/Orm/Schema/check.sh"])
    run("generator", ["bash", "tests/Orm/Generation/check.sh"])
    run("oracle", ["python3", "tests/Orm/Conformance/verify.py"], ())
    run(
        "language-expansion",
        ["python3", "tests/Orm/LanguageExpansion/verify.py", "--generated-api", "--all-families"],
        HOST,
    )
    run(
        "render-expansion",
        ["python3", "tests/Orm/LanguageExpansion/verify.py", "--lowerings", "--truth-tables"],
        HOST,
    )
    run("language-expansion-tests", ["python3", "tests/Orm/LanguageExpansion/verify.py"], HOST)
    run("precompile-emit", ["python3", "tests/Orm/Precompile/Emission/verify.py", "--all"], HOST)
    run(
        "performance",
        [
            "python3",
            "benchmarks/Orm/run.py",
            "--profile",
            "sqlite",
            "--mode",
            "smoke",
            "--native",
            "true",
            "--workloads",
            "W01",
            "--output",
            "artifacts/orm-perf-smoke",
        ],
    )
    run(
        "docs",
        ["bash", "samples/orm/check.sh", "--all"],
        sorted({r for _, _, resources in FAMILIES.values() for r in resources}),
    )
    checks("postgres-driver", "postgres.driver")
    checks("mysql-driver", "mysql.driver", "mariadb.driver")
    for family in ("mysql", "mariadb"):
        checks(family + "-driver-tests", family + ".driver")
    checks("schema-tool", "schema.offline")
    checks("schema-tool-tests", "schema.offline", *(f + ".acquire" for f in FAMILIES))
    for family in FAMILIES:
        checks("schema-acquire-" + family, family + ".acquire")
    checks("batch", "batch.contracts.native")
    checks("multiresult", "multiresult.contracts.native")
    checks("rawsql", "rawsql.contracts", "rawsql.generator", "rawsql.sqlite.native")
    checks("rawsql-contract-tests", "rawsql.contracts")
    checks("rawsql-generator-tests", "rawsql.generator")
    checks("rawsql-emitter-consumers", "rawsql.contracts", "rawsql.generator", "rawsql.sqlite.native")
    checks("integration-common", *(family + ".integration" for family in FAMILIES))
    for family in FAMILIES:
        for module in ("batch", "multiresult", "rawsql"):
            checks(module + "-native-" + family, f"{module}.{family}.native")
        checks("integration-" + family, family + ".integration")
    checks("precompile-coverage", "precompile.coverage")
    for component, suites in [
        ("frontend", ("binding", "evaluation", "semantics", "coverage")),
        ("build", ("protocol", "schema-staging", "incremental", "failures", "native")),
    ]:
        checks("precompile-" + component, *(f"precompile.{component}.{suite}" for suite in suites))
    verify = ["precompile.verify." + lane for lane in ("catalog", "semantics", "build")]
    verify.extend("precompile." + f + ".native" for f in FAMILIES)
    checks("precompile-verify", *verify)
    checks("precompile-corpus-tests", "precompile.coverage", *verify)
    checks("precompile-native-sqlite", "precompile.sqlite.native")
    checks("precompile-native-postgres", "precompile.postgres.native")
    checks("precompile-native-mysql", "precompile.mysql.native", "precompile.mariadb.native")
    for family in ("mysql", "mariadb"):
        checks("precompile-native-" + family + "-tests", "precompile." + family + ".native")
    for case in SAMPLE_CASES:
        for family in sample_profiles(case):
            suffix = "-" + family if family else ""
            action_suffix = "." + family if family else ""
            checks("docs-" + case + suffix, "docs." + case + action_suffix)

    products = {
        k: Path(spec["sources"][0]).stem for k, spec in modules.items() if k.startswith("orm-package-")
    }
    for key, identity in products.items():
        spec = modules[key]
        manifest = spec["sources"][0]
        spec.update(
            package=identity,
            package_manifest=manifest,
            pack=["python3", "eng/orm-package/pack.py"],
            consume=["python3", "eng/orm-package/consume.py"],
            resources=list(NATIVE),
        )
        owned = {
            products[n]: {"module": n, "version": "candidate"}
            for n in spec.get("depends", [])
            if n in products
        }
        payload = {
            "id": identity,
            "module": key,
            "ownedDependencies": owned,
            "externalDependencies": {},
            "consumerDependencies": {},
            "consumerExternalDependencies": {},
            "consumerContexts": [],
        }
        target = repo / manifest
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(json.dumps(payload))
        ordinary.update({"eng/orm-package/pack.py": "python3", "eng/orm-package/consume.py": "python3"})
    registry.write_text(json.dumps(modules, indent=2))
    commands = ordinary | {a.commands[0][1]: a.commands[0][0] for a in actions.values()}
    for path, interpreter in commands.items():
        target = repo / path
        target.parent.mkdir(parents=True, exist_ok=True)
        # These scripts observe actual worker argv in the temporary repository; product commands stay untouched.
        script = (
            "import json, os, sys\n"
            "with open(os.environ['ORM_ARGV_LOG'], 'a') as log:\n"
            "    log.write(json.dumps(sys.argv[1:]) + '\\n')\n"
        )
        if interpreter == "bash":
            target.write_text("exec python3 -c " + shlex.quote(script) + ' "$@"\n')
        else:
            target.write_text(script + "\n")
    return modules
