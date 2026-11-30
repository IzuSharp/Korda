"""ORM actions used by independently registered modules, through the common Command runner."""

from runner import Command
from modules.orm_language import COMMANDS as LANGUAGE_CHECKS
from modules.orm_language_servers import SERVER_SUITES


HOST = ("dotnet",)
NATIVE = ("dotnet", "native")
FAMILIES = {
    "sqlite": ("sqlite-3.45", None, NATIVE),
    "postgres": ("postgres-18", "KORDA_TEST_POSTGRES", NATIVE + ("pg-tools", "orm-postgres-server")),
    "mysql": ("mysql-8.4", "KORDA_TEST_MYSQL", NATIVE + ("orm-mysql-server",)),
    "mariadb": ("mariadb-11.8", "KORDA_TEST_MARIADB", NATIVE + ("orm-mariadb-server",)),
}

SAMPLE_CASES = (
    "render-only",
    "dto-query",
    "dynamic-shapes",
    "join-aggregate",
    "stream-lifetime",
    "transaction",
    "schema-offline",
    "schema-acquire",
    "manual-mapping",
    "advanced-nested",
    "negative-contracts",
    "precompile-fixed",
    "precompile-finite",
    "precompile-policy",
    "raw-natural",
    "batch-commands",
    "multiple-results",
    "execution-conveniences",
)


def sample_profiles(case):
    if case in {"render-only", "schema-offline"}:
        return [None]
    if case == "precompile-policy":
        return ["sqlite"]
    return FAMILIES.keys()


def recipes():
    steps = {}

    def add(name, resources, argv):
        name = "orm." + name
        if name in steps:
            raise ValueError(f"Duplicate ORM action {name}")
        steps[name] = Command(name, tuple(resources), (), (tuple(argv),))

    def py(entry, *args):
        return ["python3", "tests/Orm/" + entry, *args]

    def shell(entry, *args):
        return ["bash", "tests/Orm/" + entry, *args]

    for suite, (entry, *args) in LANGUAGE_CHECKS.items():
        add("language." + suite, HOST if suite == "api" else NATIVE, py("LanguageExpansion/" + entry, *args))
    for suite, family in SERVER_SUITES.items():
        component = suite.partition(".")[0]
        add("language." + suite, FAMILIES[family][2],
            py("LanguageExpansion/server_fixture.py", "--suite", component, "--family", family))
    add("precompile.coverage", HOST, py("Precompile/Coverage/verify.py"))
    add("schema.offline", HOST, shell("SchemaTool/check.sh", "--offline"))
    add("batch.contracts.native", NATIVE, py("Batch/check.py", "--mode", "native"))
    add("multiresult.contracts.native", NATIVE, py("MultipleResults/check.py", "--mode", "native"))
    for mode in ["contracts", "generator"]:
        add("rawsql." + mode, NATIVE if mode == "contracts" else HOST, shell("RawSql/check.sh", "--mode", mode))
    for suite in ["binding", "evaluation", "semantics", "coverage"]:
        add("precompile.frontend." + suite, HOST, py("Precompile/Frontend/verify.py", "--suite", suite))
    for suite in ["protocol", "schema-staging", "incremental", "failures", "native"]:
        extra = ["--runtime", "linux-x64"] if suite == "native" else []
        add(
            "precompile.build." + suite,
            NATIVE if extra else HOST,
            py("Precompile/Build/verify.py", "--suite", suite, *extra),
        )
    for lane in ["catalog", "semantics", "build"]:
        native = lane != "catalog"
        add(
            "precompile.verify." + lane,
            NATIVE if native else HOST,
            py(
                "Precompile/verify.py",
                "--lane",
                lane,
                "--profile",
                "sqlite" if native else "all",
                "--native",
                "true" if native else "false",
                "--configuration",
                "Release",
                "--output",
                "artifacts/precompile-" + lane,
            ),
        )
    for family, (profile, endpoint, resources) in FAMILIES.items():
        connection = ["--connection-env", endpoint] if endpoint else []
        database = "postgresql" if family == "postgres" else family
        if family == "postgres":
            add(
                "postgres.driver",
                resources,
                py("Providers/PostgreSql/check.py", "--mode", "native", *connection),
            )
        if family in {"mysql", "mariadb"}:
            add(
                family + ".driver",
                resources,
                py("Providers/MySql/check.py", "--profile", profile, "--mode", "native", *connection),
            )
        add(
            family + ".integration",
            resources,
            py(
                "Integration/check.py", "--profile", family, "--mode", "native", "--cases", "all", *connection
            ),
        )
        add(family + ".acquire", resources, shell("SchemaTool/check.sh", "--provider", database))
        for name, path in [("batch", "Batch"), ("multiresult", "MultipleResults")]:
            add(
                f"{name}.{family}.native",
                resources,
                py(path + "/check.py", "--mode", "native", "--provider", family),
            )
        add(
            f"rawsql.{family}.native",
            resources,
            shell("RawSql/check.sh", "--mode", "native", "--provider", database),
        )
        add(
            f"precompile.{family}.native",
            resources,
            py(
                "Precompile/verify.py",
                "--lane",
                "native",
                "--profile",
                family,
                "--native",
                "true",
                "--configuration",
                "Release",
                *connection,
                "--output",
                "artifacts/precompile-" + family,
            ),
        )
    for case in SAMPLE_CASES:
        for family in sample_profiles(case):
            command = ["bash", "samples/orm/check.sh", "--case", case]
            resources = NATIVE
            name = "docs." + case
            if family:
                profile, _, resources = FAMILIES[family]
                command.extend(("--profile", profile))
                name += "." + family
            add(name, resources, command)
    return steps
