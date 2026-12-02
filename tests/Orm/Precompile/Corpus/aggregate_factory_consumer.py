"""Install aggregate inputs, observable result checks, and profile-specific refusals."""
import json
from pathlib import Path
import shutil


def prepare(corpus, app, groups):
    rows = [r for r in json.loads((corpus / "aggregate-factories.json").read_bytes()) if r["group"] in groups]
    for group in groups:
        shutil.copyfile(corpus / (group + ".cs"), app / (group + ".cs"))
    shutil.copyfile(Path(__file__).with_name("AggregateInputRows.cs.txt"), app / "AggregateInputRows.cs")
    refusals = "\n".join(f'            ("{r["method"]}", DatabaseFamily.{family}) => "{reason}",'
                         for r in rows for family, reason in r["refusals"].items())
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    (app / "AggregateFactoryConsumer.cs").write_text("""using System;
using System.Collections.Generic;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class AggregateFactoryConsumer
{
    internal static void Verify(OrmSession session, DatabaseFamily family)
    {
        var failures = new List<string>();
        void Check(string method, Func<OrmSession, int> compiled, Func<OrmSession, int> ordinary)
        {
            string expected = (method, family) switch
            {
REFUSALS
                _ => "ok"
            };
            string actualOrdinary = Run(ordinary);
            string actualCompiled = Run(compiled);
            if (expected != actualOrdinary || expected != actualCompiled)
                failures.Add($"{method} {family} expected={expected} ordinary={actualOrdinary} compiled={actualCompiled}");
        }
        string Run(Func<OrmSession, int> evaluate)
        {
            try { return evaluate(session) == 1 ? "ok" : "wrong aggregate value"; }
            catch (KordaOrmException error) { return error.Code + "/" + error.Operation; }
            catch (Exception error) { return error.GetType().Name + "/" + error.Message; }
        }
CALLS
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
    }
}
""".replace("REFUSALS", refusals).replace("CALLS", calls))
