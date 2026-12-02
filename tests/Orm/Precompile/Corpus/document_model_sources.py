"""Exercise the constructor, aggregate and path-policy receivers recorded in the JSON source catalog."""
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
ARRAY = "Sql.JsonArray(Sql.One())"
ENTRY = 'Sql.JsonEntry(Sql.Literal("n"), Sql.One())'
RECEIVERS = {
    "JSONArray": ARRAY,
    "JSONArrayQuery": "Sql.JsonArray(Sql.Select(Sql.One()))",
    "JSONObject": f"Sql.JsonObject({ENTRY})",
    "JSONArrayAgg": "Sql.JsonArrayAgg(Sql.One())",
    "JSONObjectAgg": f"Sql.JsonObjectAgg({ENTRY})",
    "JSONQuery": f'Sql.JsonQuery({ARRAY}, Sql.Literal("$"))',
    "JSONValue": f'Sql.JsonValue({ARRAY}, Sql.Literal("$[0]"))',
}


def projected(field, expected):
    return "Sql.Select(" + field + ")", expected


def number(field, expected):
    return projected(field, f"value is int n && n == {expected}")


def metadata(value, expected):
    return number(f"Sql.Literal((int){value})", expected)


def document(field, expected, binary=False):
    text = json.dumps(json.dumps(expected, separators=(",", ":")))
    carrier = "JsonbText" if binary else "JsonText"
    return projected(field, f"value is {carrier} doc && System.Text.Json.Nodes.JsonNode.DeepEquals("
                     f"System.Text.Json.Nodes.JsonNode.Parse(doc.JsonData()), System.Text.Json.Nodes.JsonNode.Parse({text}))")


