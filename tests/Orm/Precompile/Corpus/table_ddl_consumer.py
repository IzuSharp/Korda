"""Observe the actual server schema or the declared profile error after ordinary and compiled table DDL."""

from ddl_test_consumer import prepare as prepare_ddl


FAMILIES = ("PostgreSql", "Sqlite", "MySql", "MariaDb")


def rejections(scenario, operation):
    """Each entry is the renderer boundary that must leave both disposable tables unchanged."""
    if scenario == "DropAbsent":
        return (None,) * 4
    if scenario == "PgStorage":
        return (None,) + ("Sql.Fragment",) * 3
    if scenario.startswith("Refused"):
        return ("drop.temporary-only",) * 4
    if scenario == "AddBefore":
        return ("alter.add.position",) * 4
    if scenario in ("AddFirst", "AddAfter"):
        return ("alter.add.position", "alter.add.position", None, None)
    if scenario in ("CreateGlobal", "CreateLocal"):
        return (None,) + ("create.temporary.scope",) * 3
    if scenario.startswith("CreateOnCommit"):
        return (None,) + ("table.on-commit",) * 3
    if scenario in (
        "DropCascade",
        "DropRestrict",
        "DropColumnCascade",
        "DropColumnRestrict",
    ):
        return (None,) + ("ddl.cascade-restrict",) * 3
    if scenario.startswith("Truncate"):
        my = None if scenario == "Truncate" else "truncate.options"
        return (None, "truncate.identity-and-triggers", my, my)
    if scenario == "RenameColumn" and operation.endswith("-if-exists"):
        return ("alter.column.if-exists",) * 3 + (None,)
    if scenario == "ChangeColumn" and operation.endswith("-if-exists"):
        return (None, "sqlite.alter.action", "alter.change-column.if-exists", None)
    if scenario == "SetDefault" and operation.endswith("-if-exists"):
        return (
            "alter.column.if-exists",
            "sqlite.alter.action",
            "alter.column.if-exists",
            None,
        )
    if scenario == "DropConstraint" and operation.endswith("-if-exists"):
        return (None, "sqlite.alter.action", "alter.drop-constraint", None)
    if scenario == "Add" and operation.endswith("-if-exists"):
        return (None, "alter.if-exists", "alter.if-exists", None)
    if scenario == "DropColumn" and operation.endswith("-if-exists"):
        return (None, "alter.drop.if-exists", "alter.drop.if-exists", None)
    if scenario == "AddIfAbsent":
        return (None, "alter.add.if-not-exists", "alter.add.if-not-exists", None)
    if scenario in ("CreateComment", "CreateIndex"):
        rule = (
            "sqlite.table-comment.no-catalog-metadata"
            if scenario == "CreateComment"
            else "create.inline-index.separate-statement"
        )
        return (None, rule, None, None)
    if scenario in ("Enforced", "NotEnforced"):
        return (None, "sqlite.alter.action", None, "alter.constraint-enforcement")
    mysql_both = {
        "SetGenerated": "alter.generated-expression",
        "DropGenerated": "alter.generated-expression",
        "DropIdentity": "alter.identity.complete-column-and-key",
        "SetGeneratedAlwaysAsIdentity": "alter.identity.complete-column-and-key",
        "SetGeneratedByDefaultAsIdentity": "alter.identity.complete-column-and-key",
        "DropNotNull": "alter.nullability",
        "SetNotNull": "alter.nullability",
        "RenameConstraint": "alter.rename-constraint",
    }
    if scenario in mysql_both:
        return (None, "sqlite.alter.action", mysql_both[scenario], mysql_both[scenario])
    if scenario in (
        "SetDefault",
        "DropDefault",
        "SetType",
        "ChangeColumn",
        "RenameIndex",
        "AddTwo",
        "AddConstraint",
        "DropColumns",
        "DropConstraint",
        "DropForeignKey",
        "DropPrimaryKey",
        "DropUnique",
        "AlterComment",
    ):
        return (None, "sqlite.alter.action", None, None)
    if scenario in (
        "RenameColumn",
        "DropColumn",
        "Create",
        "Drop",
        "Add",
        "ScopeInspection",
        "Metadata",
        "CreatePopulated",
        "CreateConstraint",
        "CreateUnique",
        "CreateEmpty",
        "CreateTemporary",
        "RenameTable",
        "DropTemporary",
    ):
        return (None,) * 4
    raise ValueError(scenario)


def prepare(corpus, app, groups):
    return prepare_ddl(
        corpus,
        app,
        groups,
        ["table-ddl-sources.json"],
        "TableDdl",
        rejections,
        with_error_number=True,
    )
