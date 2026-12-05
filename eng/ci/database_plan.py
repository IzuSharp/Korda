"""Choose registered actions and their shared prerequisites before a runner installs tools."""

from language import language
from runner import Command, ordered
from modules.orm_language import MODULE as LANGUAGE_TESTS
from modules.database import PROVIDERS, py, recipes as database_recipes
from modules.orm import recipes as orm_recipes


def all_recipes():
    steps = database_recipes()
    orm = orm_recipes()
    duplicates = steps.keys() & orm.keys()
    if duplicates:
        raise ValueError(f"Duplicate CI actions: {sorted(duplicates)}")
    return steps | orm


def catalog_steps(scope):
    steps = all_recipes()
    if scope not in PROVIDERS:
        return steps
    steps["public.pack"] = Command(
        "public.pack",
        ("dotnet",),
        (scope + ".build",),
        (
            py(
                "eng/ci/bundles.py",
                "--plan",
                "{plan}",
                "--version",
                "{version}",
                "--provider",
                scope,
                "--native",
                f"artifacts/provider-native/{scope}/manifest.json",
            ),
        ),
    )
    steps["public.consume-aot"] = Command(
        "public.consume-aot",
        ("pg-server",) if scope == "postgresql" else (),
        ("public.pack",),
        (py("eng/ci/consume.py", "artifacts/public/release.json", "{plan}"),),
    )
    steps["public.validate"] = Command(
        "public.validate",
        (),
        ("public.consume-aot",),
        (
            py(
                "eng/ci/validate_public.py",
                "artifacts/public",
                "{plan}",
                "{version}",
                "--module",
                scope,
            ),
        ),
    )
    return steps


def plan_actions(
    catalog, reasons, direct, touched, package_checks, api_packages, *, roles_by_module, full, images=False, language_actions=None
):
    desired = set()
    deferred = set()
    tested_public = set(package_checks)
    for module in catalog.modules if full else direct:
        actions = set(catalog.modules[module].get("checks", ()))
        paths = reasons.get(module, ())
        roles = roles_by_module.get(module, set()) - {"documentation", "metadata"}
        if not full and roles == {"api"}:
            actions = set(catalog.modules[module].get("api_checks", actions))
        if module in PROVIDERS and not full and roles == {"tests"}:
            if not any(p.endswith("/verify.py") for p in paths):
                actions.discard(module + ".api")
        if module == "native-checks" and paths and not full and not any(
            language(p) in {"c", "cpp", "c-header"} for p in paths
        ):
            actions.discard("database.native-test-format")
        if module == LANGUAGE_TESTS and language_actions is not None:
            actions.intersection_update(language_actions)
        desired.update(actions)
    if (
        len(touched) == 2
        and "database-native" in catalog.modules
        and direct & catalog.dependencies("database-native")
    ):
        desired.update(("database.regressions", "database.dependencies"))
    if "bundle.check" in desired:
        api_packages.update(set(PROVIDERS) & catalog.packages.keys())
    if "consumer.check" in desired or "bundle.check" in desired:
        desired.difference_update({"consumer.check", "bundle.check"})
        # Publishing code has local archive contract tests; exercise a checked candidate on the host as well.
        tested_public.update(set(PROVIDERS) & catalog.packages.keys())
    for provider in touched:
        desired.update({provider + ".dependencies", provider + ".api", provider + ".test"})
    if full:
        tested_public.update(PROVIDERS)
        desired.update(
            {
                "weekly.sanitizers",
                "image.runtime",
                "image.clean-build",
                "image.transfer",
                "manual.migration",
            }
        )
    if not full:
        deferred = {a for a in desired if a.startswith("weekly.")}
        desired -= deferred
    if not (full and images):
        image_actions = {a for a in desired if a.startswith("image.")}
        deferred.update(image_actions)
        desired -= image_actions
    if "database.regressions" in desired:
        desired -= {
            n.lower() + ".test"
            for n in (
                "Data.NativeHost",
                "Data.Migrations",
                "Data.Materialization",
                "Query.Fluent",
                "Orm.Relations",
            )
        }
        # This driver invokes these same test programs on the same host and provider libraries.
        desired -= {
            "database.native-tests",
            "abstraction.test",
            "transaction.test",
            "codec.test",
            "streaming.test",
            "binding.test",
            "interop.execution",
            "interop.negotiation",
        }
        for provider in PROVIDERS:
            desired.add(provider + ".test")
    manual = {name for name in desired if name.startswith("manual.")}
    desired -= manual
    deferred |= manual
    lanes = {}
    for name in sorted(desired):
        prefix = name.partition(".")[0]
        scope = {"fixture": "fixtures", "interop": "interop"}.get(
            prefix, prefix if prefix in PROVIDERS else "linux"
        )
        if name.startswith("orm."):
            scope = name  # Independent ORM Actions acquire only their own tools and services.
        lanes.setdefault(scope, set()).add(name)
    for provider in tested_public:
        actions = lanes.setdefault(provider, set())
        actions.add("public.validate")
        if full or provider in api_packages or provider + ".api" in actions:
            actions.discard(provider + ".api")
            actions.add(provider + ".packed-api")

    groups, resources = {}, {}
    for scope, selected in sorted(lanes.items()):
        steps = catalog_steps(scope)
        groups[scope] = ordered(selected, steps)
        resources[scope] = sorted({r for name in groups[scope] for r in steps[name].resources})
    return dict(
        scope="linux",
        deep=full,
        build_scopes=list(groups),
        actions=groups,
        resources=resources,
        public_checks=sorted(tested_public),
        deferred=sorted(deferred),
    )
