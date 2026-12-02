"""Observe the actual server schema or the declared profile error after ordinary and compiled table DDL."""

import json
from pathlib import Path
import shutil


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
    rows = [
        row
        for row in json.loads((corpus / "table-ddl-sources.json").read_text())
        if row["group"] in groups
    ]
    for group in groups:
        source = (corpus / (group + ".cs")).read_text()
        if group.startswith("TableUnsupported"):
            # Require admission is asserted independently in the Roslyn corpus. The installed
            # Auto site must retain the original renderer rejection on all four targets.
            source = source.replace(
                "internal static class " + group + "\n",
                "[SqlPrecompile(SqlPrecompilePolicy.Auto)]\ninternal static class "
                + group
                + "\n",
                1,
            )
        (app / (group + ".cs")).write_text(source)
    shutil.copyfile(
        Path(__file__).with_name("TableDdlState.cs.txt"), app / "TableDdlState.cs"
    )
    cases = []
    for row in rows:
        reasons = rejections(row["scenario"], row["operation"])
        values = [
            ("null" if reason is None else '"' + reason + '"') for reason in reasons
        ]
        cases.append(
            f'            "{row["method"]}" => ("{row["scenario"]}", new string?[] {{ '
            + ", ".join(values)
            + " }),"
        )
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    code = """using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class TableDdlConsumer
{
    internal static void Run(OrmSession session, DbConnection connection, DatabaseFamily family, Func<DbException,int> errorNumber)
    {
        int index=family switch {DatabaseFamily.PostgreSql=>0, DatabaseFamily.Sqlite=>1,
            DatabaseFamily.MySql=>2, DatabaseFamily.MariaDb=>3, _=>throw new ArgumentOutOfRangeException(nameof(family))};
        var state=new TableDdlState(connection,family,errorNumber);
        static (string Scenario,string?[] Reasons) Expected(string site) => site switch
        {
CASES
            _=>throw new ArgumentOutOfRangeException(nameof(site))
        };
        void Check(string site,int expected,bool unused,Func<OrmSession,int> compiled,Func<OrmSession,int> ordinary)
        {
            var (scenario,reasons)=Expected(site);
            void Execute(Func<OrmSession,int> command)
            {
                state.Prepare(scenario);
                try
                {
                    string? rejection=reasons[index];
                    string? snapshot=rejection==null?null:state.Snapshot();
                    try
                    {
                        int result=command(session);
                        if(result!=expected || rejection!=null)throw new InvalidDataException($"Expected {rejection ?? expected.ToString()}, got {result}.");
                    }
                    catch(KordaOrmException error) when(rejection!=null && error.Code==(rejection=="Sql.Fragment"?"KORM-DIALECT-001":"KORM-DIALECT-004") && error.Operation==rejection)
                    {
                        if(state.Snapshot()!=snapshot)throw new InvalidDataException("Rejected DDL modified the database.");
                        return;
                    }
                    state.Check(scenario);
                }
                finally {state.Finish();}
            }
            try {Execute(ordinary);Execute(compiled);}
            catch(Exception error){throw new InvalidDataException($"{site} ({scenario}) on {family}",error);}
        }
CALLS
    }
}
"""
    (app / "TableDdlConsumer.cs").write_text(
        code.replace("CASES", "\n".join(cases)).replace("CALLS", calls)
    )
    return rows
