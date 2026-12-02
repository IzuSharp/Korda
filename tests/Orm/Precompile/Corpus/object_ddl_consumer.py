"""Expected provider boundaries for catalog, schema, domain and type DDL."""

from ddl_test_consumer import prepare as prepare_ddl


def rejections(scenario, operation):
    unguarded = scenario.endswith("Unguarded")
    scenario = scenario.removesuffix("Unguarded")
    guarded = not unguarded and operation.endswith(
        ("-if-exists", ".WithIfExists", "-if-not-exists", ".WithIfNotExists")
    )
    if scenario == "Inspect":
        return (None,) * 4
    if scenario in ("AlterSchema", "AlterDatabase"):
        return (
            "postgresql.alter.if-exists" if guarded else None,
            "sqlite.alter.action",
            "alter.namespace.rename",
            "alter.namespace.rename",
        )
    if scenario in ("CreateSchema", "CreateDatabase"):
        return (
            "create.if-not-exists"
            if guarded and scenario == "CreateDatabase"
            else None,
            "create.namespace",
            None,
            None,
        )
    if scenario in (
        "DropSchema",
        "DropDatabase",
        "DropSchemaCascade",
        "DropSchemaRestrict",
    ):
        restriction = (
            "ddl.cascade-restrict"
            if scenario in ("DropSchemaCascade", "DropSchemaRestrict")
            else None
        )
        return (None, "sqlite.drop.object", restriction, restriction)
    if scenario.startswith("Create") or scenario in ("DomainDefault", "DomainCheck"):
        return (
            "create.if-not-exists"
            if guarded or scenario in ("CreateDomainIfAbsent", "CreateEnumIfAbsent")
            else None,
        ) + ("create.postgresql-object",) * 3
    if scenario.startswith(("DropType", "DropDomain")) and scenario not in (
        "DropDomainNotNull",
        "DropDomainDefault",
    ):
        return (None, "sqlite.drop.object", "mysql.drop.object", "mysql.drop.object")
    if "Domain" in scenario:
        pg = (
            "postgresql.alter.if-exists"
            if scenario == "RenameDomain" and guarded
            else "alter.rename-constraint.if-exists"
            if scenario == "DomainRenameCheckIfExists"
            else None
        )
        return (pg, "sqlite.alter.action", "alter.domain", "alter.domain")
    if scenario in ("EnumAddValue", "EnumRenameValue", "EnumSetSchema", "RenameEnum"):
        return (
            "postgresql.alter.if-exists"
            if scenario == "RenameEnum" and guarded
            else None,
            "sqlite.alter.action",
            "alter.standalone-type",
            "alter.standalone-type",
        )
    raise ValueError(scenario)


def prepare(corpus, app, groups):
    return prepare_ddl(
        corpus,
        app,
        groups,
        ["d02-object-sources.json", "d03-object-sources.json"],
        "ObjectDdl",
        rejections,
    )
