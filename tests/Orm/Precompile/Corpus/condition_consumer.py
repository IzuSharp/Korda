"""Materialize pinned condition fixtures in an installed provider consumer."""
import json
from pathlib import Path
import shutil


def prepare(corpus, app, groups):
    rows = [r for r in json.loads((corpus/"condition-sources.json").read_bytes()) if r["group"] in groups]
    for group in groups:
        shutil.copyfile(corpus/(group+".cs"),app/(group+".cs"))
    record_groups = sorted({r["group"] for r in rows if "Korda.Orm.DynamicRecord" in r["symbol"]})
    populate = ""
    if record_groups:
        populate = """        using (var setup = connection.CreateCommand())
        {
            setup.CommandText = "CREATE TEMPORARY TABLE IF NOT EXISTS condition_records (number_value INTEGER NOT NULL)";
            setup.ExecuteNonQuery();
            setup.CommandText = "DELETE FROM condition_records";
            setup.ExecuteNonQuery();
            setup.CommandText = "INSERT INTO condition_records (number_value) VALUES (3)";
            setup.ExecuteNonQuery();
        }
        var table = Table.Define(Sql.Name("condition_records"));
        var row = Sql.SelectDynamic(table.Column("number_value",SqlTypes.Int32)).From(table).Single(session);
""" + "\n".join(f"        {g}Input.Row = row;" for g in record_groups)
    cases = "\n".join(f'            "{r["method"]}" => "{r["scenario"]}",' for r in rows if r["scenario"]!="Scalar")
    calls = "\n".join(f"        {g}Controls.Run(Check);" for g in groups)
    (app/"ConditionConsumer.cs").write_text("""using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;
internal static class ConditionConsumer
{
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Seed a physical record before running the paired condition queries.")]
    internal static void Run(DbConnection connection, OrmSession session, DatabaseFamily family, bool changedProfile)
    {
PREPARE
        static string Scenario(string method) => method switch
        {
CASES
            _ => "Scalar"
        };
        var failures = new List<Exception>();
        void Check(string method, int expected, bool unused, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary)
        {
            string scenario = Scenario(method);
            if (scenario != "Scalar" && scenario != "Fragment" + family) return;
            bool rejected = changedProfile && scenario == "FragmentSqlite";
            void Verify(Func<OrmSession,int> execute)
            {
                try
                {
                    int value = execute(session);
                    if (value != expected || rejected)
                        throw new InvalidDataException($"{method} returned {value} on {family}.");
                }
                catch (KordaOrmException error) when (rejected && error.Code == "KORM-DIALECT-001" && error.Operation == "Sql.Fragment") { }
            }
            try { Verify(ordinary); Verify(compiled); }
            catch (Exception e) { failures.Add(new InvalidOperationException(method,e)); }
        }
CALLS
        if (failures.Count != 0) throw new AggregateException(failures);
    }
}
""".replace("CASES",cases).replace("CALLS",calls).replace("PREPARE",populate))
    return rows
