"""Create, drop and truncate table models and staged ALTER operations."""

from table_ddl_names import ALTER, CREATE, SECOND, TABLE, field, identifier


def model(owner, name):
    create = CREATE + '.Column("id",SqlTypes.Int32)'
    temp = f'Sql.CreateTemporaryTable("{TABLE}").Column("id",SqlTypes.Int32)'
    select = 'Sql.Select(Sql.Literal(7).As("id"))'
    relation = f'Sql.NamedTable(Sql.Name("{TABLE}"))'
    if owner == "CreateTable":
        if name.startswith("Get"):
            expr = {
                "GetComment": create
                + '.Comment("source comment").GetComment() is not null',
                "GetIfNotExists": f'Sql.CreateTableIfNotExists("{TABLE}").GetIfNotExists()',
                "GetOnCommit": temp + ".OnCommitDrop().GetOnCommit() is not null",
                "GetSelect": CREATE + f".As({select}).GetSelect() is not null",
                "GetStorage": CREATE + ".GetStorage() is null",
                "GetTable": CREATE + ".GetTable() is not null",
                "GetTableElements": CREATE + ".GetTableElements().IsEmpty",
                "GetTableScope": temp + ".GetTableScope() is not null",
                "GetTemporary": temp + ".GetTemporary()",
                "GetWithData": CREATE
                + f".As({select}).WithNoData().GetWithData() is not null",
            }[name]
            return inspect(expr)
        return {
            "WithComment": (
                create + '.WithComment(Sql.Comment("source comment"))',
                "CreateComment",
            ),
            "WithIfNotExists": (create + ".WithIfNotExists(true)", "ScopeInspection"),
            "WithOnCommit": (
                temp + ".WithOnCommit(SqlTableCommitAction.PreserveRows)",
                "CreateOnCommitPreserve",
            ),
            "WithSelect": (CREATE + f".WithSelect({select})", "CreatePopulated"),
            "WithStorage": (create + ".WithStorage(null)", "Create"),
            "WithTable": (
                'Sql.CreateTable("ddl_unused_source").WithTable('
                + relation
                + ').Column("id",SqlTypes.Int32)',
                "Create",
            ),
            "WithTableElements": (
                CREATE
                + '.WithTableElements(new SqlTableElement[] { Sql.Column(Sql.Name("id"),SqlTypes.Int32) })',
                "Create",
            ),
            "WithTableScope": (
                create + ".WithTableScope(SqlTableScope.Temporary)",
                "CreateTemporary",
            ),
            "WithTemporary": (create + ".WithTemporary(true)", "CreateTemporary"),
            "WithDataMode": (
                CREATE + f".As({select}).WithDataMode(SqlTableData.WithNoData)",
                "CreateEmpty",
            ),
        }[name]
    if owner == "DropTable":
        drop = f'Sql.DropTable("{TABLE}")'
        if name.startswith("Get"):
            expr = {
                "GetCascade": drop
                + ".Cascade().GetCascade() is SqlDependencyMode.Cascade",
                "GetIfExists": drop + ".WithIfExists(true).GetIfExists()",
                "GetTable": drop + ".GetTable() is not null",
                "GetTableScope": drop
                + ".WithTableScope(SqlTableScope.Temporary).GetTableScope() is not null",
                "GetTemporary": drop + ".WithTemporary(true).GetTemporary()",
            }[name]
            return inspect(expr)
        return {
            "WithCascade": (
                drop + ".WithCascade(SqlDependencyMode.Cascade)",
                "DropCascade",
            ),
            "WithIfExists": (drop + ".WithIfExists(true)", "Drop"),
            "WithTable": (
                'Sql.DropTable("ddl_unused_source").WithTable(' + relation + ")",
                "Drop",
            ),
            "WithTableScope": (
                drop + ".WithTableScope(SqlTableScope.Temporary)",
                "DropTemporary",
            ),
            "WithTemporary": (drop + ".WithTemporary(true)", "DropTemporary"),
        }[name]
    if owner == "Truncate":
        trunc = f'Sql.TruncateTable("{TABLE}")'
        if name.startswith("Get"):
            expr = {
                "GetCascade": trunc
                + ".Cascade().GetCascade() is SqlDependencyMode.Cascade",
                "GetRestartIdentity": trunc
                + ".RestartIdentity().GetRestartIdentity() is not null",
                "GetTable": "",
            }[name]
            if name == "GetTable":
                return (
                    f'Sql.TruncateTable("ddl_unused_source").WithTable((System.Collections.Generic.IEnumerable<Table>){trunc}.GetTable())',
                    "Truncate",
                )
            return inspect(expr)
        return {
            "WithCascade": (
                trunc + ".WithCascade(SqlDependencyMode.Restrict)",
                "TruncateRestrict",
            ),
            "WithRestartIdentity": (
                trunc + ".WithRestartIdentity(SqlIdentityRestart.Restart)",
                "TruncateRestartIdentity",
            ),
            "WithTable": (
                trunc
                + ".WithTable((System.Collections.Generic.IEnumerable<Table>)new Table[] { "
                + relation
                + f',Sql.NamedTable(Sql.Name("{SECOND}"))'
                + " })",
                "TruncateTwo",
            ),
        }[name]
    raise ValueError(owner)


