"""Construct and serialize JSON on both the precompiled and ordinary execution paths."""
import json
from pathlib import Path
from scalar_operators import documentation_id

INPUTS = {
    "JSONArrayReturningStep": {
        "Array": 'Sql.JsonArray(Sql.Value(value, SqlTypes.NullableText), Sql.Literal((string?)null, SqlTypes.NullableText)).NullOnNull()'
    },
    "JSONArrayQueryReturningStep": {
        "Query": 'Sql.JsonArray(Sql.Select(Sql.Value(value, SqlTypes.NullableText))).NullOnNull()',
        "Empty": 'Sql.JsonArray(Sql.Select(Sql.Value(value, SqlTypes.NullableText)).Where(Sql.Literal(0).Eq(1))).NullOnNull()'
    },
    "JSONObjectReturningStep": {
        "Object": 'Sql.JsonObject(Sql.Literal("member"), Sql.Value(value, SqlTypes.NullableText)).NullOnNull()'
    }
}


def write(directory):
    catalog = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/E13.json"
    directory.mkdir(parents=True, exist_ok=True)
    methods, rows = [], []
    for entry in json.loads(catalog.read_bytes())["Signatures"]:
        origin = entry["DeclaringType"].split(".")[-1]
        if entry["OperationId"] != "document.returning" or origin not in INPUTS:
            continue
        symbol, = entry["CSharpMethods"]
        for shape, input_expr in INPUTS[origin].items():
            for target, descriptor, read in (("Text", "SqlTypes.NullableText", "!"),
                                             ("Json", "Sql.GetDataType<JsonText>()", ".JsonData()")):
                name = shape + target
                rows.append(dict(method=name, shape=shape, source=entry["Id"], symbol=documentation_id(symbol)))
                expression = f'Sql.Select({input_expr}.Returning({descriptor})).Single(session){read}'
                methods.append(f'    internal static string {name}(OrmSession session, string? value) => {expression};')
    assert len(rows) == 8 and len({r["source"] for r in rows}) == 3
    lines = ["#nullable enable", "using Korda.Orm;", "using Korda.Orm.Execution;", "using System.Text.Json;"]
    for ordinary in (False, True):
        if ordinary:
            lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the ordinary JSON constructor result.")]')
        lines += ["internal static class " + ("Original" if ordinary else "") + "ConstructorReturns", "{", *methods, "}"]
    lines += ["internal static class ConstructorResultChecks", "{", "    internal static void Run(OrmSession session)", "    {"]
    for row in rows:
        name, shape = row["method"], row["shape"]
        lines.append(f'        Check(session, "{shape}", ConstructorReturns.{name}, OriginalConstructorReturns.{name});')
    lines += ["    }", '''    private static void Check(OrmSession session, string shape, params Func<OrmSession,string?,string>[] readers)
    {
        foreach (var read in readers)
        foreach (string? input in new string?[] { "µ\\\"\\\\雪", "", null })
        {
            using var doc = JsonDocument.Parse(read(session, input));
            var root = doc.RootElement;
            bool matches = shape switch
            {
                "Array" => root.GetArrayLength() == 2 && root[0].GetString() == input && root[1].ValueKind == JsonValueKind.Null,
                "Query" => root.GetArrayLength() == 1 && root[0].GetString() == input,
                "Empty" => root.GetArrayLength() == 0,
                "Object" => root.EnumerateObject().Count() == 1 && root.GetProperty("member").GetString() == input,
                _ => throw new ArgumentException(shape)
            };
            if (!matches) throw new InvalidDataException($"{shape} returned {root.GetRawText()}.");
        }
    }''', "}"]
    (directory / "ConstructorReturns.cs").write_text("\n".join(lines) + "\n")
    (directory / "constructor-returns.json").write_text(json.dumps(rows, indent=2) + "\n")
