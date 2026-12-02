"""Check compiled and ordinary window queries on ordered physical peers and rejected frames."""

import json
import shutil


def prepare(corpus, app, groups):
    rows = [
        row
        for manifest in (
            "window-frame-sources.json",
            "e00-analytic-sources.json",
            "e10-analytic-sources.json",
        )
        for row in json.loads((corpus / manifest).read_bytes())
        if row["group"] in groups
    ]
    for group in groups:
        shutil.copyfile(corpus / (group + ".cs"), app / (group + ".cs"))
    scenarios = "\n".join(
        f'                "{r["method"]}" => "{r["scenario"]}",'
        for r in rows
        if r["scenario"] not in {"Portable", "Rows", "Range", "Named", "Inspect"}
    )
    calls = "\n".join(f"        {g}Controls.Run(Check);" for g in groups)
    code = """using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class WindowSourceConsumer
{
    internal static void Run(DbConnection connection, OrmSession session, DatabaseFamily family, bool changedProfile)
    {
        using (var seed = connection.CreateCommand())
        {
            seed.CommandText = "CREATE TEMPORARY TABLE IF NOT EXISTS orm_window_source(n INTEGER NOT NULL, s VARCHAR(10) NOT NULL)";
            seed.ExecuteNonQuery();
            seed.CommandText = "DELETE FROM orm_window_source";
            seed.ExecuteNonQuery();
            seed.CommandText = "INSERT INTO orm_window_source(n,s) VALUES(7,'7'),(2,'2'),(7,'7'),(6,'6')";
            seed.ExecuteNonQuery();
        }
        var errors = new List<Exception>();
        void Check(string method, int expect, bool unused, Func<OrmSession, int> compiled, Func<OrmSession, int> original)
        {
            string scenario = method switch
            {
SCENARIOS
                _ => "Portable"
            };
            (string Code, string Operation)? rejection = scenario switch
            {
                "ExactDecimal" when family == DatabaseFamily.Sqlite => ("KORM-TYPE-004", "Sqlite.Decimal"),
                "TextMode" when family == DatabaseFamily.Sqlite => ("KORM-DIALECT-001", "ordered-set.sqlite-coordinate-transport"),
                "TextMode" when family is DatabaseFamily.MySql or DatabaseFamily.MariaDb => ("KORM-DIALECT-001", "ordered-set.lossless-integer-cell"),
                "Invalid" => ("KORM-QUERY-004", "Window"),
                "Groups" or "Exclude" when family is DatabaseFamily.MySql or DatabaseFamily.MariaDb =>
                    ("KORM-DIALECT-001", "Window.Frame"),
                "UnsupportedModifier" => ("KORM-DIALECT-001", "window.value-modifier"),
                "NavigationDefault" when family == DatabaseFamily.MariaDb => ("KORM-DIALECT-001", "window.default"),
                _ when scenario.StartsWith("Fragment", StringComparison.Ordinal) &&
                    (scenario != "Fragment" + family || (changedProfile && family == DatabaseFamily.Sqlite)) =>
                    ("KORM-DIALECT-001", "Sql.Fragment"),
                _ => null
            };
            void Observe(Func<OrmSession,int> call)
            {
                try
                {
                    int result = call(session);
                    if (result != expect || rejection.HasValue) throw new InvalidDataException($"Unexpected window rows or missing rejection on {family}.");
                }
                catch (KordaOrmException ex) when (rejection is { } expected &&
                    ex.Code == expected.Code && ex.Operation == expected.Operation) { }
            }
            foreach (var (mode, call) in new[] { ("ordinary", original), ("compiled", compiled) })
            {
                try { Observe(call); }
                catch (KordaOrmException e) { errors.Add(new InvalidOperationException($"{method} {mode} {e.Code}/{e.Operation}", e)); }
                catch (Exception e) { errors.Add(new InvalidOperationException(method + " " + mode, e)); }
            }
        }
CALLS
        if (errors.Count > 0) throw new AggregateException(errors);
    }
}
""".replace("SCENARIOS", scenarios).replace("CALLS", calls)
    (app / "WindowSourceConsumer.cs").write_text(code)
    return rows
