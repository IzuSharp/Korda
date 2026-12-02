"""Run each real pattern/conditional query against its ordinary source and the family contract."""
import json
from pathlib import Path
import shutil


def rejection_key(row):
    if row["scenario"] != "Scalar":
        return row["scenario"]
    # Getters project their recovered operand or quantifier. Only evaluation of the
    # containing SQL predicate requires the original dialect capability.
    name = row["symbol"].split("(")[0].rsplit(".",1)[-1]
    source = row["source"].lower()
    if name.startswith("Get"):
        return "Scalar"
    if "binarylike" in source:
        return "Binary"
    if "similarto" in source:
        return "Similar"
    if "regex" in source:
        return "Regex"
    return "Scalar"


def prepare(corpus, app, groups):
    """Copy selected declaration groups and check SQL values or exact capability errors."""
    rows = [row for manifest in ("pattern-sources.json","case-sources.json")
            for row in json.loads((corpus/manifest).read_text()) if row["group"] in groups]
    for group in groups:
        shutil.copyfile(corpus/(group+".cs"),app/(group+".cs"))
    cases = "\n".join(f'            "{r["method"]}" => "{rejection_key(r)}",' for r in rows if rejection_key(r)!="Scalar")
    calls = "\n".join(f"        {g}Controls.Run(Check);" for g in groups)
    (app/"PatternCaseConsumer.cs").write_text("""using System;
using System.Collections.Generic;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class PatternCaseConsumer
{
    internal static void Run(OrmSession session, DatabaseFamily family, bool changedProfile)
    {
        static string Scenario(string method) => method switch
        {
CASES
            _ => "Scalar"
        };
        var failures = new List<Exception>();
        void Check(string method, int expected, bool unused, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary)
        {
            string scenario = Scenario(method);
            if (scenario is "PostgreSql" or "Sqlite" or "MySql" or "MariaDb" && scenario != family.ToString()) return;
            (string Code, string Operation)? refused = (family,scenario) switch
            {
                (DatabaseFamily.Sqlite,"Binary") => ("KORM-DIALECT-001","pattern.binary"),
                (DatabaseFamily.Sqlite,"Regex") => ("KORM-DIALECT-001","pattern.regex"),
                (not DatabaseFamily.PostgreSql,"Similar") => ("KORM-DIALECT-001","pattern.similar"),
                (DatabaseFamily.Sqlite,"Sqlite") when changedProfile => ("KORM-EXEC-001","Execute"),
                _ => null
            };
            void Run(Func<OrmSession,int> execute)
            {
                try
                {
                    int value=execute(session);
                    if (refused.HasValue || value != expected)
                        throw new InvalidDataException($"{method} returned {value}, expected {refused?.Code ?? expected.ToString()}.");
                }
                catch (KordaOrmException e) when (refused is { } rejection && e.Code==rejection.Code && e.Operation==rejection.Operation) { }
            }
            try { Run(ordinary); Run(compiled); }
            catch (Exception e) { failures.Add(new InvalidOperationException($"{method}, {family}, changedProfile={changedProfile}",e)); }
        }
CALLS
        if (failures.Count != 0) throw new AggregateException(failures);
    }
}
""".replace("CASES",cases).replace("CALLS",calls))
    return rows
