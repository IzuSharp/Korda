"""Keep the receiver's JSON storage type separate from the requested RETURNING type."""
import json


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    value = 'Sql.Literal("snow 雪")'
    table = 'var t = Table.Define(Sql.Name("constructor_aggregate_rows"));'
    column = 't.Column("v", SqlTypes.NullableText)'
    inputs = {
        "Array": (f"Array({value})", False),
        "Query": (f"Array(Sql.Select({value}))", False),
        "Object": (f'Object(Sql.Literal("member"), {value})', False),
        "ArrayAgg": (f'ArrayAgg({column})', True),
        "ObjectAgg": (f'ObjectAgg(t.Column("k", SqlTypes.Text), {column})', True),
    }
    declarations, cases = [], []
    for shape, (operation, aggregate) in inputs.items():
        for variant in ("JsonbToText", "JsonToJsonb", *(("WindowText", "WindowJson") if aggregate else ())):
            window = variant.startswith("Window")
            binary_input = variant == "JsonbToText"
            binary_output = variant == "JsonToJsonb"
            as_text = variant in ("JsonbToText", "WindowText")
            carrier = ("JsonbText" if binary_output else "JsonText") + ("?" if aggregate else "")
            target = "SqlTypes.NullableText" if as_text else f"Sql.GetDataType<{carrier}>()"
            name = shape + variant
            call = f'Sql.{"Jsonb" if binary_input else "Json"}{operation}.NullOnNull().Returning({target})'
            if window:
                call += ".Over(Sql.Window())"
            query = f"Sql.Select({call})" + (".From(t)" if aggregate else "") + (".LimitLiteral(1)" if window else "")
            read = "result!" if as_text else ('result?.JsonData() ?? throw new InvalidDataException("Missing aggregate result.")' if aggregate else "result.JsonData()")
            declarations.append(f"    internal static string {name}(OrmSession session) {{ {table if aggregate else ''} var result = {query}.Single(session); return {read}; }}")
            cases.append(dict(name=name, shape=shape, window=window, binaryInput=binary_input))
    lines = ["#nullable enable", "using Korda.Orm;", "using Korda.Orm.Execution;", "using System.Text.Json;"]
    for ordinary in (False, True):
        if ordinary:
            lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Exercise ordinary JSON result storage and window rendering.")]')
        lines += ["internal static class " + ("Original" if ordinary else "") + "JsonReturningProfiles",
                  "{", *declarations, "}"]
    lines += ["internal static class JsonReturningProfileChecks", "{",
              "    internal static void Run(OrmSession session, DatabaseFamily family)", "    {"]
    for c in cases:
        n = c["name"]
        lines.append(f'        Check("{n}", "{c["shape"]}", {str(c["window"]).lower()}, JsonReturningProfiles.{n}, OriginalJsonReturningProfiles.{n});')
    lines += ['''        void Check(string name, string shape, bool window, params Func<OrmSession,string>[] readers)
        {
            bool available = window ? family != DatabaseFamily.MariaDb : family == DatabaseFamily.PostgreSql;
            foreach (var read in readers)
            {
                string json;
                try { json = read(session); }
                catch (KordaOrmException ex) when (!available && ex.Code == "KORM-DIALECT-001")
                {
                    bool aggregate = shape.EndsWith("Agg", StringComparison.Ordinal);
                    string operation = window ? "document.aggregate.window" :
                        name.EndsWith("JsonbToText", StringComparison.Ordinal) ? (aggregate ? "document.aggregate.type" : "jsonb.type") :
                        family switch
                        {
                            DatabaseFamily.Sqlite => "Sqlite.Type",
                            DatabaseFamily.MySql => "mysql.type",
                            DatabaseFamily.MariaDb => aggregate ? "document.aggregate.options" : "mariadb.type",
                            _ => throw new InvalidOperationException(name)
                        };
                    if (ex.Operation != operation) throw new InvalidDataException($"{family} {name}: expected {operation}, got {ex.Operation}.", ex);
                    continue;
                }
                if (!available) throw new InvalidDataException($"{family} accepted {name}.");
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                bool valid = shape switch
                {
                    "Array" or "Query" => root.GetArrayLength() == 1 && root[0].GetString() == "snow 雪",
                    "Object" => root.GetProperty("member").GetString() == "snow 雪",
                    "ArrayAgg" => root.GetArrayLength() == 3 && root.EnumerateArray().Count(x => x.GetString() == "snow 雪") == 2
                        && root.EnumerateArray().Count(x => x.ValueKind == JsonValueKind.Null) == 1,
                    "ObjectAgg" => root.EnumerateObject().Count() == 3 && root.GetProperty("b").ValueKind == JsonValueKind.Null
                        && root.GetProperty("a").GetString() == "snow 雪" && root.GetProperty("c").GetString() == "snow 雪",
                    _ => throw new ArgumentException(shape)
                };
                if (!valid) throw new InvalidDataException($"{family} {name} returned {json}.");
            }
        }
    }
}''']
    (directory / "JsonReturningProfiles.cs").write_text("\n".join(lines) + "\n")
    (directory / "json-returning-profiles.json").write_text(json.dumps(cases, indent=2) + "\n")
