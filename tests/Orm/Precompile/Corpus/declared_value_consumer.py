"""Check the declared routine, sequence, composite and lambda methods in their native consumers."""

import json
import shutil


def prepare(corpus, app):
    rows = json.loads((corpus / "routine-composite-sources.json").read_bytes())
    groups = sorted({r["group"] for r in rows})
    for group in groups:
        shutil.copyfile(corpus / (group + ".cs"), app / (group + ".cs"))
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
        if (family != DatabaseFamily.PostgreSql) return;
        using var command = db.CreateCommand();
        command.CommandText = "CREATE TYPE pg_temp.orm_pair AS (key INTEGER)";
        command.ExecuteNonQuery();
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