def model_case(row, method):
    kind = row["DeclaringType"].removeprefix("org.jooq.impl.QOM.")
    name = method["MethodName"]
    if kind in {"IsJson", "IsNotJson"}:
        value = 'Sql.Literal("[1]")'
        predicate = f"Sql.{kind}({value})"
        if name == "WithIsJsonField":
            predicate += '.WithIsJsonField(Sql.Literal("[2]"))'
        field = predicate + ".GetIsJsonField().AsField(SqlTypes.Text)"
        return projected(field, 'value is string s && s == "' + ("[2]" if name.startswith("With") else "[1]") + '"')
    if kind not in RECEIVERS:
        return None
    receiver = RECEIVERS[kind]
    if name in {"GetJsonNullOption", "WithJsonNullOption"}:
        return metadata(receiver + ".WithJsonNullOption(JsonNullOption.Absent).GetJsonNullOption()", "(int)JsonNullOption.Absent")
    if name in {"GetJsonReturning", "Returning"}:
        return projected("Sql.Literal(" + receiver + ".Returning(SqlTypes.NullableText).GetJsonReturning()!.Id.Value)",
                         'value is string id && id == "text"')
    if name == "WithoutJsonReturning":
        nullable = kind in {"JSONArrayAgg", "JSONObjectAgg", "JSONQuery", "JSONValue"}
        query = receiver + ".Returning(SqlTypes.NullableText).WithoutJsonReturning(Sql.GetDataType<JsonText" + ("?" if nullable else "") + ">())"
        expected = {"JSONObject": {"n": 1}, "JSONObjectAgg": {"n": 1}, "JSONValue": 1}.get(kind, [1])
        return document(query, expected)
    if name in {"GetJsonBaseType", "WithJsonBaseType"}:
        nullable = kind in {"JSONQuery", "JSONValue"}
        witness = "Sql.GetDataType<JsonText" + ("?" if nullable else "") + ">()"
        return projected(f"Sql.Literal({receiver}.WithJsonBaseType({witness}).GetJsonBaseType().Id.Value)",
                         'value is string id && id == "json"')
    if name in {"GetJsonOnEmpty", "WithJsonOnEmpty", "GetJsonOnError", "WithJsonOnError"}:
        role = "OnEmpty" if "Empty" in name else "OnError"
        policy = "JsonPathOutcome.Null" if "Empty" in name else "JsonPathOutcome.Error"
        return metadata(f"{receiver}.WithJson{role}({policy}).GetJson{role}()", "(int)" + policy)
    if name in {"GetJsonOnEmptyDefault", "WithJsonOnEmptyDefault", "GetJsonOnErrorDefault", "WithJsonOnErrorDefault"}:
        role = "OnEmpty" if "Empty" in name else "OnError"
        result = receiver + f".Returning(SqlTypes.NullableInt32).WithJson{role}Default(Sql.Value((int?)13))"
        return number(result + f".GetJson{role}Default()!.AsField(SqlTypes.NullableInt32)", 13)
    if name in {"GetJsonArrayFields", "WithJsonArrayFields"}:
        return number("Sql.Literal(" + receiver + ".WithJsonArrayFields(new IField[] { Sql.Two(), Sql.Zero() }).GetJsonArrayFields().Length)", 2)
    if name in {"GetJsonObjectEntries", "WithJsonObjectEntries"}:
        items = '(IEnumerable<SqlJsonEntry>)[Sql.NoJsonEntry(), Sql.JsonEntry(Sql.Literal("a"), Sql.Two()), Sql.JsonEntry(Sql.Literal("b"), Sql.Zero())]'
        return number(f"Sql.Literal({receiver}.WithJsonObjectEntries({items}).GetJsonObjectEntries().Length)", 2)
    if name in {"WithJsonArrayAggField", "GetJsonArrayAggField"}:
        return number(receiver + ".WithJsonArrayAggField(Sql.Two()).GetJsonArrayAggField().AsField(SqlTypes.Int32)", 2)
    if name == "GetJsonArrayAggDistinct":
        return projected("Sql.Literal(Sql.JsonArrayAggDistinct(Sql.One()).GetJsonArrayAggDistinct())", "value is true")
    if name in {"WithJsonArraySelect", "GetJsonArraySelect"}:
        return receiver + ".WithJsonArraySelect(Sql.Select(Sql.Two())).GetJsonArraySelect(SqlTypes.Int32)", "value is int n && n == 2"
    if name in {"WithJsonObjectAggEntry", "GetJsonObjectAggEntry"}:
        replacement = 'Sql.JsonEntry(Sql.Literal("next"), Sql.Two())'
        return number(receiver + f".WithJsonObjectAggEntry({replacement}).GetJsonObjectAggEntry().GetJsonEntryValue().AsField(SqlTypes.Int32)", 2)
    return None


