"""Check the declared routine, sequence, composite and lambda methods in their native consumers."""

import json


def prepare(corpus, app, registered_profiles=None):
    rows = json.loads((corpus / "routine-composite-sources.json").read_bytes())
    groups = sorted({r["group"] for r in rows})
    for group in groups:
        program = (corpus / (group + ".cs")).read_text()
        supported = {
            "DeclaredN04Composite": ("PostgreSql",),
            "DeclaredN04Sequence": ("PostgreSql", "MariaDb"),
        }.get(group)
        if registered_profiles is not None and supported is not None:
            names = [name for name in registered_profiles if name in supported]
            if not names:
                raise ValueError("The declared native profiles cannot run " + group)
            selection = ", ".join(json.dumps(name) for name in names)
            attribute = "[SqlPrecompile(SqlPrecompilePolicy.Require, ProfileNames = new[] {" + selection + "})]"
            program = program.replace("internal static class " + group + "\n",
                                      attribute + "\ninternal static class " + group + "\n", 1)
        (app / (group + ".cs")).write_text(program)
    lookup = "\n".join(f'                "{r["method"]}" => "{r["scenario"]}",' for r in rows if r["scenario"] != "Portable")
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    code = """using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class RegisteredValueChecks
{
    internal static void Prepare(DbConnection db, DatabaseFamily family)
    {
        using var command = db.CreateCommand();
        void Execute(string sql) { command.CommandText = sql; command.ExecuteNonQuery(); }
        Execute("CREATE TEMPORARY TABLE routine_record_input (n INTEGER NOT NULL)");
        Execute("INSERT INTO routine_record_input VALUES (2)");
        if (family == DatabaseFamily.PostgreSql) Execute("CREATE TYPE pg_temp.orm_pair AS (key INTEGER)");
    }

    internal static void Run(DbConnection db, OrmSession session, DatabaseFamily family, bool declared)
    {
        bool sequences = family is DatabaseFamily.MariaDb or DatabaseFamily.PostgreSql;
        var failures = new List<Exception>();
        void Command(string sql) { using var c = db.CreateCommand(); c.CommandText=sql; c.ExecuteNonQuery(); }
        void Check(string method, int expected, bool unused, Func<OrmSession,int> compiled, Func<OrmSession,int> original)
        {
            string scenario = method switch
            {
LOOKUP
                _ => "Portable"
            };
            bool sequence = scenario is "CurrVal" or "NextVal" or "NextVals";
            string? rejected = scenario switch
            {
                "Aggregate" when !declared => "function.aggregate",
                "AggregateDistinct" when !declared => "function.aggregate-distinct",
                "ScalarRoutine" when !declared => "function.scalar",
                "Composite" when family != DatabaseFamily.PostgreSql => "composite.member",
                _ when sequence && !sequences => "sequence.value",
                _ => null
            };
            foreach (var (mode, call) in new[] {("ordinary", original), ("compiled", compiled)})
            {
                if (sequence && sequences)
                {
                    Command("CREATE TEMPORARY SEQUENCE orm_sequence START WITH 29");
                    if (scenario == "CurrVal")
                        Command(family == DatabaseFamily.PostgreSql ? "SELECT nextval('orm_sequence')" : "SELECT NEXT VALUE FOR orm_sequence");
                }
                try
                {
                    int value = call(session);
                    if (rejected is not null || value != expected)
                        throw new InvalidDataException($"Result {value} for {scenario}, expected {rejected ?? expected.ToString()}.");
                }
                catch (KordaOrmException e) when (rejected != null && e.Code == "KORM-DIALECT-001" && e.Operation == rejected) { }
                catch (Exception e) { failures.Add(new InvalidOperationException(method + " " + mode, e)); }
                finally { if (sequence && sequences) Command("DROP SEQUENCE orm_sequence"); }
            }
        }
CALLS
        if (failures.Count != 0) throw new AggregateException(failures);
    }
}
""".replace("LOOKUP", lookup).replace("CALLS", calls)
    (app / "RegisteredValueChecks.cs").write_text(code)
    return rows
