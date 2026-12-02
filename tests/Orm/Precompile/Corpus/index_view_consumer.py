"""Provider-specific DDL boundaries for physical index and view controls."""

from ddl_test_consumer import prepare as prepare_ddl


def rejections(scenario, operation):
    guarded = operation.endswith(
        ("-if-exists", ".WithIfExists", "-if-not-exists", ".WithIfNotExists")
    )
    if scenario in (
        "Inspect",
        "IndexDescending",
        "IndexInclude",
        "IndexPayload",
        "DropView",
    ):
        return (None,) * 4
    if scenario in (
        "CreateIndex",
        "UniqueIndex",
        "IndexPreserved",
        "CreateIndexAnonymous",
        "UniqueIndexAnonymous",
    ):
        return (
            "index.unnamed" if guarded and scenario.endswith("Anonymous") else None,
            None,
            "create.if-not-exists" if guarded else None,
            None,
        )
    if scenario == "DropIndex":
        return (None, None, "mysql.drop.index-target" if guarded else None, None)
    if scenario in (
        "DropIndexCascade",
        "DropIndexRestrict",
        "DropViewCascade",
        "DropViewRestrict",
    ):
        return (None,) + ("ddl.cascade-restrict",) * 3
    if scenario == "IndexNonNull":
        return (None, None, "index.exclude-null-keys", "index.exclude-null-keys")
    if scenario == "IndexPredicate":
        return (None, None, "index.predicate", "index.predicate")
    if scenario in ("IndexPgPredicate", "ViewPgBody", "MatViewPgBody"):
        return (None,) + ("Sql.Fragment",) * 3
    if scenario == "RenameIndex":
        conditional = "mysql.conditional-index-rename" if guarded else None
        return (None, "sqlite.rename-index", conditional, conditional)
    if scenario.startswith("DropMat"):
        return (None, "sqlite.drop.object", "mysql.drop.object", "mysql.drop.object")
    if scenario in ("RenameMat", "MatComment", "AlterMatBody", "AlterMatLabeled"):
        return (None,) + ("alter.materialized-view",) * 3
    if scenario in ("MatReplace", "ReplaceMatViewLabeled"):
        return ("create.or-replace",) + ("create.postgresql-object",) * 3
    if scenario.startswith("Mat"):
        return (None,) + ("create.postgresql-object",) * 3
    if scenario == "ViewComment":
        return (None,) + ("comment.on",) * 3
    if scenario == "RenameView":
        return (
            None,
            "sqlite.alter.action",
            "rename.view.mysql" if guarded else None,
            None,
        )
    if scenario in ("AlterBody", "AlterLabeled"):
        return (
            None,
            "alter.view-as.multiple-commands",
            "alter.view-as.multiple-commands",
            None,
        )
    if scenario.startswith("Replace"):
        return (None, "create.or-replace", None, None)
    if scenario in (
        "ViewLabeled",
        "ViewPair",
        "ViewSingle",
        "OriginalPair",
        "OriginalSingle",
        "ViewPreserved",
    ):
        return (None, None, "create.if-not-exists" if guarded else None, None)
    raise ValueError(scenario)


def prepare(corpus, app, groups):
    return prepare_ddl(
        corpus,
        app,
        groups,
        ["d04-index-view-sources.json", "d05-index-view-sources.json"],
        "IndexView",
        rejections,
        with_error_number=True,
    )