def factory_case(row, method):
    owner = row["DeclaringType"].removeprefix("org.jooq.")
    name = method["MethodName"]
    types = [p["Type"] for p in method["Parameters"]]
    if owner in {"JSON", "JSONB"}:
        constructor = "Jsonb" if owner == "JSONB" else "Json"
        if name.endswith("OrNull"):
            return projected(f'Sql.Value(Sql.{constructor}OrNull("[7]")!.Value.JsonData())', 'value is string s && s == "[7]"')
        return projected(f'Sql.Value(Sql.{constructor}("[7]").JsonData())', 'value is string s && s == "[7]"')
    if owner == "Field" and name in {"IsJson", "IsNotJson"}:
        valid = name == "IsJson"
        return projected(f'Sql.Field(Sql.{name}(Sql.Literal("[7]")))', "value is " + ("true" if valid else "false"))
    if owner == "JSONEntry":
        if name in {"get_Key", "GetJsonEntryKey"}:
            suffix = ".Key" if name == "get_Key" else ".GetJsonEntryKey().AsField(SqlTypes.Text)"
            return projected(ENTRY + suffix, 'value is string s && s == "n"')
        suffix = ".Value" if name == "get_Value" else ".GetJsonEntryValue().AsField(SqlTypes.Int32)"
        return number(ENTRY + suffix, 1)
    if owner == "JSONEntryValueStep":
        if len(types) == 1:
            args = "Sql.Two()"
        elif types[0].startswith("Korda.Orm.Query"):
            args = "Sql.Select(Sql.Two()), SqlTypes.NullableInt32"
        else:
            args = "2, SqlTypes.Int32"
        return document(f'Sql.JsonObject(Sql.Key(Sql.Literal("n")).Value({args}))', {"n": 2})
    if owner.startswith("JSON") and owner.endswith("Step"):
        kind = next((k for k in sorted(RECEIVERS, key=len, reverse=True) if owner.startswith(k)), None)
        if not kind:
            return None
        receiver = RECEIVERS[kind]
        if name in {"AbsentOnNull", "NullOnNull"}:
            option = "Absent" if name == "AbsentOnNull" else "Null"
            return metadata(f"{receiver}.{name}().GetJsonNullOption()", "(int)JsonNullOption." + option)
        if name == "OrderBy":
            fields = "Sql.One().Asc(), Sql.Two().Desc()" if types[-1].endswith("[]") else "(IEnumerable<SortField>)[Sql.One().Asc(), Sql.Two().Desc()]"
            return document(f"{receiver}.OrderBy({fields})", [1])
        if name == "Returning":
            return projected(f"Sql.Literal({receiver}.Returning(SqlTypes.NullableText).GetJsonReturning()!.Id.Value)",
                             'value is string id && id == "text"')
        if name in {"Default", "OnEmpty", "OnError"}:
            policy = "OnError" if name == "OnError" else "OnEmpty"
            option = receiver + f".Returning(SqlTypes.NullableInt32).Default(Sql.Literal((int?)7)).{policy}()"
            return number(option + f".GetJson{policy}Default()!.AsField(SqlTypes.NullableInt32)", 7)
        if name in {"ErrorOnEmpty", "ErrorOnError", "NullOnEmpty", "NullOnError"}:
            which = "OnEmpty" if name.endswith("Empty") else "OnError"
            expected = "(int)JsonPathOutcome." + ("Error" if name.startswith("Error") else "Null")
            return metadata(f"{receiver}.{name}().GetJson{which}()", expected)
    if owner != "impl.DSL":
        return None
    binary = name.startswith("Jsonb")
    op = name.removeprefix("Jsonb" if binary else "Json")
    if name == "NoJsonEntry":
        args = "" if not types else "SqlTypes.Int32" if "SqlType" in types[0] else "Sql.One()"
        return document(f"Sql.JsonObject({ENTRY}, Sql.NoJsonEntry({args}))", {"n": 1})
    if name == "JsonEntry":
        if len(types) == 1:
            args = 'Sql.One().As("n")'
        else:
            key = '"n"' if types[0] == "System.String" else 'Sql.Literal("n")'
            if "Query" in types[1]:
                value = "Sql.Select(Sql.One()), SqlTypes.NullableInt32"
            elif "Field" in types[1]:
                value = "Sql.One()"
            else:
                value = "1, SqlTypes.Int32"
            args = key + ", " + value
        return document(f"Sql.JsonObject(Sql.JsonEntry({args}))", {"n": 1})
    if op not in {"Array", "ArrayAgg", "ArrayAggDistinct", "Object", "ObjectAgg"}:
        return None
    if op == "Object" and row["Signature"].endswith("()"):
        return document(f"Sql.{name}(new SqlJsonEntry[] {{ }})", {}, binary)
    if op.startswith("Array"):
        if op != "Array":
            args = "Sql.One()"
        elif types[0].endswith("[]"):
            args = "new IField[] { Sql.One() }"
        elif "IEnumerable" in types[0]:
            args = "(IEnumerable<IField>)[Sql.One()]"
        else:
            args = "Sql.Select(Sql.One())"
        expected = [1]
    else:
        expected = {"n": 1}
        if len(types) > 1:
            key = '"n"' if types[0] == "System.String" else 'Sql.Literal("n")'
            value = "Sql.Select(Sql.One()), SqlTypes.NullableInt32" if "Query" in types[1] else "Sql.One()"
            args = key + ", " + value
        elif "IEnumerable" in types[0]:
            args = f"(IEnumerable<SqlJsonEntry>)[{ENTRY}]"
        elif types[0] == "Korda.Orm.IField[]":
            args = 'new IField[] { Sql.One().As("n") }'
        elif types[0].endswith("SqlJsonEntry[]"):
            args = f"new SqlJsonEntry[] {{ {ENTRY} }}"
        elif "SqlJsonEntry" in types[0]:
            args = ENTRY
        else:
            args = 'Sql.One().As("n")'
    return document(f"Sql.{name}({args})", expected, binary)