def inspect(condition):
    return (
        CREATE + ".WithIfNotExists(" + condition + ').Column("id",SqlTypes.Int32)',
        "ScopeInspection",
    )


def stages(owner, b):
    name = b["MethodName"]
    args = [p["Type"] for p in b["Parameters"][1:]]
    obj = lambda index, text: identifier(args[index], text)
    staged = ALTER + '.AlterColumn("extra")'
    if owner == "CreateTable" and name in ("GetStorage", "WithStorage"):
        fragment = 'Sql.Fragment(PostgreSqlProfile.Create(),"WITH (fillfactor=75)")'
        table = CREATE + '.Column("id",SqlTypes.Int32)'
        extra = (
            (table + ".WithStorage(" + fragment + ")", "PgStorage")
            if name == "WithStorage"
            else inspect(
                table + ".WithStorage(" + fragment + ").GetStorage() is not null"
            )
        )
        return [model(owner, name), extra]
    if owner in ("CreateTable", "DropTable", "Truncate"):
        return [model(owner, name)]
    if owner == "CreateTableOnCommitStep":
        return [
            (
                f'Sql.CreateTemporaryTable("{TABLE}").Column("id",SqlTypes.Int32).{name}()',
                {
                    "OnCommitDeleteRows": "CreateOnCommitDelete",
                    "OnCommitDrop": "CreateOnCommitDrop",
                    "OnCommitPreserveRows": "CreateOnCommitPreserve",
                }[name],
            )
        ]
    if owner == "AlterTableAlterStep":
        arg = (
            "Sql.Literal(41)"
            if args and args[0].startswith("Korda.Orm.Field")
            else "41"
        )
        if name in ("DefaultValue", "Default", "SetDefault"):
            return [(staged + "." + name + "(" + arg + ")", "SetDefault")]
        if name == "Set":
            return [(staged + ".Set(SqlTypes.Int64)", "SetType")]
        if name == "SetGeneratedAlwaysAs":
            return [(staged + "." + name + "(" + arg + ")", "SetGenerated")]
        return [(staged + "." + name + "()", name)]
    if owner == "AlterTableAlterConstraintStep":
        return [(ALTER + '.AlterConstraint("ddl_chk").' + name + "()", name)]
    if owner == "AlterTableChangeStep":
        return [
            (
                ALTER + '.ChangeColumn("extra","revised").Set(SqlTypes.Int64)',
                "ChangeColumn",
            )
        ]
    if owner == "AlterTableDropStep":
        return [(ALTER + '.DropColumn("extra").' + name + "()", "DropColumn" + name)]
    if owner == "AlterTableRenameConstraintToStep":
        return [
            (
                ALTER + '.RenameConstraint("ddl_chk").To(' + obj(0, "revised_ck") + ")",
                "RenameConstraint",
            )
        ]
    if owner == "AlterTableRenameIndexToStep":
        return [
            (
                ALTER
                + '.RenameIndex("ddl_source_ix").To('
                + obj(0, "revised_ix")
                + ")",
                "RenameIndex",
            )
        ]
    if owner != "AlterTableStep":
        return []
    if (
        name in ("Alter", "AlterColumn", "AlterColumnIfExists", "AlterIfExists")
        and args[0] != "Korda.Orm.SqlConstraint"
    ):
        return [
            (
                ALTER + "." + name + "(" + obj(0, "extra") + ").SetDefault(41)",
                "SetDefault",
            )
        ]
    if name in ("Alter", "AlterConstraint"):
        return [
            (ALTER + "." + name + "(" + obj(0, "ddl_chk") + ").Enforced()", "Enforced")
        ]
    if name in ("Change", "ChangeColumn", "ChangeColumnIfExists", "ChangeIfExists"):
        second = obj(1, "revised").replace("SqlTypes.Int32", "SqlTypes.Int64")
        return [
            (
                ALTER
                + "."
                + name
                + "("
                + obj(0, "extra")
                + ","
                + second
                + ").Set(SqlTypes.Int64)",
                "ChangeColumn",
            )
        ]
    if name == "Comment":
        value = (
            'Sql.Comment("source comment")'
            if args[0] == "Korda.Orm.SqlComment"
            else '"source comment"'
        )
        return [(ALTER + ".Comment(" + value + ")", "AlterComment")]
    if name in (
        "Drop",
        "DropConstraint",
        "DropConstraintIfExists",
        "DropIfExists",
    ) and args[0] in ("Korda.Orm.SqlConstraint", "Korda.Orm.SqlName", "System.String"):
        return [(ALTER + "." + name + "(" + obj(0, "ddl_chk") + ")", "DropConstraint")]
    if name in ("DropPrimaryKey", "DropForeignKey", "DropUnique"):
        target = {
            "DropPrimaryKey": "ddl_pk",
            "DropForeignKey": "ddl_fk",
            "DropUnique": "ddl_uq",
        }[name]
        return [(ALTER + "." + name + "(" + obj(0, target) + ")", name)]
    if name == "RenameConstraint":
        return [
            (
                ALTER + ".RenameConstraint(" + obj(0, "ddl_chk") + ').To("revised_ck")',
                "RenameConstraint",
            )
        ]
    if name == "RenameIndex":
        return [
            (
                ALTER
                + ".RenameIndex("
                + obj(0, "ddl_source_ix")
                + ').To("revised_ix")',
                "RenameIndex",
            )
        ]
    return []
