"""Build table DDL from each pinned spelling with explicit overloads and observable schema effects."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


from table_ddl_names import (
    ALTER,
    CREATE,
    SECOND,
    TABLE,
    collection,
    field,
    identifier,
    list_or_name,
    sql_name,
)
from table_ddl_models import stages


def entries(row, b):
    method = b["MethodName"]
    types = [p["Type"] for p in b["Parameters"]]
    if method.startswith("Truncate"):
        multi = len(types) > 1 or types[0].endswith("[]") or "IEnumerable" in types[0]
        if types == ["Korda.Orm.Table[]"]:
            if method == "Truncate":
                items = "tables: " + identifier("Korda.Orm.Table", TABLE)
                multi = False
            else:
                items = (
                    identifier("Korda.Orm.Table", TABLE)
                    + ","
                    + identifier("Korda.Orm.Table", SECOND)
                )
        elif len(types) > 1:
            items = identifier(types[0], TABLE) + "," + list_or_name(types[1], SECOND)
        else:
            items = list_or_name(types[0], TABLE, *([SECOND] if multi else []))
        return f"Sql.{method}({items})", "TruncateTwo" if multi else "Truncate"
    cmd = f"Sql.{method}({identifier(types[0], TABLE)})"
    if method.startswith("Create"):
        flavor = (
            "Global"
            if "Global" in method
            else "Local"
            if "Local" in method
            else "Temporary"
            if "Temporary" in method
            else ""
        )
        return cmd + '.Column("id",SqlTypes.Int32)', "Create" + flavor
    if method.startswith("Drop"):
        flavor = (
            "Scoped"
            if "Global" in method or "Local" in method
            else "Temporary"
            if "Temporary" in method
            else ""
        )
        if flavor == "Scoped":
            # These four scopes have no direct execution target in the pinned profiles.
            # Consume the exposed scope in a supported command; the separate Off control
            # executes the unmodified DROP and checks the four exact rejections.
            scope = "GlobalTemporary" if "Global" in method else "LocalTemporary"
            return (
                f'Sql.CreateTable("{TABLE}").WithIfNotExists({cmd}.GetTableScope() is not null).Column("id",SqlTypes.Int32)',
                "Refused" + scope + ("IfExists" if "IfExists" in method else ""),
            )
        return cmd, "Drop" + flavor
    return cmd + '.AddColumn("extra",SqlTypes.NullableInt32)', "Add"


def table_options(b):
    method = b["MethodName"]
    types = [p["Type"] for p in b["Parameters"]]
    root = "SqlTableOptions."
    if method.startswith("get_"):
        exp, expected = {
            "get_OnCommit": (
                "GlobalTemporaryTable(SqlTableCommitAction.Drop).OnCommit.HasValue",
                True,
            ),
            "get_Select": (
                'View(Sql.Select(Sql.Literal(9)),"stored SQL").Select is not null',
                True,
            ),
            "get_Source": ('View("stored SQL").Source!', "stored SQL"),
            "get_Type": ("LocalTemporaryTable().Type", (3,)),
        }[method]
    elif not types:
        if method in (
            "Table",
            "LocalTemporaryTable",
            "GlobalTemporaryTable",
            "TemporaryTable",
            "Expression",
        ):
            exp = method + "().Type"
            expected = (
                {
                    "Table": 0,
                    "LocalTemporaryTable": 3,
                    "GlobalTemporaryTable": 2,
                    "TemporaryTable": 2,
                    "Expression": 7,
                }[method],
            )
        else:
            exp = method + "().Source is null"
            expected = True
    elif method == "Of":
        exp = "Of(SqlTableType.Temporary).Type"
        expected = (2,)
    elif method in ("GlobalTemporaryTable", "TemporaryTable"):
        exp = method + "(SqlTableCommitAction.Drop).OnCommit!.Value"
        expected = (2,)
    else:
        args = (
            '"stored SQL"'
            if len(types) == 1
            else "Sql.Select(Sql.Literal(17)),"
            + ('static _ => "stored SQL"' if "Func" in types[-1] else '"stored SQL"')
        )
        exp = method + "(" + args + ").Source!"
        expected = "stored SQL"
    expr = root + exp
    if isinstance(expected, tuple):
        expr = "(int)" + expr
        expected = expected[0]
    return (
        f"{{ var result=Sql.Select(Sql.Literal({expr})).Single(session); return result == {json.dumps(expected)} ? 1 : 0; }}",
        "Metadata",
    )


def create_elements(b):
    name = b["MethodName"]
    args = [p["Type"] for p in b["Parameters"][1:]]
    create = CREATE + '.Column("id",SqlTypes.Int32)'
    if name == "Column":
        col = identifier(args[0], "id")
        return CREATE + ".Column(" + col + (
            ",SqlTypes.Int32" if len(args) > 1 else ""
        ) + ")", "Create"
    if name == "Columns":
        if args[0] == "Korda.Orm.IField[]":
            return CREATE + ".Columns(" + field("id") + ")", "Create"
        if "IField" in args[0]:
            return CREATE + ".Columns(" + list_or_name(args[0], "id") + ")", "Create"
        return CREATE + ".Columns(" + list_or_name(
            args[0], "id"
        ) + ").As(Sql.Select(Sql.Literal(7)))", "CreatePopulated"
    if name in ("PrimaryKey", "Unique"):
        val = (
            field("id")
            if args[0] == "Korda.Orm.IField[]"
            else list_or_name(args[0], "id")
        )
        return create + "." + name + "(" + val + ")", "CreateUnique"
    if name == "Check":
        return create + ".Check(Sql.Literal(3).Gt(Sql.Literal(1)))", "Create"
    if name.startswith("Constraint"):
        constraint = identifier("Korda.Orm.SqlConstraint", "ddl_chk")
        value = (
            collection(args[0], "SqlConstraint", constraint)
            if name == "Constraints"
            else constraint
        )
        return create + "." + name + "(" + value + ")", "CreateConstraint"
    if name == "TableElements":
        col = '(SqlTableElement)Sql.Column(Sql.Name("id"),SqlTypes.Int32)'
        return CREATE + ".TableElements(" + collection(
            args[0], "SqlTableElement", col
        ) + ")", "Create"
    if name.startswith("Index"):
        index = (
            f'Sql.CreateIndex("ddl_source_ix").On("{TABLE}",new string[] {{ "id" }})'
        )
        if name == "Indexes":
            index = collection(
                args[0], "DdlBuilder<Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index>", index
            )
        return create + "." + name + "(" + index + ")", "CreateIndex"
    raise ValueError(name)


def fixtures(row, b):
    owner = row["DeclaringType"].split(".")[-1]
    n = b["MethodName"]
    if owner in ("DSL", "DSLContext"):
        command, scenario = entries(row, b)
        if scenario.startswith("Refused"):
            direct = f"Sql.{n}({identifier(b['Parameters'][0]['Type'], TABLE)})"
            return [(command, "ScopeInspection"), (direct, scenario)]
        if n == "DropTableIfExists":
            return [(command, scenario), (command, "DropAbsent")]
        if n == "CreateTableIfNotExists":
            return [(command, scenario), (command, "ScopeInspection")]
        return [(command, scenario)]
    if owner == "TableOptions":
        return [table_options(b)]
    if owner == "CreateTableElementListStep":
        return [create_elements(b)]
    if owner in ("CreateTableAsStep", "CreateTableWithDataStep"):
        command = CREATE + '.As(Sql.Select(Sql.Literal(7).As("id")))'
        if n != "As":
            command += "." + n + "()"
        return [(command, "CreateEmpty" if n == "WithNoData" else "CreatePopulated")]
    if owner == "CreateTableCommentStep":
        value = (
            'Sql.Comment("source comment")'
            if b["Parameters"][-1]["Type"] == "Korda.Orm.SqlComment"
            else '"source comment"'
        )
        return [
            (
                CREATE + '.Column("id",SqlTypes.Int32).Comment(' + value + ")",
                "CreateComment",
            )
        ]
    if owner == "DropTableStep":
        return [(f'Sql.DropTable("{TABLE}").{n}()', "Drop" + n)]
    if owner in ("TruncateIdentityStep", "TruncateCascadeStep"):
        return [(f'Sql.TruncateTable("{TABLE}").{n}()', "Truncate" + n)]
    if owner == "AlterTableAddStep":
        args = b["Parameters"][1:]
        val = identifier(args[0]["Type"], "id") if args else ""
        return [
            (
                ALTER
                + '.AddColumn("extra",SqlTypes.NullableInt32).'
                + n
                + "("
                + val
                + ")",
                "Add" + n,
            )
        ]
    if owner == "AlterTableStep":
        args = [p["Type"] for p in b["Parameters"][1:]]
        if n in ("Add", "AddColumn", "AddIfNotExists", "AddColumnIfNotExists"):
            kind = args[0]
            if "SqlTableElement" in kind:
                x = '(SqlTableElement)Sql.Column(Sql.Name("extra"),SqlTypes.NullableInt32)'
                if kind.endswith("[]"):
                    return [
                        (
                            ALTER
                            + ".Add("
                            + x
                            + ","
                            + x.replace('"extra"', '"other"')
                            + ")",
                            "AddTwo",
                        )
                    ]
                val = (
                    collection(kind, "SqlTableElement", x)
                    if "IEnumerable" in kind
                    else x
                )
            elif kind == "Korda.Orm.SqlConstraint":
                return [
                    (
                        ALTER + ".Add(" + identifier(kind, "ddl_chk") + ")",
                        "AddConstraint",
                    )
                ]
            else:
                val = identifier(kind, "extra") + (
                    ",SqlTypes.Int32" if len(args) > 1 else ""
                )
            return [
                (
                    ALTER + "." + n + "(" + val + ")",
                    "AddIfAbsent" if "IfNotExists" in n else "Add",
                )
            ]
        if (
            n
            in (
                "Drop",
                "DropColumn",
                "DropColumnIfExists",
                "DropColumns",
                "DropIfExists",
            )
            and args[0] != "Korda.Orm.SqlConstraint"
        ):
            multi = args[0].endswith("[]") or "IEnumerable" in args[0]
            value = (
                field("extra") + "," + field("other")
                if args[0] == "Korda.Orm.IField[]"
                else list_or_name(args[0], "extra", *(["other"] if multi else []))
            )
            return [
                (
                    ALTER + "." + n + "(" + value + ")",
                    "DropColumns" if multi else "DropColumn",
                )
            ]
        if n in ("RenameColumn", "RenameColumnIfExists", "RenameTo"):
            if n == "RenameTo":
                return [
                    (
                        ALTER + ".RenameTo(" + identifier(args[0], SECOND) + ")",
                        "RenameTable",
                    )
                ]
            return [
                (
                    ALTER
                    + "."
                    + n
                    + "("
                    + identifier(args[0], "extra")
                    + ').To("revised")',
                    "RenameColumn",
                )
            ]
    if owner == "AlterTableRenameColumnToStep":
        return [
            (
                ALTER
                + '.RenameColumn("extra").To('
                + identifier(b["Parameters"][-1]["Type"], "revised")
                + ")",
                "RenameColumn",
            )
        ]
    return stages(owner, b)


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    path = (
        Path(__file__).resolve().parents[4]
        / "src/Orm/Language/Catalog/operations/D01.json"
    )
    groups = defaultdict(list)
    rows = []
    for row in json.loads(path.read_bytes())["Signatures"]:
        if (
            row["Disposition"]
            in ("non-language", "unsupported-mode", "source-unavailable")
            or only is not None
            and row["Id"] not in only
        ):
            continue
        for n, b in enumerate(row["CSharpMethods"]):
            for i, (command, scenario) in enumerate(fixtures(row, b)):
                if scenario == "Metadata":
                    source = command
                else:
                    source = (
                        "{ " + command + ".ToCommand().Execute(session); return 1; }"
                    )
                name = (
                    "Verify"
                    + row["DeclaringType"].split(".")[-1]
                    + row["Id"].rsplit(".", 1)[-1]
                    + f"m{n}c{i}"
                )
                negative = scenario == "AddBefore" or scenario.startswith("Refused")
                prefix = "TableUnsupported" if negative else "TableDefinition"
                group = f"{prefix}{sum(r['group'].startswith(prefix) for r in rows) // 16:02}"
                groups[group].append((name, source, 1, False))
                rows.append(
                    dict(
                        group=group,
                        method=name,
                        source=row["Id"],
                        operation=row["OperationId"],
                        symbol=documentation_id(b),
                        scenario=scenario,
                        noSupportedProfile=negative,
                    )
                )
    write_groups(
        directory, groups, "Compare the schema effect of each original table operation."
    )
    (directory / "table-ddl-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
