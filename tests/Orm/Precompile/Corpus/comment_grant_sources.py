"""Bind upstream comment and privilege declarations to commands on physical objects."""

from collections import defaultdict
from pathlib import Path
import json
import sys
from cte_degrees import write_groups
from scalar_operators import documentation_id
from object_ddl_names import inspect, name

TABLE = "ddl_d08_target"
VIEW = "ddl_d08_view"
MAT = "ddl_d08_mat"
PROC = "ddl_d08_proc"
FUNC = "ddl_d08_function"
USER = "ddl_d09_consumer"
ROLE = "ddl_d09_reader"
NOTE = '"reader\'s annotation"'
TABLE_COMMENT = f'Sql.CommentOnTable("{TABLE}")'
FIELD = f'Sql.NamedTable({name(TABLE)}).Column("id",SqlTypes.Int32)'
VIEW_COMMENT = f'Sql.CommentOnView("{VIEW}")'
FUNC_BASE = f"Sql.CommentOnFunction({name(FUNC)}, new SqlTypeDescriptor[]{{}})"
PROC_BASE = f"Sql.CommentOnProcedure({name(PROC)}, new SqlTypeDescriptor[]{{}})"
PARAM = f"new RoutineParameterMetadata(null,SqlTypes.Int32.Descriptor,RoutineParameterMode.Input,true,true)"


def subject(kind, text):
    return (
        json.dumps(text)
        if kind == "System.String"
        else name(text)
        if kind == "Korda.Orm.SqlName"
        else "Sql.NamedTable(" + name(text) + ")"
    )


def comments(r, b):
    o = r["DeclaringType"].split(".")[-1]
    n = b["MethodName"]
    ts = [p["Type"] for p in b["Parameters"]]
    if o == "Comment":
        return [(TABLE_COMMENT + ".Is(Sql.Comment(" + NOTE + ").Text)", "Table")]
    if o in ("DSL", "DSLContext"):
        if n == "Comment":
            return [(TABLE_COMMENT + ".Is(Sql.Comment(" + NOTE + "))", "Table")]
        kind = n.removeprefix("CommentOn")
        targets = {"Table": TABLE, "View": VIEW, "MaterializedView": MAT}
        if kind == "Column":
            a = {
                "Korda.Orm.IField": FIELD,
                "Korda.Orm.SqlName": 'Sql.Name("' + TABLE + '","id")',
                "System.String": '"id"',
            }[ts[0]]
            source = "Sql.CommentOnColumn(" + a + ")"
            return (
                [(source + ".Is(" + NOTE + ")", "Column")]
                if ts[0] != "System.String"
                else [
                    (source + ".Is(" + NOTE + ")", "BareColumn"),
                    (source + ".WithField(" + FIELD + ").Is(" + NOTE + ")", "Column"),
                ]
            )
        return [
            (
                "Sql." + n + "(" + subject(ts[0], targets[kind]) + ").Is(" + NOTE + ")",
                kind,
            )
        ]
    if o == "CommentOnIsStep":
        arg = "Sql.Comment(" + NOTE + ")" if ts[-1] == "Korda.Orm.SqlComment" else NOTE
        return [(TABLE_COMMENT + ".Is(" + arg + ")", "Table")]
    if o == "CommentOnRoutineParametersStep":
        arg = PARAM
        if "IEnumerable" in ts[-1]:
            arg = (
                "(System.Collections.Generic.IEnumerable<RoutineParameterMetadata>)"
                + "new RoutineParameterMetadata[]{"
                + PARAM
                + "}"
            )
        return [(FUNC_BASE + ".Parameters(" + arg + ").Is(" + NOTE + ")", "Function")]
    if n in ("GetComment", "WithComment"):
        return [
            (
                TABLE_COMMENT
                + ".WithComment("
                + TABLE_COMMENT
                + ".Is("
                + NOTE
                + ").GetComment())",
                "Table",
            )
        ]
    if n == "GetField":
        return [inspect("Sql.CommentOnColumn(" + FIELD + ").GetField() is not null")]
    if n == "WithField":
        return [
            (
                'Sql.CommentOnColumn("unused").WithField('
                + FIELD
                + ").Is("
                + NOTE
                + ")",
                "Column",
            )
        ]
    if n in ("GetTable", "WithTable"):
        return [
            (
                'Sql.CommentOnTable("unused").WithTable('
                + TABLE_COMMENT
                + ".GetTable()).Is("
                + NOTE
                + ")",
                "Table",
            )
        ]
    if n in ("GetFunction", "WithFunction"):
        return [
            (
                f'Sql.CommentOnFunction(Sql.Name("unused"),new SqlTypeDescriptor[]{{SqlTypes.Int32.Descriptor}}).WithFunction('
                + FUNC_BASE
                + ".GetFunction()).Is("
                + NOTE
                + ")",
                "Function",
            )
        ]
    if n in ("GetProcedure", "WithProcedure"):
        return [
            (
                f'Sql.CommentOnProcedure(Sql.Name("unused"),new SqlTypeDescriptor[]{{}}).WithProcedure('
                + PROC_BASE
                + ".GetProcedure()).Is("
                + NOTE
                + ")",
                "Procedure",
            )
        ]
    if n == "GetIsMaterializedView":
        return [
            inspect(
                "Sql.CommentOnMaterializedView("
                + name(MAT)
                + ").GetIsMaterializedView()"
            )
        ]
    if n == "WithIsMaterializedView":
        return [
            (
                f'Sql.CommentOnTable("{MAT}").WithIsMaterializedView(true).Is('
                + NOTE
                + ")",
                "MaterializedView",
            )
        ]
    if n == "GetIsView":
        return [inspect(VIEW_COMMENT + ".GetIsView()")]
    if n == "WithIsView":
        return [
            (f'Sql.CommentOnTable("{VIEW}").WithIsView(true).Is(' + NOTE + ")", "View")
        ]
    if n in ("GetObjectType", "WithObjectType"):
        return [
            (
                f'Sql.CommentOnTable("{VIEW}").WithObjectType('
                + VIEW_COMMENT
                + ".GetObjectType()).Is("
                + NOTE
                + ")",
                "View",
            )
        ]
    if n in ("GetParameters", "WithParameters"):
        reference = f"Sql.CommentOnFunction({name(FUNC)},new SqlTypeDescriptor[]{{SqlTypes.Int32.Descriptor}})"
        return [
            (
                FUNC_BASE
                + ".WithParameters((System.Collections.Generic.IEnumerable<RoutineParameterMetadata>)"
                + reference
                + ".GetParameters()).Is("
                + NOTE
                + ")",
                "Function",
            )
        ]
    raise ValueError((o, n))


