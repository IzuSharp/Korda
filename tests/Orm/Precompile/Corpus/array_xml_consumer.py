"""Run closed SQL array and SQL/XML sites against values or their exact profile rejection."""
import json
import shutil


def prepare(corpus, app, groups):
    rows = [r for manifest in ("array-declarations.json","xml-declarations.json")
            for r in json.loads((corpus/manifest).read_bytes()) if r["group"] in groups]
    for group in groups:
        shutil.copyfile(corpus/(group+".cs"),app/(group+".cs"))
    limits = "\n".join(f'            "{r["method"]}" => "{r["nonPostgres"]}",'
                       for r in rows if r["nonPostgres"] is not None)
    strict = ", ".join('"'+r["method"]+'"' for r in rows if r.get("strictNull"))
    calls = "\n".join(f"        {g}Controls.Run(Check);" for g in groups)
    (app/"ArrayXmlConsumer.cs").write_text("""using System;
using System.Collections.Generic;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class ArrayXmlConsumer
{
    internal static void Run(OrmSession session, DatabaseFamily family)
    {
        static string? Unavailable(string site) => site switch
        {
LIMITS
            _ => null
        };
        HashSet<string> strictNulls = [STRICT];
        var failures = new List<Exception>();
        void Check(string site, int expected, bool unused, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary)
        {
            var unsupported = family == DatabaseFamily.PostgreSql ? null : Unavailable(site);
            bool strict = family == DatabaseFamily.PostgreSql && strictNulls.Contains(site);
            void Execute(Func<OrmSession,int> run)
            {
                try
                {
                    int result = run(session);
                    if (result != expected || unsupported is not null || strict)
                        throw new InvalidDataException($"{site} returned {result} on {family}.");
                }
                catch (KordaOrmException e) when (unsupported is not null && e.Code == "KORM-DIALECT-001" && e.Operation == unsupported) { }
                catch (KordaOrmException e) when (strict && e.Code == "KORM-MAP-003" && e.Operation == "Read") { }
            }
            try { Execute(ordinary); Execute(compiled); }
            catch (Exception e) { failures.Add(new InvalidOperationException(site, e)); }
        }
CALLS
        if (failures.Count != 0) throw new AggregateException(failures);
    }
}
""".replace("LIMITS",limits).replace("STRICT",strict).replace("CALLS",calls))
    return rows
