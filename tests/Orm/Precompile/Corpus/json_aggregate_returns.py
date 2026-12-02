"""Exercise source-specific JSON aggregate RETURNING on actual group inputs and empty sets."""
import json
from pathlib import Path
from scalar_operators import documentation_id


def write(directory):
    sources = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/E13.json"
    directory.mkdir(parents=True, exist_ok=True)
    methods, cases = [], []
    for entry in json.loads(sources.read_bytes())["Signatures"]:
        if entry["OperationId"] != "document.returning":
            continue
        owner = entry["DeclaringType"].split(".")[-1]
        if owner not in ("JSONArrayAggReturningStep", "JSONObjectAggReturningStep"):
            continue
        shape = "Array" if owner == "JSONArrayAggReturningStep" else "Object"
        value = 't.Column("v",SqlTypes.NullableText)'
        aggregate = f'Sql.JsonArrayAgg({value})' if shape == "Array" else f'Sql.JsonObjectAgg(t.Column("k",SqlTypes.Text),{value})'
        symbol, = entry["CSharpMethods"]
        for empty in (False, True):
            for target, descriptor, read in (("Text", "SqlTypes.NullableText", ""),
                                             ("Json", "Sql.GetDataType<JsonText?>()", "?.JsonData()")):
                name = shape + ("Empty" if empty else "Rows") + target
                query = (f'Sql.Select({aggregate}.NullOnNull().Returning({descriptor})).From(t)'
                         f'.Where(t.Column("bucket",SqlTypes.Int32).Eq(Sql.Literal({2 if empty else 1}))).Single(session)')
                methods.append(f'    internal static string? {name}(OrmSession session) {{ var t=Table.Define(Sql.Name("constructor_aggregate_rows")); var result = {query}; return result{read}; }}')
                cases.append(dict(method=name, shape=shape, empty=empty, source=entry["Id"], symbol=documentation_id(symbol)))
    assert len(cases) == 8 and len({r["source"] for r in cases}) == 2
    lines = ["#nullable enable", "using Korda.Orm;", "using Korda.Orm.Execution;", "using System.Text.Json;", "using System.Data.Common;"]
    for ordinary in (False, True):
        if ordinary:
            lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the original aggregate and its result descriptor.")]')
        lines += ["internal static class " + ("Original" if ordinary else "") + "AggregateReturns", "{", *methods, "}"]
    lines += ["internal static class AggregateResultChecks", "{", '''    internal static void Prepare(DbConnection db)
    {
        using var command = db.CreateCommand();
        foreach (string sql in new[] { "DROP TABLE IF EXISTS constructor_aggregate_rows",
            "CREATE TABLE constructor_aggregate_rows (bucket INTEGER NOT NULL,k VARCHAR(20) NOT NULL,v VARCHAR(80))",
            "INSERT INTO constructor_aggregate_rows VALUES (1,'a','snow 雪'),(1,'b',NULL),(1,'c','snow 雪')" })
        {
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }''', "    internal static void Run(OrmSession session)", "    {"]
    for case in cases:
        name = case["method"]
        lines.append(f'        Check(session, "{case["shape"]}", {str(case["empty"]).lower()}, AggregateReturns.{name}, OriginalAggregateReturns.{name});')
    lines += ["    }", '''    private static void Check(OrmSession session, string shape, bool empty, params Func<OrmSession,string?>[] readers)
    {
        foreach (var read in readers)
        {
            string? result = read(session);
            if (empty)
            {
                if (result != null) throw new InvalidDataException($"The empty {shape} aggregate returned {result}.");
                continue;
            }
            using var document = JsonDocument.Parse(result ?? throw new InvalidDataException("The group unexpectedly returned SQL NULL."));
            var root = document.RootElement;
            bool valid = shape == "Array" ? root.GetArrayLength() == 3 &&
                root.EnumerateArray().Count(v => v.ValueKind == JsonValueKind.Null) == 1 &&
                root.EnumerateArray().Count(v => v.GetString() == "snow 雪") == 2 :
                root.EnumerateObject().Count() == 3 && root.GetProperty("a").GetString() == "snow 雪" &&
                root.GetProperty("b").ValueKind == JsonValueKind.Null && root.GetProperty("c").GetString() == "snow 雪";
            if (!valid) throw new InvalidDataException($"{shape} lost a member, duplicate value or JSON null: {result}");
        }
    }''', "}"]
    (directory / "AggregateReturns.cs").write_text("\n".join(lines) + "\n")
    (directory / "aggregate-returns.json").write_text(json.dumps(cases, indent=2) + "\n")