def privileges(r, b):
    o = r["DeclaringType"].split(".")[-1]
    n = b["MethodName"]
    ts = [p["Type"] for p in b["Parameters"]]
    user = f'Sql.User("{USER}")'
    role = f'Sql.Role("{ROLE}")'
    on = f'.On("{TABLE}")'
    grant = "Sql.Grant(SqlPrivilege.Select,SqlPrivilege.Update)"
    revoke = "Sql.Revoke(SqlPrivilege.Select,SqlPrivilege.Update)"

    def action(v, principal=user):
        return (
            (grant if v == "Grant" else revoke)
            + on
            + (".To(" if v == "Grant" else ".From(")
            + principal
            + ")"
        )

    if o in ("DSL", "DSLContext"):
        if n == "Privilege":
            return [
                (
                    'Sql.Grant(Sql.Privilege("select"),SqlPrivilege.Update)'
                    + on
                    + ".To("
                    + user
                    + ")",
                    "Grant",
                )
            ]
        if n in ("Role", "User"):
            return [
                (
                    action(
                        "Grant",
                        f"Sql.{n}("
                        + subject(ts[0], ROLE if n == "Role" else USER)
                        + ")",
                    ),
                    "GrantRole" if n == "Role" else "Grant",
                )
            ]
        arg = "SqlPrivilege.Select,SqlPrivilege.Update"
        if "IEnumerable" in ts[0]:
            arg = (
                "(System.Collections.Generic.IEnumerable<SqlPrivilege>)new SqlPrivilege[]{"
                + arg
                + "}"
            )
        return [
            (
                "Sql."
                + n
                + "("
                + arg
                + ")"
                + on
                + (".To(" if n == "Grant" else ".From(")
                + user
                + ")",
                n,
            )
        ]
    verb = "Grant" if o.startswith("Grant") else "Revoke"
    prefix = grant if verb == "Grant" else revoke
    end = ".To(" + user + ")" if verb == "Grant" else ".From(" + user + ")"
    if o.endswith("OnStep"):
        return [(prefix + ".On(" + subject(ts[-1], TABLE) + ")" + end, verb)]
    if o in ("GrantToStep", "RevokeFromStep"):
        if n.endswith("Public"):
            return [(prefix + on + "." + n + "()", verb + "Public")]
        is_role = "Role " in r["Signature"]
        return [
            (
                action(verb, role if is_role else user),
                verb + ("Role" if is_role else ""),
            )
        ]
    if o == "GrantWithGrantOptionStep":
        return [(action("Grant") + ".WithGrantOption()", "GrantOption")]
    if n in ("GetOn", "WithOn"):
        return [
            (
                prefix + ".WithOn(Sql.NamedTable(" + prefix + on + ".GetOn()!))" + end,
                verb,
            )
        ]
    if n in ("GetPrivileges", "WithPrivileges"):
        return [
            (
                "Sql."
                + verb
                + "(SqlPrivilege.Delete).WithPrivileges((System.Collections.Generic.IEnumerable<SqlPrivilege>)"
                + prefix
                + ".GetPrivileges())"
                + on
                + end,
                verb,
            )
        ]
    if n in ("GetTo", "WithTo", "GetFrom", "WithFrom"):
        suffix = "To" if verb == "Grant" else "From"
        return [
            (
                prefix
                + on
                + ".With"
                + suffix
                + "("
                + action(verb)
                + ".Get"
                + suffix
                + "())",
                verb,
            )
        ]
    if n in ("GetToPublic", "WithToPublic", "GetFromPublic", "WithFromPublic"):
        suffix = "ToPublic" if verb == "Grant" else "FromPublic"
        return [
            (
                prefix
                + on
                + ".With"
                + suffix
                + "("
                + prefix
                + on
                + "."
                + suffix
                + "().Get"
                + suffix
                + "())",
                verb + "Public",
            )
        ]
    if n in ("GetWithGrantOption", "WithGrantOption"):
        return [
            (
                action("Grant")
                + ".WithGrantOption("
                + action("Grant")
                + ".WithGrantOption().GetWithGrantOption())",
                "GrantOption",
            )
        ]
    if n in ("GetGrantOptionFor", "WithGrantOptionFor"):
        return [
            (
                action("Revoke")
                + ".WithGrantOptionFor(Sql.RevokeGrantOptionFor(SqlPrivilege.Select).GetGrantOptionFor())",
                "RevokeGrantOptionFor",
            )
        ]
    raise ValueError((o, n))


