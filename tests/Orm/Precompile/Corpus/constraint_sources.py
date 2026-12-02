"""Produce original constraint source controls, including the SQL/JSON KEY declarations."""

from collections import defaultdict
import json
from pathlib import Path
import sys
from cte_degrees import write_groups
from scalar_operators import documentation_id
from object_ddl_names import name

C = "ddl_d07_child"
P = "ddl_d07_parent"
K = 'Sql.Constraint("ddl_d07_key")'
F = K + f'.ForeignKey("a").References("{P}","pk")'
CHECK = K + ".Check(Sql.False())"
KEY = {
    "PrimaryKey": K + '.PrimaryKey("a","b")',
    "UniqueKey": K + '.Unique("a","b")',
    "ForeignKey": F,
    "Check": CHECK,
}
SCENARIO = {
    "PrimaryKey": "Primary",
    "UniqueKey": "Unique",
    "ForeignKey": "Foreign",
    "Check": "Check",
}
TARGET = f"Sql.NamedTable({name(C)})"


def columns(type_):
    if "String" in type_:
        return '"a","b"'
    if "SqlName" in type_:
        return name("a") + "," + name("b")
    fields = [f'(IField)target.Column("{n}",SqlTypes.Int32)' for n in ("a", "b")]
    return (
        "(System.Collections.Generic.IEnumerable<IField>)new IField[] {"
        + ",".join(fields)
        + "}"
        if "IEnumerable" in type_
        else ",".join(fields)
    )


def fixtures(row, b):
    owner = row["DeclaringType"].split(".")[-1]
    op = b["MethodName"]
    types = [p["Type"] for p in b["Parameters"]]
    if owner in ("DSL", "ConstraintTypeStep"):
        if op == "Key":
            arg = 'Sql.Literal("key")' if "Field" in types[0] else '"key"'
            obj = "Sql.JsonObject(Sql.Key(" + arg + ").Value(Sql.Literal(17)))"
            return [
                (
                    "Sql.Select(Sql.JsonGetAttributeAsText("
                    + obj
                    + ',Sql.Literal("key"))).Single(session) == "17" ? 1 : 0',
                    "JsonKey",
                )
            ]
        if op == "Constraint":
            arg = (
                name("ddl_d07_key")
                if types and types[0] == "Korda.Orm.SqlName"
                else '"ddl_d07_key"'
                if types
                else ""
            )
            return [("Sql.Constraint(" + arg + ').PrimaryKey("a","b")', "Primary")]
        if op == "Check":
            return [(("Sql" if owner == "DSL" else K) + ".Check(Sql.False())", "Check")]
        prefix = "Sql" if owner == "DSL" else K
        return [
            (
                prefix + "." + op + "(" + columns(types[-1]) + ")",
                "Unique" if op == "Unique" else "Primary",
            )
        ]
    if owner == "ConstraintEnforcementStep":
        return [
            (
                CHECK + "." + op + "()",
                "UnenforcedCheck" if op == "NotEnforced" else "Check",
            )
        ]
    if owner == "ConstraintForeignKeyOnStep":
        rule = (
            "Cascade"
            if op in ("OnDelete", "OnUpdate")
            else op.removeprefix("OnDelete").removeprefix("OnUpdate")
        )
        arg = "ReferentialAction.Cascade" if op in ("OnDelete", "OnUpdate") else ""
        return [
            (
                F + "." + op + "(" + arg + ")",
                ("ForeignDelete" if op.startswith("OnDelete") else "ForeignUpdate")
                + rule,
            )
        ]
    base = KEY[owner]
    scenario = SCENARIO[owner]
    key = op.removeprefix("Get").removeprefix("With")
    if key == "Name":
        return [(base + ".WithName(" + base + ".GetName())", scenario)]
    if key == "Enforced":
        return [(base + ".WithEnforced(" + base + ".GetEnforced())", scenario)]
    if key == "Condition":
        return [
            (
                K + ".Check(Sql.True()).WithCondition(" + CHECK + ".GetCondition())",
                "Check",
            )
        ]
    if key in ("Fields", "ReferencesFields"):
        expr = (
            base
            + f".With{key}((System.Collections.Generic.IEnumerable<SqlKeyColumn>)"
            + base
            + f".Get{key}())"
        )
        return [(expr, scenario)]
    if key == "ReferencesTable":
        if op.startswith("Get"):
            return [
                (
                    base
                    + ".WithReferencesTable(Sql.NamedTable("
                    + base
                    + ".GetReferencesTable()!))",
                    scenario,
                )
            ]
        return [
            (base + ".WithReferencesTable(Sql.NamedTable(" + name(P) + "))", scenario)
        ]
    if key in ("UpdateRule", "DeleteRule"):
        action = key.removesuffix("Rule")
        return [
            (
                base + f".With{key}(" + base + f".On{action}Cascade().Get{key}())",
                "Foreign" + action + "Cascade",
            )
        ]
    raise ValueError((owner, op))


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    doc = json.loads(
        (
            Path(__file__).resolve().parents[4]
            / "src/Orm/Language/Catalog/operations/D07.json"
        ).read_bytes()
    )
    rows = []
    groups = defaultdict(list)
    for r in doc["Signatures"]:
        owner = r["DeclaringType"].split(".")[-1]
        if (
            owner.startswith("ConstraintForeignKeyReferencesStep")
            or r["Disposition"] not in ("required-planned", "accepted")
            or only is not None
            and r["Id"] not in only
        ):
            continue
        if r["OperationId"] in (
            "d07.entry.foreign-key",
            "d07.constraint-type.foreign-key",
            "d07.entry.unique",
        ):
            continue
        for n, b in enumerate(r["CSharpMethods"]):
            for i, (expr, scenario) in enumerate(fixtures(r, b)):
                pre = (
                    f"var target=Table.Define({name(C)}); "
                    if "target.Column(" in expr
                    else ""
                )
                if scenario == "JsonKey":
                    statement = "return " + expr + ";"
                else:
                    target = "target" if pre else '"' + C + '"'
                    # Foreign-key actions SET NULL and SET DEFAULT require a nullable child.
                    statement = (
                        f'Sql.CreateTable({target}).Column("a",SqlTypes.'
                        + (
                            "NullableInt32"
                            if scenario.startswith("Foreign")
                            else "Int32"
                        )
                        + ').Column("b",SqlTypes.Int32).Constraint('
                        + expr
                        + ").ToCommand().Execute(session); return 1;"
                    )
                method = "Verify" + owner + r["Id"].rsplit(".", 1)[-1] + f"m{n}c{i}"
                group = f"Constraints{len(rows) // 16:02}"
                groups[group].append((method, "{ " + pre + statement + " }", 1, False))
                rows.append(
                    dict(
                        source=r["Id"],
                        symbol=documentation_id(b),
                        operation=r["OperationId"],
                        method=method,
                        group=group,
                        scenario=scenario,
                        noSupportedProfile=False,
                        selectedOperation=(
                            r["OperationId"]
                            if r["OperationId"].startswith("model.")
                            and b["MethodName"]
                            in {
                                "GetFields",
                                "WithFields",
                                "GetName",
                                "WithName",
                                "GetEnforced",
                                "WithEnforced",
                            }
                            else None
                        ),
                    )
                )
    write_groups(
        directory,
        groups,
        "Execute and enforce the original declared constraint on database rows.",
    )
    (directory / "constraint-sources.json").write_text(
        json.dumps(rows, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]))
