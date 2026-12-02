"""Expected capability boundaries for sequence and constraint source tests."""

from ddl_test_consumer import prepare as prepare_ddl


def sequence_rejections(scenario, operation):
    if scenario == "Inspect":
        return (None,) * 4
    if scenario == "Drop":
        return None, "sqlite.drop.object", "mysql.drop.object", None
    if scenario.startswith("Create") or scenario == "Preserve":
        return None, "create.sequence", "create.sequence", None
    return None, "alter.sequence", "alter.sequence", None


def constraint_rejections(scenario, operation):
    if scenario == "UnenforcedCheck":
        return None, "constraint.not-enforced", None, "constraint.not-enforced"
    if scenario.endswith("SetDefault"):
        return (
            None,
            None,
            "innodb.foreign-key.set-default",
            "innodb.foreign-key.set-default",
        )
    return (None,) * 4


def implicit_rejections(scenario, operation):
    width = int(scenario.removeprefix("Declared").removeprefix("Bare").removeprefix("Self"))
    bare = scenario.startswith("Bare")
    refusal = (
        "mysql.index.maximum-key-parts"
        if width > 16
        else "mysql.foreign-key.explicit-target-columns" if bare else None
    )
    return None, None, refusal, "mariadb.foreign-key.unknown-primary-key" if bare else None


def prepare_sequences(corpus, app, groups):
    return prepare_ddl(
        corpus, app, groups, ["sequence-sources.json"], "Sequence", sequence_rejections
    )


def prepare_constraints(corpus, app, groups):
    return prepare_ddl(
        corpus,
        app,
        groups,
        ["constraint-sources.json"],
        "Constraint",
        constraint_rejections,
        with_error_number=True,
    )


def prepare_implicit(corpus, app, groups):
    return prepare_ddl(
        corpus,
        app,
        groups,
        ["implicit-key-sources.json"],
        "ImplicitKey",
        implicit_rejections,
        with_error_number=True,
    )
