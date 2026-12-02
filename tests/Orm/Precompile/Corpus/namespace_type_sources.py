"""Generate closed namespace, domain and type declarations from the pinned source catalogue."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


from object_ddl_names import (
    DATABASE,
    DOMAIN,
    ENUM,
    EXTRA_TYPE,
    SCHEMA,
    inspect,
    name,
    operand,
)
from type_ddl_models import type_operations


def namespace_cases(owner, b):
    method = b["MethodName"]
    types = [p["Type"] for p in b["Parameters"]]
    if owner in ("DSL", "DSLContext"):
        kind = "Database" if "Database" in method else "Schema"
        target = DATABASE if kind == "Database" else SCHEMA
        verb = (
            "Create"
            if method.startswith("Create")
            else "Alter"
            if method.startswith("Alter")
            else "Drop"
        )
        expression = f"Sql.{method}({operand(types[0], target)})"
        if verb == "Alter":
            expression += f'.RenameTo("{target}_new")'
        return [(expression, verb + kind)]
    if owner.startswith("Alter") and owner.endswith("Step"):
        kind = "Database" if "Database" in owner else "Schema"
        target = DATABASE if kind == "Database" else SCHEMA
        return [
            (
                f'Sql.Alter{kind}("{target}").RenameTo({operand(types[-1], target + "_new")})',
                "Alter" + kind,
            )
        ]
    if owner == "DropSchemaStep":
        return [(f'Sql.DropSchema("{SCHEMA}").{method}()', "DropSchema" + method)]
    kind = "Database" if "Database" in owner else "Schema"
    target = DATABASE if kind == "Database" else SCHEMA
    cmd = f'Sql.{owner}("{target}")'
    blank = f'Sql.{owner}("ddl_d02_unused")'
    rename = f'.RenameTo("{target}_new")' if owner.startswith("Alter") else ""
    if method == "Get" + kind:
        return [
            (blank + ".With" + kind + "(" + cmd + ".Get" + kind + "())" + rename, owner)
        ]
    if method == "With" + kind:
        return [(blank + "." + method + "(" + name(target) + ")" + rename, owner)]
    if method == "GetIfExists":
        return [inspect(cmd + ".WithIfExists(true).GetIfExists()")]
    if method == "GetIfNotExists":
        return [inspect(cmd + ".WithIfNotExists(true).GetIfNotExists()")]
    if method == "WithIfExists":
        return [(cmd + ".WithIfExists(true)" + rename, owner)]
    if method == "WithIfNotExists":
        return [(cmd + ".WithIfNotExists(true)", owner)]
    if method == "GetRenameTo":
        return [inspect(cmd + rename + ".GetRenameTo() is not null")]
    if method == "WithRenameTo":
        return [(cmd + ".WithRenameTo(" + name(target + "_new") + ")", owner)]
    if method == "GetCascade":
        return [inspect(cmd + ".Cascade().GetCascade() is SqlDependencyMode.Cascade")]
    if method == "WithCascade":
        return [
            (cmd + ".WithCascade(SqlDependencyMode.Restrict)", "DropSchemaRestrict")
        ]
    raise ValueError((owner, method))


def type_entries(name_, b):
    types = [p["Type"] for p in b["Parameters"]]
    domain = "Domain" in name_
    target = DOMAIN if domain else ENUM
    kind = types[0]
    if name_.startswith("DropType") and ("IEnumerable" in kind or kind.endswith("[]")):
        valtype = "string" if "String" in kind else "SqlName"
        type_id = "System.String" if valtype == "string" else "Korda.Orm.SqlName"
        vals = ",".join(operand(type_id, k) for k in (target, EXTRA_TYPE))
        value = f"new {valtype}[] {{ {vals} }}"
        if "IEnumerable" in kind:
            value = f"(System.Collections.Generic.IEnumerable<{valtype}>){value}"
        else:
            value = vals
        return [(f"Sql.{name_}({value})", "DropTypes")]
    args = operand(kind, target) + (",SqlTypes.Int32" if len(types) > 1 else "")
    expr = "Sql." + name_ + "(" + args + ")"
    if name_.startswith("Create"):
        return [
            (
                expr + (".As(SqlTypes.Int32)" if domain else '.AsEnum("hot","cold")'),
                "CreateDomain" if domain else "CreateEnum",
            )
        ]
    if name_.startswith("Alter"):
        return [
            (
                expr + '.RenameTo("ddl_d03_renamed")',
                "RenameDomain" if domain else "RenameEnum",
            )
        ]
    return [(expr, "DropDomain" if domain else "DropType")]


def fixtures(family, row, b):
    owner = row["DeclaringType"].split(".")[-1]
    if family == "D02":
        rows = namespace_cases(owner, b)
    elif owner in ("DSL", "DSLContext"):
        rows = type_entries(b["MethodName"], b)
    else:
        rows = type_operations(owner, b)
    if b["MethodName"] in (
        "WithIfExists",
        "WithIfNotExists",
        "WithRenameConstraintIfExists",
    ):
        expr, scenario = rows[0]
        if scenario in (
            "AlterSchema",
            "AlterDatabase",
            "RenameDomain",
            "RenameEnum",
            "CreateDomainIfAbsent",
            "CreateEnumIfAbsent",
            "DomainRenameCheckIfExists",
        ):
            rows = rows + [
                (
                    expr.replace("(true)", "(false)"),
                    scenario.replace("IfAbsent", "").replace("IfExists", "")
                    + "Unguarded",
                )
            ]
    if owner == "CreateDomain" and b["MethodName"] == "GetConstraints":
        domain = 'Sql.CreateDomain("ddl_d03_domain").As(SqlTypes.Int32)'
        check = 'Sql.Constraint(Sql.Name("ddl_d03_ck"),Sql.Check(Sql.Value<int>().Gt(Sql.Literal(0))))'
        rows = rows + [
            (
                domain
                + ".WithConstraints((System.Collections.Generic.IEnumerable<SqlConstraint>)"
                + domain
                + ".Constraints("
                + check
                + ").GetConstraints())",
                "DomainCheck",
            )
        ]
    return rows


def write(directory, family, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    path = (
        Path(__file__).resolve().parents[4]
        / f"src/Orm/Language/Catalog/operations/{family}.json"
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
            for i, (expr, scenario) in enumerate(fixtures(family, row, b)):
                method = (
                    "Verify"
                    + row["DeclaringType"].split(".")[-1]
                    + row["Id"].rsplit(".", 1)[-1]
                    + f"m{n}c{i}"
                )
                op = row["OperationId"]
                rejected = (
                    scenario == "DomainRenameCheckIfExists"
                    or scenario in ("CreateDomainIfAbsent", "CreateEnumIfAbsent")
                    or (
                        scenario
                        in (
                            "AlterSchema",
                            "AlterDatabase",
                            "RenameDomain",
                            "RenameEnum",
                        )
                        and (op.endswith("-if-exists") or op.endswith(".WithIfExists"))
                    )
                    or (
                        scenario in ("CreateDomain", "CreateEnum")
                        and op.endswith("-if-not-exists")
                    )
                )
                prefix = ("UnsupportedObject" if rejected else "ObjectDdl") + family
                group = f"{prefix}{sum(x['group'].startswith(prefix) for x in rows) // 16:02}"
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
        "Observe the effects of the original object definition against the server catalogue.",
    )
    (directory / (family.lower() + "-object-sources.json")).write_text(
        json.dumps(rows, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
