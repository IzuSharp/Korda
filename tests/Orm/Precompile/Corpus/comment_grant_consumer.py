"""Physical comments, table privileges, role grants and their profile boundaries."""

from ddl_test_consumer import prepare as prepare_ddl


def rejections(scenario, operation):
    if scenario == "Inspect":
        return (None,) * 4
    if scenario == "Table":
        return None, "comment.on", None, None
    if scenario == "BareColumn":
        return ("comment.column.qualified",) + ("comment.on",) * 3
    if scenario in ("View", "MaterializedView", "Column", "Function", "Procedure"):
        return (None,) + ("comment.on",) * 3
    if scenario in ("GrantPublic", "RevokePublic"):
        return None, "sqlite.privileges", "mysql.privileges.public", None
    if scenario == "RevokeGrantOptionFor":
        return (
            None,
            "sqlite.privileges",
            "privileges.scoped-grant-option-revocation",
            "privileges.scoped-grant-option-revocation",
        )
    if scenario.startswith(("Grant", "Revoke")):
        return None, "sqlite.privileges", None, None
    raise ValueError(scenario)


def prepare(corpus, app, groups):
    return prepare_ddl(
        corpus,
        app,
        groups,
        ["d08-comment-grant-sources.json", "d09-comment-grant-sources.json"],
        "CommentGrant",
        rejections,
    )
