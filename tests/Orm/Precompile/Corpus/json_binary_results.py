"""Verify the binary wire payload of JSON constructors, groups and windows."""
import json


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    operand = 'Sql.Value(value, SqlTypes.NullableText)'
    column = 't.Column("v", SqlTypes.NullableText)'
    functions = {
        "Array": f"Sql.JsonArray({operand}, Sql.Literal(3))",
        "Query": f"Sql.JsonArray(Sql.Select({operand}))",
        "Object": f'Sql.JsonObject(Sql.Literal("member"), {operand})',
        "ArrayAgg": f'Sql.JsonArrayAgg({column})',
        "ObjectAgg": f'Sql.JsonObjectAgg(t.Column("k", SqlTypes.Text), {column})',
    }
    methods, calls = [], []
    for shape, function in functions.items():
        aggregate = shape.endswith("Agg")
        for variant in (("Rows", "Empty", "Window") if aggregate else ("Value",)):
            name = shape + variant
            setup = 'var t = Table.Define(Sql.Name("json_binary_rows"));' if aggregate else ""
            expression = function + ".NullOnNull().Returning(SqlTypes.NullableBinary)"
            if variant == "Window":
                expression += ".Over(Sql.Window())"
            query = f'Sql.Select({expression})' + (".From(t)" if aggregate else "")
            if variant == "Empty":
                query += ".Where(Sql.False())"
            if variant == "Window":
                query += ".LimitLiteral(1)"
            methods.append(f'    internal static byte[]? {name}(OrmSession session, string? value) {{ {setup} return {query}.Single(session); }}')
            calls.append((shape, variant, name))
    lines = ['#nullable enable', 'using Korda.Orm;', 'using Korda.Orm.Execution;', 'using System.Data.Common;',
             'using System.Text;', 'using System.Text.Json;']
    for ordinary in (False, True):
        if ordinary:
            lines += ['[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the native binary JSON result.")]']
        lines += ['internal static class ' + ('Original' if ordinary else '') + 'BinaryResults', '{', *methods, '}']
    lines += ['internal static class BinaryResultChecks', '{', '''    internal static void Prepare(DbConnection db)
    {
        using var cmd = db.CreateCommand();
        foreach (string sql in new[] { "DROP TABLE IF EXISTS json_binary_rows",
            "CREATE TABLE json_binary_rows(k VARCHAR(10),v VARCHAR(80))",
            "INSERT INTO json_binary_rows VALUES ('a','snow 雪🦆'),('b',NULL),('c','snow 雪🦆')" })
        {
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
    internal static void Run(OrmSession session, DatabaseFamily family)
    {''']
    for shape, variant, name in calls:
        lines.append(f'        Check("{shape}", "{variant}", BinaryResults.{name}, OriginalBinaryResults.{name});')
    lines += ['''        void Check(string shape, string variant, params Func<OrmSession,string?,byte[]?>[] readers)
        {
            foreach (var read in readers)
            foreach (var input in new string?[] { "snow 雪🦆\\\"\\\\\\t", "", null })
            {
                bool refused = family == DatabaseFamily.MariaDb && variant == "Window";
                byte[]? bytes;
                try { bytes = read(session, input); }
                catch (KordaOrmException ex) when (refused && ex.Code == "KORM-DIALECT-001" && ex.Operation == "document.aggregate.window") { continue; }
                if (refused) throw new InvalidDataException("A MariaDB JSON aggregate window unexpectedly succeeded.");
                if (variant == "Empty")
                {
                    if (bytes is not null) throw new InvalidDataException("Expected SQL NULL for an empty aggregate.");
                    continue;
                }
                if (bytes is null || bytes.Length == 0) throw new InvalidDataException("Expected a nonempty UTF-8 JSON result.");
                _ = new UTF8Encoding(false, true).GetCharCount(bytes);
                using var parsed = JsonDocument.Parse(bytes);
                var result = parsed.RootElement;
                bool match = shape switch
                {
                    "Array" => result.GetArrayLength() == 2 && result[0].GetString() == input && result[1].GetInt32() == 3,
                    "Query" => result.GetArrayLength() == 1 && result[0].GetString() == input,
                    "Object" => result.GetProperty("member").GetString() == input,
                    "ArrayAgg" => result.GetArrayLength() == 3 && result.EnumerateArray().Count(x => x.GetString() == "snow 雪🦆") == 2
                        && result.EnumerateArray().Count(x => x.ValueKind == JsonValueKind.Null) == 1,
                    "ObjectAgg" => result.EnumerateObject().Count() == 3 && result.GetProperty("a").GetString() == "snow 雪🦆"
                        && result.GetProperty("b").ValueKind == JsonValueKind.Null && result.GetProperty("c").GetString() == "snow 雪🦆",
                    _ => throw new ArgumentException(shape)
                };
                if (!match) throw new InvalidDataException($"{family} {shape}/{variant} produced {result.GetRawText()}.");
            }
        }
    }
}''']
    (directory / 'BinaryResults.cs').write_text('\n'.join(lines) + '\n')
    (directory / 'binary-results.json').write_text(json.dumps([r[-1] for r in calls]) + '\n')