def write(output, only=None):
    output.mkdir(parents=True, exist_ok=True)
    catalog = json.loads((ROOT / "src/Orm/Language/Catalog/operations/E13.json").read_bytes())
    bindings = json.loads((ROOT / "src/Orm/Compiler/Catalog/method-bindings.json").read_bytes())["Bindings"]
    indexed = {binding["DocumentationId"]: binding for binding in bindings}
    cases = []
    for row in catalog["Signatures"]:
        if only is not None and row["Id"] not in only:
            continue
        tested = set()
        for method in row["CSharpMethods"]:
            symbol = documentation_id(method)
            if symbol in tested:
                continue
            tested.add(symbol)
            is_model = row["DeclaringType"].startswith("org.jooq.impl.QOM.")
            example = model_case(row, method) if is_model else factory_case(row, method)
            if example is not None:
                routes = {arm["OperationId"] for arm in indexed[symbol].get("ReceiverOperations", [])}
                selected = row["OperationId"] if row["OperationId"] in routes else None
                if selected == "document.returning" and not is_model:
                    kind = row["DeclaringType"].removeprefix("org.jooq.").removesuffix("ReturningStep").lower()
                    selected = f"model.e13.{kind}.replace-returning"
                    assert selected in routes
                binary = method["MethodName"].startswith("Jsonb") and method["DeclaringType"] == "Korda.Orm.Sql" and row["DeclaringType"] == "org.jooq.impl.DSL"
                denied = {"Sqlite": "KORM-DIALECT-001/Sqlite.Type", "MySql": "KORM-DIALECT-001/mysql.type",
                          "MariaDb": "KORM-DIALECT-001/mariadb.type"} if binary else {}
                cases.append((row["Id"], symbol, selected, denied, *example))
    records = []
    for start in range(0, len(cases), 24):
        batch = cases[start:start + 24]
        group = f"DocumentModel{start // 24:02d}"
        lines = ["using System;", "using System.Collections.Generic;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
        for prefix in ("", "Ordinary"):
            if prefix:
                lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare the original JSON option and model results.")]')
            lines += [f"internal static class {prefix}{group}", "{"]
            for index, (source, symbol, selected, denied, query, expected) in enumerate(batch, start):
                member = f"Model{index:03d}"
                lines += [f"    internal static int {member}(OrmSession session)", "    {",
                          f"        object? value = {query}.Single(session);",
                          f'        return {expected} ? 1 : throw new InvalidOperationException($"Unexpected JSON model result {{value}}.");', "    }"]
                if not prefix:
                    records.append(dict(group=group, method=member, source=source, symbol=symbol,
                                        selectedOperation=selected, refusals=denied))
            lines.append("}")
        lines += [f"internal static class {group}Controls", "{",
                  "    internal static void Run(Action<string,Func<OrmSession,int>,Func<OrmSession,int>> check)", "    {"]
        for item in records[-len(batch):]:
            member = item["method"]
            lines.append(f'        check("{member}", {group}.{member}, Ordinary{group}.{member});')
        (output / (group + ".cs")).write_text("\n".join(lines + ["    }", "}", ""]))
    (output / "document-models.json").write_text(json.dumps(records, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
