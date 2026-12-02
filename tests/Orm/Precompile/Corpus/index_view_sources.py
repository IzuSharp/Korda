"""Exercise the original index and view source calls against named physical relations."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id
from object_ddl_names import name, inspect


TABLE = "ddl_idx_target"
INDEX = "ddl_idx_probe"
RENAMED_INDEX = "ddl_idx_new"
VIEW = "ddl_view_probe"
RENAMED_VIEW = "ddl_view_new"
C = f'Sql.CreateIndex("{INDEX}")'
A = f'Sql.AlterIndex("{INDEX}")'
D = f'Sql.DropIndex("{INDEX}")'
REL = f"Sql.NamedTable({name(TABLE)})"
BASE = C + f'.On("{TABLE}",new string[] {{"id"}})'
KEY = REL + '.Column("id",SqlTypes.Int32)'
INCLUDED = REL + '.Column("payload",SqlTypes.Int32)'
QUERY = 'Sql.Select(Sql.Literal(31).As("original"))'
PAIR = 'Sql.Select(Sql.Literal(31).As("original"),Sql.Literal(47).As("other"))'


def typed(kind, value):
    if kind == "System.String":
        return json.dumps(value)
    if kind == "Korda.Orm.SqlName":
        return name(value)
    if kind == "Korda.Orm.Table":
        return "Sql.NamedTable(" + name(value) + ")"
    if kind == "Korda.Orm.SqlIndex":
        return "Sql.Index(" + name(value) + ")"
    raise ValueError((kind, value))


def sequence(kind, type_, *items, expanded=False):
    if expanded and kind.endswith("[]"):
        return ",".join(items)
    expr = "new " + type_ + "[] { " + ",".join(items) + " }"
    if "IEnumerable" in kind:
        expr = "(System.Collections.Generic.IEnumerable<" + type_ + ">)" + expr
    return expr


def index_cases(owner, b):
    n = b["MethodName"]
    types = [x["Type"] for x in b["Parameters"]]
    if owner in ("DSL", "DSLContext"):
        if n == "Index":
            return [
                (
                    "Sql.CreateIndex(Sql.Index("
                    + name(INDEX)
                    + f')).On("{TABLE}",new string[] {{"id"}})',
                    "CreateIndex",
                )
            ]
        args = typed(types[0], INDEX) if types else ""
        cmd = f"Sql.{n}({args})"
        if n.startswith("Create"):
            cases = [
                (
                    cmd + f'.On("{TABLE}",new string[] {{"id"}})',
                    ("Unique" if "Unique" in n else "Create")
                    + "Index"
                    + ("Anonymous" if not types else ""),
                )
            ]
            if types and "IfNotExists" in n:
                cases.append((cases[0][0], "IndexPreserved"))
            return cases
        if n.startswith("Alter"):
            return [
                (cmd + f'.On("{TABLE}").RenameTo("{RENAMED_INDEX}")', "RenameIndex")
            ]
        return [(cmd + f'.On("{TABLE}")', "DropIndex")]
    args = types[1:]
    if owner in ("AlterIndexOnStep", "DropIndexOnStep"):
        on = ".On(" + typed(args[0], TABLE) + ")"
        return (
            [(A + on + f'.RenameTo("{RENAMED_INDEX}")', "RenameIndex")]
            if owner == "AlterIndexOnStep"
            else [(D + on, "DropIndex")]
        )
    if owner == "AlterIndexStep":
        return [
            (
                A + f'.On("{TABLE}").RenameTo(' + typed(args[0], RENAMED_INDEX) + ")",
                "RenameIndex",
            )
        ]
    if owner == "DropIndexCascadeStep":
        return [(D + f'.On("{TABLE}").{n}()', "DropIndex" + n)]
    if owner == "CreateIndexStep":
        target = typed(args[0], TABLE)
        if "SortField" in args[1]:
            values = sequence(args[1], "SortField", KEY + ".Desc()", expanded=True)
            return [(C + f".On({target},{values})", "IndexDescending")]
        member = "string" if "String" in args[1] else "SqlName"
        value = '"id"' if member == "string" else name("id")
        return [
            (
                C
                + ".On("
                + target
                + ","
                + sequence(args[1], member, value, expanded=True)
                + ")",
                "CreateIndex",
            )
        ]
    if owner == "CreateIndexIncludeStep":
        member = (
            "string"
            if "String" in args[0]
            else "SqlName"
            if "SqlName" in args[0]
            else "IField"
        )
        val = {"string": '"payload"', "SqlName": name("payload"), "IField": INCLUDED}[
            member
        ]
        return [
            (
                BASE
                + ".Include("
                + sequence(args[0], member, val, expanded=True)
                + ")",
                "IndexInclude",
            )
        ]
    if owner == "CreateIndexWhereStep":
        if n == "ExcludeNullKeys":
            return [(BASE + ".ExcludeNullKeys()", "IndexNonNull")]
        kind = args[0]
        if kind == "Korda.Orm.Condition":
            condition = "Sql.False()"
        elif "Condition" in kind:
            condition = sequence(
                kind, "Condition", "Sql.False()", "Sql.True()", expanded=True
            )
        elif "Nullable" in kind:
            condition = "Sql.Literal((bool?)false,SqlTypes.NullableBoolean)"
        elif "Field" in kind:
            condition = "Sql.Literal(false)"
        elif kind == "Korda.Orm.SqlFragment":
            condition = 'Sql.Fragment(PostgreSqlProfile.Create(),"id IS NOT NULL")'
        else:
            condition = (
                'PostgreSqlProfile.Create(),"id IS NOT NULL",new SqlTemplatePart[] {}'
            )
        return [
            (
                BASE + ".Where(" + condition + ")",
                "IndexPgPredicate"
                if "Profile" in kind or "Fragment" in kind
                else "IndexPredicate",
            )
        ]
    if owner == "CreateIndex":
        if n in ("GetIndex", "WithIndex"):
            old = 'Sql.CreateIndex("ddl_idx_unused")'
            return [
                (
                    old
                    + ".WithIndex("
                    + C
                    + ".GetIndex()!)"
                    + f'.On("{TABLE}",new string[] {{"id"}})',
                    "CreateIndex",
                )
            ]
        if n in ("GetTable", "WithTable"):
            return [
                (
                    C
                    + '.On("ddl_unused_source",new string[] {"id"}).WithTable('
                    + BASE
                    + ".GetTable()!)",
                    "CreateIndex",
                )
            ]
        if n in ("GetOn", "WithOn"):
            return [
                (
                    BASE
                    + ".WithOn((System.Collections.Generic.IEnumerable<SqlIndexKey>)"
                    + C
                    + f'.On("{TABLE}",new string[] {{"payload"}}).GetOn())',
                    "IndexPayload",
                )
            ]
        if n in ("GetInclude", "WithInclude"):
            return [
                (
                    BASE
                    + ".WithInclude((System.Collections.Generic.IEnumerable<SqlKeyColumn>)"
                    + BASE
                    + '.Include("payload").GetInclude())',
                    "IndexInclude",
                )
            ]
        if n in ("GetWhere", "WithWhere"):
            return [
                (
                    BASE + ".WithWhere(" + BASE + ".Where(Sql.False()).GetWhere())",
                    "IndexPredicate",
                )
            ]
        if n.startswith("Get"):
            flag = {
                "GetExcludeNullKeys": ".ExcludeNullKeys().GetExcludeNullKeys()",
                "GetIfNotExists": ".WithIfNotExists(true).GetIfNotExists()",
                "GetUnique": ".WithUnique(true).GetUnique()",
            }[n]
            return [inspect(BASE + flag)]
        return [
            (
                BASE + "." + n + "(true)",
                {
                    "WithIfNotExists": "CreateIndex",
                    "WithExcludeNullKeys": "IndexNonNull",
                    "WithUnique": "UniqueIndex",
                }[n],
            )
        ]
    if owner in ("AlterIndex", "DropIndex"):
        alter = owner == "AlterIndex"
        src = A if alter else D
        end = f'.RenameTo("{RENAMED_INDEX}")' if alter else ""
        on = f'.On("{TABLE}")'
        scenario = "RenameIndex" if alter else "DropIndex"
        if n in ("GetIndex", "WithIndex"):
            return [
                (
                    "Sql."
                    + owner
                    + '("ddl_idx_unused").WithIndex('
                    + src
                    + ".GetIndex()!)"
                    + on
                    + end,
                    scenario,
                )
            ]
        if n in ("GetOn", "WithOn"):
            return [(src + ".WithOn(" + src + on + ".GetOn()!)" + end, scenario)]
        if n == "GetIfExists":
            return [inspect(src + ".WithIfExists(true).GetIfExists()")]
        if n == "WithIfExists":
            return [(src + ".WithIfExists(true)" + on + end, scenario)]
        if n == "GetRenameTo":
            return [inspect(src + end + ".GetRenameTo() is not null")]
        if n == "WithRenameTo":
            return [
                (
                    src + on + ".WithRenameTo(Sql.Index(" + name(RENAMED_INDEX) + "))",
                    scenario,
                )
            ]
        if n == "GetCascade":
            return [
                inspect(src + ".Cascade().GetCascade() is SqlDependencyMode.Cascade")
            ]
        if n == "WithCascade":
            return [
                (
                    src + on + ".WithCascade(SqlDependencyMode.Restrict)",
                    "DropIndexRestrict",
                )
            ]
    raise ValueError((owner, n))


def view_entries(b):
    n = b["MethodName"]
    args = [p["Type"] for p in b["Parameters"]]
    target = typed(args[0], VIEW)
    query = QUERY
    scenario = "ViewSingle"
    columns = ""
    if len(args) > 1:
        kind = args[1]
        if "Func" in kind:
            ordinal = "Func`3" in kind
            query = PAIR if ordinal else QUERY
            if "SqlName>" in kind:
                fn = (
                    '(f,i)=>Sql.Name(i==0?"first":"second")'
                    if ordinal
                    else 'f=>Sql.Name("first")'
                )
            elif "String>" in kind:
                fn = '(f,i)=>i==0?"first":"second"' if ordinal else 'f=>"first"'
            else:
                fn = "(f,i)=>f" if ordinal else "f=>f"
            columns = "," + fn
            scenario = (
                ("OriginalPair" if ordinal else "OriginalSingle")
                if args[0] == "Korda.Orm.Table"
                else ("ViewPair" if ordinal else "ViewLabeled")
            )
        else:
            member = (
                "string"
                if "String" in kind
                else "SqlName"
                if "SqlName" in kind
                else "IField"
            )
            val = {
                "string": '"first"',
                "SqlName": name("first"),
                "IField": "Sql.NamedTable("
                + name(VIEW)
                + ').Column("first",SqlTypes.Int32)',
            }[member]
            if kind.endswith("[]"):
                # The higher-priority first/rest overload names its scalar first; use the
                # name of the declared params operand when selecting the complete array.
                param = b["Parameters"][1]["Name"]
                columns = "," + param + ": " + val
            else:
                columns = "," + sequence(kind, member, val)
            scenario = "ViewLabeled"
    cmd = f"Sql.{n}({target}{columns})"
    material = "Materialized" in n
    if n.startswith("Create"):
        label = ("Mat" if material else "") + scenario
        if "OrReplace" in n:
            label = "Replace" + label
        cases = [(cmd + ".As(" + query + ")", label)]
        if "IfNotExists" in n:
            cases.append(
                (
                    cmd + ".As(" + query + ")",
                    ("Mat" if material else "") + "ViewPreserved",
                )
            )
        return cases
    if n.startswith("Drop"):
        return [(cmd, "DropMat" if material else "DropView")]
    return [
        (
            cmd
            + (
                ".As(" + query + ")" if columns else '.RenameTo("' + RENAMED_VIEW + '")'
            ),
            ("AlterLabeled" if columns else "RenameMat" if material else "RenameView"),
        )
    ]


def view_cases(owner, b):
    n = b["MethodName"]
    args = [p["Type"] for p in b["Parameters"][1:]]
    if owner in ("DSL", "DSLContext"):
        return view_entries(b)
    c = f'Sql.CreateView("{VIEW}")'
    a = f'Sql.AlterView("{VIEW}")'
    d = f'Sql.DropView("{VIEW}")'
    if owner == "AlterViewStep":
        if n == "As":
            return [(a + ".As(" + QUERY + ")", "AlterBody")]
        if n == "Comment":
            return [
                (
                    a
                    + ".Comment("
                    + (
                        'Sql.Comment("view note")'
                        if "SqlComment" in args[0]
                        else '"view note"'
                    )
                    + ")",
                    "ViewComment",
                )
            ]
        if n == "RenameTo":
            return [
                (a + ".RenameTo(" + typed(args[0], RENAMED_VIEW) + ")", "RenameView")
            ]
    if owner == "CreateViewAsStep":
        if len(args) == 1:
            return [(c + ".As(" + QUERY + ")", "ViewSingle")]
        proj = 'Sql.Select(Sql.Literal(31).As("original")).Projection'
        sql = '"SELECT 31 AS original"'
        children = "new SqlTemplatePart[] {}"
        args_ = (
            "Sql.Fragment(PostgreSqlProfile.Create()," + sql + ")," + proj
            if "SqlFragment" in args[0]
            else "PostgreSqlProfile.Create()," + sql + "," + proj + "," + children
        )
        return [(c + ".As(" + args_ + ")", "ViewPgBody")]
    if owner == "DropViewStep":
        return [(d + "." + n + "()", "DropView" + n)]
    if owner in ("CreateView", "DropView", "AlterView"):
        src = {"CreateView": c, "DropView": d, "AlterView": a}[owner]
        end = {
            "CreateView": ".As(" + QUERY + ")",
            "DropView": "",
            "AlterView": '.RenameTo("' + RENAMED_VIEW + '")',
        }[owner]
        scenario = {
            "CreateView": "ViewSingle",
            "DropView": "DropView",
            "AlterView": "RenameView",
        }[owner]
        if n in ("GetView", "WithView"):
            return [
                (
                    "Sql."
                    + owner
                    + '("ddl_view_unused").WithView('
                    + src
                    + ".GetView()!)"
                    + end,
                    scenario,
                )
            ]
        if n == "GetIfExists":
            return [inspect(src + ".WithIfExists(true).GetIfExists()")]
        if n == "WithIfExists":
            return [(src + ".WithIfExists(true)" + end, scenario)]
        if n == "GetIfNotExists":
            return [inspect(src + ".WithIfNotExists(true).GetIfNotExists()")]
        if n == "WithIfNotExists":
            return [(src + ".WithIfNotExists(true)" + end, scenario)]
        if n == "GetMaterialized":
            return [inspect(src + ".WithMaterialized(true).GetMaterialized()")]
        if n == "WithMaterialized":
            return [
                (
                    src + ".WithMaterialized(true)" + end,
                    {
                        "CreateView": "MatViewSingle",
                        "DropView": "DropMat",
                        "AlterView": "RenameMat",
                    }[owner],
                ),
                (src + ".WithMaterialized(false)" + end, scenario + "Plain"),
            ]
        if n in ("GetFields", "WithFields"):
            fields = f'(System.Collections.Generic.IEnumerable<SqlViewField>)Sql.CreateView("{VIEW}",new string[] {{"first"}}).GetFields()'
            if n == "GetFields" and owner == "AlterView":
                fields = f'(System.Collections.Generic.IEnumerable<SqlViewField>)Sql.AlterView(Sql.NamedTable({name(VIEW)}),new IField[] {{Sql.NamedTable({name(VIEW)}).Column("first",SqlTypes.Int32)}}).GetFields()'
            return [
                (
                    src + ".WithFields(" + fields + ").As(" + QUERY + ")",
                    "AlterLabeled" if owner == "AlterView" else "ViewLabeled",
                )
            ]
        if n == "GetOrReplace":
            return [inspect(c + ".WithOrReplace(true).GetOrReplace()")]
        if n == "WithOrReplace":
            return [
                (c + ".WithOrReplace(true).As(" + QUERY + ")", "ReplaceView"),
                (c + ".WithOrReplace(false).As(" + QUERY + ")", "ViewSingle"),
            ]
        if n == "GetQuery":
            return [inspect(c + ".As(" + QUERY + ").GetQuery() is not null")]
        if n == "WithQuery":
            return [(c + ".WithQuery(" + QUERY + ")", "ViewSingle")]
        if n == "GetAs":
            return [inspect(a + ".As(" + QUERY + ").GetAs() is not null")]
        if n == "WithAs":
            return [(a + ".WithAs(" + QUERY + ")", "AlterBody")]
        if n == "GetRenameTo":
            return [
                inspect(
                    a + '.RenameTo("' + RENAMED_VIEW + '").GetRenameTo() is not null'
                )
            ]
        if n == "WithRenameTo":
            return [(a + ".WithRenameTo(" + name(RENAMED_VIEW) + ")", "RenameView")]
        if n == "GetComment":
            return [inspect(a + '.Comment("view note").GetComment() is not null')]
        if n == "WithComment":
            return [(a + '.WithComment(Sql.Comment("view note"))', "ViewComment")]
        if n == "GetCascade":
            return [inspect(d + ".Cascade().GetCascade() is SqlDependencyMode.Cascade")]
        if n == "WithCascade":
            return [
                (d + ".WithCascade(SqlDependencyMode.Restrict)", "DropViewRestrict")
            ]
    raise ValueError((owner, n))


def write(directory, family, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    payload = json.loads(
        (
            Path(__file__).resolve().parents[4]
            / f"src/Orm/Language/Catalog/operations/{family}.json"
        ).read_bytes()
    )
    groups = defaultdict(list)
    rows = []
    for row in payload["Signatures"]:
        if (
            row["Disposition"]
            in ("non-language", "unsupported-mode", "source-unavailable")
            or only is not None
            and row["Id"] not in only
        ):
            continue
        owner = row["DeclaringType"].split(".")[-1]
        for n, b in enumerate(row["CSharpMethods"]):
            for i, (expr, scenario) in enumerate(
                (index_cases if family == "D04" else view_cases)(owner, b)
            ):
                prelude = ""
                if family == "D04" and (
                    (
                        owner == "CreateIndexStep"
                        and "SortField" in b["Parameters"][-1]["Type"]
                    )
                    or (
                        owner == "CreateIndexIncludeStep"
                        and "IField" in b["Parameters"][-1]["Type"]
                    )
                ):
                    prelude = f"var target=Table.Define({name(TABLE)}); "
                    if owner == "CreateIndexIncludeStep":
                        expr = expr.replace(
                            BASE,
                            C + '.On(target,target.Column("id",SqlTypes.Int32).Asc())',
                        )
                    expr = expr.replace(REL, "target")
                if (
                    family == "D05"
                    and owner not in ("DSL", "DSLContext")
                    and "Ddl.MaterializedView" in b["Parameters"][0]["Type"]
                ):
                    for verb in ["Create", "Alter", "Drop"]:
                        expr = expr.replace(
                            "Sql." + verb + "View(", "Sql." + verb + "MaterializedView("
                        )
                    if b["MethodName"] == "GetFields" and owner == "AlterView":
                        fields = f'(System.Collections.Generic.IEnumerable<SqlViewField>)Sql.CreateMaterializedView("{VIEW}",new string[] {{"first"}}).GetFields()'
                        expr = f'Sql.AlterMaterializedView("{VIEW}").WithFields((System.Collections.Generic.IEnumerable<SqlViewField>)Sql.AlterMaterializedView("{VIEW}").WithFields({fields}).GetFields()).As({QUERY})'
                    scenario = {
                        "DropView": "DropMat",
                        "DropViewCascade": "DropMatCascade",
                        "DropViewRestrict": "DropMatRestrict",
                        "RenameView": "RenameMat",
                        "ViewSingle": "MatViewSingle",
                        "ViewLabeled": "MatViewLabeled",
                        "ViewPgBody": "MatViewPgBody",
                        "AlterLabeled": "AlterMatLabeled",
                        "AlterBody": "AlterMatBody",
                        "ViewComment": "MatComment",
                        "ReplaceView": "MatReplace",
                    }.get(scenario, scenario)
                scenario = scenario.removesuffix("Plain")
                rejected = (
                    row["OperationId"]
                    == "d05.entry.create-or-replace-materialized-view"
                    or scenario == "MatReplace"
                )
                prefix = (
                    "UnsupportedIndexViews" if rejected else "IndexViews"
                ) + family
                group = f"{prefix}{sum(r['group'].startswith(prefix) for r in rows) // 16:02}"
                method = "Verify" + owner + row["Id"].rsplit(".", 1)[-1] + f"m{n}c{i}"
                groups[group].append(
                    (
                        method,
                        "{ "
                        + prelude
                        + expr
                        + ".ToCommand().Execute(session); return 1; }",
                        1,
                        False,
                    )
                )
                rows.append(
                    dict(
                        source=row["Id"],
                        operation=row["OperationId"],
                        group=group,
                        method=method,
                        symbol=documentation_id(b),
                        scenario=scenario,
                        noSupportedProfile=rejected,
                    )
                )
    write_groups(
        directory,
        groups,
        "Check the indexed keys and view output after ordinary execution.",
    )
    (directory / (family.lower() + "-index-view-sources.json")).write_text(
        json.dumps(rows, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
