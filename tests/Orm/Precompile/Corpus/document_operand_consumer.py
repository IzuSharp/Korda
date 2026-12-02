"""Run the compiled and original JSON model queries against an installed provider."""
import json
from pathlib import Path
import shutil


def prepare(corpus, app, groups):
    records = [item for item in json.loads((corpus / "document-operands.json").read_bytes()) if item["group"] in groups]
    for group in groups:
        shutil.copyfile(corpus / (group + ".cs"), app / (group + ".cs"))
    cases = "\n".join(f'                ("{r["method"]}", DatabaseFamily.{profile}) => "{diagnostic}",'
                      for r in records for profile, diagnostic in r["refusals"].items())
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    (app / "DocumentOperandChecks.cs").write_text("""using System;
using System.Collections.Generic;
using Korda.Orm;
using Korda.Orm.Execution;
internal static class DocumentOperandChecks
{
    internal static void Verify(OrmSession session, DatabaseFamily family)
    {
        var failures = new List<string>();
        void Check(string member, Func<OrmSession, int> compiled, Func<OrmSession, int> ordinary)
        {
            string expected = (member, family) switch
            {
CASES
                _ => "ok"
            };
            foreach (var read in new[] { compiled, ordinary })
            {
                string actual;
                try { actual = read(session) == 1 ? "ok" : "wrong operand"; }
                catch (KordaOrmException error) { actual = error.Code + "/" + error.Operation; }
                catch (Exception error) { actual = error.GetType().Name + "/" + error.Message; }
                if (actual != expected) failures.Add($"{member} {family} expected {expected}, received {actual}.");
            }
        }
CALLS
        if (failures.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
    }
}
""".replace("CASES", cases).replace("CALLS", calls))
    return records