def write(directory, family, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    doc = json.loads(
        (
            Path(__file__).resolve().parents[4]
            / f"src/Orm/Language/Catalog/operations/{family}.json"
        ).read_bytes()
    )
    groups = defaultdict(list)
    rows = []
    for r in doc["Signatures"]:
        if (
            r["Disposition"]
            in ("non-language", "unsupported-mode", "source-unavailable")
            or only is not None
            and r["Id"] not in only
        ):
            continue
        owner = r["DeclaringType"].split(".")[-1]
        for n, b in enumerate(r["CSharpMethods"]):
            for i, (expr, scenario) in enumerate(
                (comments if family == "D08" else privileges)(r, b)
            ):
                rejected = scenario == "BareColumn"
                prefix = (
                    "UnavailableCommentGrant" if rejected else "CommentGrant"
                ) + family
                group = f"{prefix}{sum(row['group'].startswith(prefix) for row in rows) // 14:02}"
                method = "Verify" + owner + r["Id"].rsplit(".", 1)[-1] + f"m{n}c{i}"
                groups[group].append(
                    (
                        method,
                        "{ " + expr + ".ToCommand().Execute(session); return 1; }",
                        1,
                        False,
                    )
                )
                rows.append(
                    dict(
                        group=group,
                        method=method,
                        source=r["Id"],
                        operation=r["OperationId"],
                        symbol=documentation_id(b),
                        scenario=scenario,
                        noSupportedProfile=rejected,
                    )
                )
    write_groups(
        directory,
        groups,
        "Observe original comments and role privileges on physical database objects.",
    )
    (directory / (family.lower() + "-comment-grant-sources.json")).write_text(
        json.dumps(rows, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
