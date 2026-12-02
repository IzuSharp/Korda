"""Materialize a Native AOT consumer for selected A02/A03 declaration groups."""
import json
from pathlib import Path
import shutil
import sys


def rejection_key(row):
    symbol = row["symbol"].removeprefix("M:Korda.Orm.")
    if row["scenario"] != "Scalar":
        return row["scenario"]
    if symbol.startswith("Sql.TryCast`") or (".QOM.TryCast." in row["source"] and "CastModel.With" in symbol):
        return "TryCast"
    for operation in ("Literal", "Value"):
        if not symbol.startswith("Sql." + operation + "("):
            continue
        for carrier in ("UInt64", "SqlOffsetTime", "JsonbText", "SqlXml"):
            if carrier not in symbol:
                continue
            null = symbol.startswith("Sql." + operation + "(System.Nullable{") and row["method"].endswith("c1")
            return operation + carrier + ("Null" if null else "")
    return "Scalar"


def prepare(corpus, app, groups):
    """Write the SDK sources and drive exactly the selected compiled and ordinary method pairs."""
    here = Path(__file__).resolve().parent
    rows = [r for r in json.loads((corpus / "value-cast-sources.json").read_bytes()) if r["group"] in groups]
    for group in groups:
        shutil.copyfile(corpus / (group + ".cs"), app / (group + ".cs"))
    shutil.copyfile(here / "ValueCastSourceConsumer.cs.txt", app / "ValueCastSourceConsumer.cs")
    cases = "\n".join(f'            "{r["method"]}" => "{rejection_key(r)}",' for r in rows if rejection_key(r) != "Scalar")
    calls = "\n".join(f"        {group}Controls.Run(Check);" for group in groups)
    (app / "ValueCastCases.cs").write_text("""using System;
using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
internal static class ValueCastCases
{
    internal static void Run(DbConnection connection, OrmSession session, DatabaseFamily family, bool changedProfile)
    {
        ValueCastSourceConsumer.Prepare(connection);
        var failures = new System.Collections.Generic.List<Exception>();
        string Kind(string method) => method switch
        {
CASES
            _ => "Scalar"
        };
        void Check(string method, int expected, bool unused, Func<OrmSession,int> compiled, Func<OrmSession,int> ordinary)
        {
            string kind = Kind(method);
            try
            {
                ValueCastSourceConsumer.Verify(connection, session, family, method, kind, expected,
                    ValueCastSourceConsumer.Refusal(family, kind, changedProfile), compiled, ordinary);
            }
            catch (Exception error)
            {
                failures.Add(new InvalidOperationException($"{method} on {family}, changedProfile={changedProfile}", error));
            }
        }
CALLS
        if (failures.Count != 0) throw new AggregateException(failures);
    }
}
""".replace("CASES", cases).replace("CALLS", calls))
    return rows


if __name__ == "__main__":
    prepare(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3:])
