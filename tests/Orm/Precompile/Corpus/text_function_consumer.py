"""Execute E03 values and check each unsupported engine outcome at its ordinary operation."""

import json
import shutil


def prepare(corpus, app):
    rows = json.loads((corpus / "text-function-sources.json").read_bytes())
    groups = sorted({row["group"] for row in rows})
    for group in groups:
        shutil.copyfile(corpus / (group + ".cs"), app / (group + ".cs"))
    cases = "\n".join(f'            "{row["method"]}" => ("{row["operation"]}", "{row["scenario"]}"),'
                      for row in rows)
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    (app / "TextFunctionChecks.cs").write_text("""using System;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class TextFunctionChecks
{
    internal static void Run(OrmSession session, DatabaseFamily family, bool changedProfile)
    {
        void Check(string method, int expected, bool unused, Func<OrmSession, int> compiled, Func<OrmSession, int> ordinary)
        {
            var (operation, scenario) = method switch
            {
CASES
                _ => throw new InvalidDataException(method)
            };
            if (scenario != "Scalar" && scenario != family.ToString()) return;
            (string Code, string Operation)? rejection = (family, operation) switch
            {
                (DatabaseFamily.Sqlite, "scalar.md5") => ("KORM-DIALECT-001", "sqlite.digest.md5-unavailable"),
                (DatabaseFamily.Sqlite, "scalar.regexpReplaceAll" or "scalar.regexpReplaceFirst") =>
                    ("KORM-DIALECT-001", "sqlite.regex.replacement-unavailable"),
                (DatabaseFamily.MariaDb, "scalar.regexpReplaceFirst") =>
                    ("KORM-DIALECT-001", "mariadb.regex.replacement-occurrence-unavailable"),
                _ when changedProfile && scenario == "Sqlite" => ("KORM-EXEC-001", "Execute"),
                _ => null
            };
            foreach (var apply in new[]{ordinary, compiled})
            {
                try
                {
                    int result = apply(session);
                    if (result != expected || rejection is not null)
                        throw new InvalidDataException($"{method}: unexpected result {result} on {family}.");
                }
                catch (KordaOrmException e) when (rejection is {} error && e.Code == error.Code && e.Operation == error.Operation) { }
                catch (Exception e) { throw new InvalidDataException($"{method} on {family} (changed={changedProfile})", e); }
            }
        }
CALLS
    }
}
""".replace("CASES", cases).replace("CALLS", calls))
    return rows
