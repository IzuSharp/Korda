"""Exercise the twelve original JSON_VALUE and JSON_QUERY policy and RETURNING declarations on literal and runtime paths."""
from collections import Counter
from decimal import Decimal
import hashlib
import json
from pathlib import Path

PATHS = {
    "Runtime": None,
    "Member": "$.v",
    "MembersAtIndex": "$.items[0].v",
    "LaxMembersAtIndex": "lax $.items[0].v",
    "StrictMembersAtIndex": "strict $.items[0].v",
    "TypeMethod": "$.items[0].v.type()",
    "Filter": "$.items[*] ? (@.ok == true).v",
    "RootIndex": "$[0]",
    "TerminalSequence": "$.items[*]",
}
WILDCARD_INPUTS = (
    (None, "$[*]"), ("null", "$[*]"), ("[]", "$[*]"), ('["one"]', "$[*]"),
    ("[3,2]", "$[*]"), ("3", "strict $[*]"), ("[[7],[]]", "strict $[*][*]"),
    ('[{"n":3},{}]', "strict $[*].n[*]"), ('{"a.b":[{"v":"ok"}]}', '$."a.b"[*].v'),
    ("[null]", "strict $[*]"),
)
RANGE_INPUTS = (
    (None, "$[0 to last]"), ("null", "$[last to last]"), ("[]", "$[0 to last]"),
    ('["one"]', "$[0 to last]"), ("[3,2]", "$[0 to last]"), ("3", "strict $[0 to 0]"),
    ("[3,2,1]", "$[-2 to +0]"), ("[3,2,1]", "strict $[2 to 0]"),
    ("[[3,2],[],[1]]", "$[*][0 to last]"), ("[null]", "strict $[last to last]"),
)
LIST_INPUTS = (
    (None, "$[0,1]"), ("null", "$[-1,0]"), ("[]", "$[last,0]"), ('["one"]', "$[-1,0]"),
    ("[3,2,1]", "$[1,0,1]"), ("[3,2,1]", "strict $[0,2147483647]"),
    ("[3,2,1]", "$[0 to 1,1 to last]"), ("3", "strict $[0,0]"),
    ("[[3,2],[],[1]]", "$[*][1,0]"), ("[null]", "strict $[last,0]"),
)
CHANGING_INPUTS = {"-wildcard": WILDCARD_INPUTS, "-range": RANGE_INPUTS, "-list": LIST_INPUTS}
RECEIVERS = ("Value", "Query", "WrappedQuery")
POLICIES = ("NullOnEmpty", "ErrorOnEmpty", "NullOnError", "ErrorOnError", "DefaultOnEmpty", "DefaultOnError", "Returning")


# Keep the numeric lexemes intact. JSON_VALUE returns their SQL text form and
# JSON_QUERY must preserve the numeric value without an intermediate double.
SELECTED_SCALARS = (
    'true', 'false', '"true"', '"false"', '"1.20"', '"001"', '1.20', '-0.000',
    '1.2300e-5', '1e+2', '12345678901234567890123', '"12345678901234567890123"',
)
DOCUMENTS = (
    None,
    'null',
    '{}',
    '{"v":"direct"}',
    '{"v":null}',
    '{"v":[1,2]}',
    '[]',
    '[1,2]',
    '{"items":[]}',
    '{"items":{"v":"object"}}',
    '{"items":[{"v":"a","ok":true}]}',
    '{"items":[{"v":null,"ok":true},{"v":"b","ok":false}]}',
    '{"items":[{"v":"a","ok":true},{"v":"b","ok":true}]}',
    '{"items":[{"v":[1,2],"ok":true}]}',
    '{"items":[[{"v":"nested"}]]}',
    '{"items":[[{"v":"left"},{"v":"right"}]]}',
    '{"items":[[[],{"v":"last"}]]}',
    '[{"v":"one"},{"v":"two"}]',
    '{"items":[{"ok":false,"v":"wrong"},{"ok":true,"v":"right"}]}',
    '{"items":null}',
    '{"items":[1]}',
    '{"items":[[{"v":null},{"other":2}]]}',
    *('{"v":' + value + ',"items":[{"v":' + value + ',"ok":true}]}' for value in SELECTED_SCALARS),
)


def write(app, paths=PATHS):
    methods, cases = [], []
    for receiver in RECEIVERS:
        for policy in POLICIES:
            for path in paths:
                literal = PATHS[path]
                name = receiver + policy + path
                document = "Sql.Value(doc())"
                operand = "Sql.Value(path(), SqlTypes.Text)" if literal is None else f"Sql.Literal({json.dumps(literal)}, SqlTypes.Text)"
                if receiver == "Value":
                    sql = f"Sql.JsonValue({document}, {operand}).Returning(SqlTypes.NullableText)"
                    result = "result"
                else:
                    wrapper = "WithoutWrapper" if receiver == "Query" else "WithUnconditionalWrapper"
                    sql = f"Sql.JsonQuery({document}, {operand}).Returning(Sql.GetDataType<JsonText?>()).{wrapper}()"
                    result = "result?.JsonData()"
                if policy.startswith("Default"):
                    sentinel = "empty" if policy == "DefaultOnEmpty" else "error"
                    fallback = (f'Sql.Value("{sentinel}", SqlTypes.NullableText)' if receiver == "Value" else
                                f'Sql.Value(Sql.JsonOrNull({json.dumps(json.dumps(sentinel))}))')
                    sql += (f".Default({fallback}).{policy.removeprefix('Default')}()" if receiver == "Value"
                            else f".{policy}({fallback})")
                elif policy != "Returning":
                    sql += f".{policy}()"
                methods.append(f"    internal static string? {name}(Func<JsonText?> doc, Func<string> path, Func<OrmSession> session)"
                               f" {{ var result = Sql.Select({sql}).Single(session()); return {result}; }}")
                cases.append(f"        new({json.dumps(receiver)}, {json.dumps(policy)}, {json.dumps(path)}, {json.dumps(literal or '$.items[0].v')}, "
                             f"CompiledPathPolicies.{name}, OriginalPathPolicies.{name}),")
    for original in (False, True):
        name = "OriginalPathPolicies" if original else "CompiledPathPolicies"
        preamble = ["#nullable enable", "using Korda.Orm; using Korda.Orm.Execution;"]
        if original:
            preamble.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Run the original SQL/JSON expression.")]')
        (app / (name + ".cs")).write_text("\n".join([*preamble, "internal static class " + name, "{", *methods, "}"]) + "\n")
    documents = ",\n".join("        " + json.dumps(value) for value in DOCUMENTS)
    (app / "PathPolicyCases.cs").write_text(
        "#nullable enable\ninternal static partial class PathPolicyChecks\n{\n    private static readonly PathCase[] Cases = [\n"
        + "\n".join(cases) + "\n    ];\n    private static readonly string?[] Documents = [\n" + documents + "\n    ];\n"
        + "".join("    private static readonly (string? Document, string Path)[] " + name + " = [\n"
                  + "\n".join(f"        ({json.dumps(doc)}, {json.dumps(path)})," for doc, path in samples) + "\n    ];\n"
                  for name, samples in (("ChangingWildcards", WILDCARD_INPUTS), ("ChangingRanges", RANGE_INPUTS), ("ChangingLists", LIST_INPUTS))) + "}\n")
    (app / "Program.cs").write_bytes(Path(__file__).with_name("DocumentPathPolicyProgram.cs.txt").read_bytes())
    write_column_path(app, original=True)
    write_column_path(app)
    write_staged_defaults(app)
    (app / "PathPolicyChecks.cs").write_bytes(Path(__file__).with_name("DocumentPathPolicyChecks.cs.txt").read_bytes())


def write_staged_defaults(app):
    for original in (False, True):
        name = ("Original" if original else "Compiled") + "StagedDefaults"
        source = ["#nullable enable", "using Korda.Orm; using Korda.Orm.Execution;"]
        if original:
            source.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Check staged argument evaluation.")]')
        source.extend(["internal static class " + name, "{"])
        for policy in ("OnEmpty", "OnError"):
            source.extend([
                "    internal static string? " + policy + "(Func<JsonText?> doc, Func<string> path, Func<string?> fallback, Func<OrmSession> session) =>",
                "        Sql.Select(Sql.JsonValue(Sql.Value(doc()), Sql.Value(path(), SqlTypes.Text)).Returning(SqlTypes.NullableText)",
                "            .Default(Sql.Value(fallback(), SqlTypes.NullableText))." + policy + "()).Single(session());",
            ])
        (app / (name + ".cs")).write_text("\n".join([*source, "}", ""]))


def write_column_path(app, original=False):
    name = "OriginalColumnPath" if original else "CompiledColumnPath"
    attribute = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Exercise a path read from a physical row.")]' if original else ""
    (app / (name + ".cs")).write_text('''#nullable enable
using Korda.Orm;
using Korda.Orm.Execution;
''' + attribute + "\ninternal static class " + name + '''
{
    internal static string? Read(OrmSession session)
    {
        var t = Table.Define(Sql.Name("korda_path_rows")).As("r");
        return Sql.Select(Sql.JsonValue(t.Column("payload", Sql.GetDataType<JsonText?>()), t.Column("selector", SqlTypes.Text)).Returning(SqlTypes.NullableText).NullOnError()).From(t).Single(session);
    }
    internal static string? WithDocument(Func<JsonText?> document, Func<OrmSession> session)
    {
        var t = Table.Define(Sql.Name("korda_path_rows")).As("r");
        return Sql.Select(Sql.JsonValue(Sql.Value(document()), t.Column("selector", SqlTypes.Text)).Returning(SqlTypes.NullableText).NullOnError()).From(t).Single(session());
    }
    internal static string? WithPath(Func<string> path, Func<OrmSession> session)
    {
        var t = Table.Define(Sql.Name("korda_path_rows")).As("r");
        return Sql.Select(Sql.JsonValue(t.Column("payload", Sql.GetDataType<JsonText?>()), Sql.Value(path(), SqlTypes.Text)).Returning(SqlTypes.NullableText).NullOnError()).From(t).Single(session());
    }
}
''')


def operations(catalog):
    records = json.loads((catalog / "operations/E13.json").read_bytes())["Signatures"]
    originals = {}
    for row in records:
        declaring = row["DeclaringType"].removeprefix("org.jooq.")
        if declaring not in ("JSONQueryOnStep", "JSONValueOnStep", "JSONQueryReturningStep",
                             "JSONValueReturningStep", "JSONValueDefaultStep"):
            continue
        method, = row["CSharpMethods"]
        name = method["MethodName"]
        if declaring == "JSONValueDefaultStep":
            name = "Default" + name
        if name not in POLICIES:
            continue
        receiver = "Query" if declaring.startswith("JSONQuery") else "Value"
        key = receiver, name
        assert key not in originals
        originals[key] = row["Id"], row["OperationId"]
    assert len(originals) == 12 and len({op for _, op in originals.values()}) == 7
    # JSON_QUERY uses its direct outcome setter. Only the staged JSON_VALUE spelling owns the two pinned default-step declarations.
    for name in ("DefaultOnEmpty", "DefaultOnError"):
        originals["Query", name] = originals["Value", name]
    return originals


AVAILABLE = tuple(PATHS)
JSON_TABLE = "document.json-table-path."


def check_manifest(manifest, sources, catalog):
    data = json.loads(manifest.read_bytes())
    compiled = {s["source"]["startLine"]: s for s in data["sites"]
                if s["source"]["logicalPath"] == "CompiledPathPolicies.cs"}
    profile_ids = {name: "catalog:" + hashlib.sha256((catalog / (name + ".json")).read_bytes()).hexdigest()
                   for name in ("mysql-8.4", "mariadb-11.8", "postgresql-18", "sqlite-3.45")}
    names = {(receiver + policy + path): (receiver, policy, path)
             for receiver in RECEIVERS for policy in POLICIES for path in PATHS}
    identities = operations(Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog")
    covered = set()
    for number, site in compiled.items():
        line = sources.read_text().splitlines()[number - 1]
        name = line.split("internal static string? ", 1)[1].split("(", 1)[0]
        receiver, policy, path = names[name]
        semantic = "Value" if receiver == "Value" else "Query"
        assert site["classification"] == "Compiled" and identities[semantic, policy][1] in site["bindingIds"], name
        assert ("document.json-value" if semantic == "Value" else "document.json-query") in site["bindingIds"], name
        templates = {t["profileIdentity"] for t in site["templates"]}
        for profile, provenance in profile_ids.items():
            candidates = [c for c in site["candidates"] if c["provenance"] == provenance]
            assert len(candidates) == (6 if profile in ("mysql-8.4", "mariadb-11.8") else 1), (name, profile)
            assert all(c["rejectionReason"] is None and c["profileIdentity"] in templates for c in candidates), (name, profile)
        covered.add(name)
    original = [s for s in data["sites"] if s["source"]["logicalPath"] == "OriginalPathPolicies.cs"]
    assert covered == names.keys() and len(original) == len(covered)
    assert all(s["classification"] == "RuntimeExplicit" and not s["templates"] for s in original)
    column_sites = [s for s in data["sites"] if s["source"]["logicalPath"] == "CompiledColumnPath.cs"]
    column_controls = [s for s in data["sites"] if s["source"]["logicalPath"] == "OriginalColumnPath.cs"]
    assert len(column_sites) == len(column_controls) == 3
    assert sorted(s["source"]["startLine"] for s in column_sites) == sorted(s["source"]["startLine"] for s in column_controls)
    assert all(s["classification"] == "RuntimeExplicit" and not s["templates"] for s in column_controls)
    for site in column_sites:
        assert site["classification"] == "Compiled"
        assert {c["provenance"] for c in site["candidates"]} == set(profile_ids.values())
        assert len(site["candidates"]) == len(site["templates"]) == 14
        assert all(c["rejectionReason"] is None for c in site["candidates"])
        assert {c["profileIdentity"] for c in site["candidates"]} == {t["profileIdentity"] for t in site["templates"]}
    return len(compiled), sum(len(s["templates"]) for s in compiled.values()), len(original)


def outcomes(log, record="policy"):
    rows, prepared = {}, set()
    for line in log.read_text().splitlines():
        fields = line.split("\t")
        if fields[0] == record:
            _, receiver, operation, path, index, value = fields
            key = receiver, operation, path, int(index)
            assert rows.setdefault(key, value) == value, key
        elif fields[0] == "prepared":
            prepared.add(tuple(fields[1:]))
    inputs = next((len(samples) for group, samples in CHANGING_INPUTS.items() if record.endswith(group)), len(PATHS) * len(DOCUMENTS))
    assert len(rows) == len(RECEIVERS) * len(POLICIES) * inputs, log
    return rows, prepared


def equivalent_value(actual, expected):
    if actual.startswith("json/") and expected.startswith("json/"):
        def read(value):
            return json.loads(value[5:], parse_int=Decimal, parse_float=Decimal)

        def same(left, right):
            if type(left) is not type(right):
                return False
            if isinstance(left, list):
                return len(left) == len(right) and all(same(a, b) for a, b in zip(left, right))
            if isinstance(left, dict):
                return left.keys() == right.keys() and all(same(value, right[key]) for key, value in left.items())
            return left == right

        return same(read(actual), read(expected))
    return actual == expected


def check_database(pg, log, family, group=""):
    actual, prepared = outcomes(log, "policy" + group)
    errors = {("db/21000/1242", code) for code in ("db/22034", "db/22035", "db/2203F")}
    if family == "MySql":
        errors.update({("db/22035/3665", "db/22035"), ("db/2203F/3666", "db/2203F"), ("db/2203F/3666", "db/22034")})
    elif family == "MariaDb":
        errors.update({("db/HY000/4176", "db/22035"), ("db/HY000/4178", "db/2203F"), ("db/HY000/4178", "db/22034")})
    elif family == "Sqlite":
        errors.update(("db/sqlite/1/malformed-json", code) for code in
                      ("db/22033", "db/22034", "db/22035", "db/22039", "db/2203A", "db/2203F"))
        replay, _ = outcomes(log, "replay" + group)
        assert replay == actual, "Changing the SQLite profile changed the observable results."
        if group:
            assert actual.keys() == pg.keys() and set(actual.values()) == {"korda/KORM-DIALECT-001/document.sqlite.json-path.path"}
            return Counter({"parameter rejection": len(actual)}), [], prepared
    elif family != "PostgreSql":
        raise ValueError(family)
    if family in ("PostgreSql", "Sqlite"):
        assert not prepared
    else:
        failure = "prepare/42000/1064"
        expected_probes = {(name, "False", "value/7") for name in ("table-row", "table-column")}
        expected_probes.update((name, "True", failure) for name in ("table-row", "table-column"))
        if family == "MySql":
            expected_probes.update({("native-value-policies", "False", "value/7"),
                                    ("native-value-policies", "True", failure)})
        else:
            for parameterized in ("True", "False"):
                expected_probes.update({("native-value", parameterized, "value/7"),
                                        ("native-query", parameterized, "value/[7]"),
                                        ("native-value-policies", parameterized, failure)})
        assert prepared == expected_probes, (family, prepared)
    counts, differences = Counter(), []
    assert actual.keys() == pg.keys()
    for key, result in actual.items():
        expected = pg[key]
        if (family in ("MySql", "MariaDb") and key[1] == "ErrorOnError" and
              (key[2] == "StrictMembersAtIndex" or group and CHANGING_INPUTS[group][key[3]][1].startswith("strict ")) and
              expected in ("db/22033", "db/22039", "db/2203A") and
              result == ("db/2203F/3666" if family == "MySql" else "db/HY000/4178")):
            # PostgreSQL identifies the invalid subscript, missing array or missing member.
            # Both JSON_TABLE engines route each structural failure to their native ON ERROR arm.
            counts["error"] += 1
        elif (result, expected) in errors or equivalent_value(result, expected):
            counts["error" if result.startswith("db/") else "value"] += 1
        else:
            differences.append([*key, result, expected])
    return counts, differences, prepared


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", type=Path, help="Write standalone package-consumer sources into this directory")
    parser.add_argument("--check-logs", type=Path, help="Directory containing logs from each of the four database engines")
    parser.add_argument("--manifest", type=Path)
    parser.add_argument("--sources", type=Path, help="Original CompiledPathPolicies.cs source used by the manifest")
    parser.add_argument("--profiles", type=Path, help="Installed catalog/profiles directory")
    args = parser.parse_args()
    if args.write:
        args.write.mkdir(parents=True, exist_ok=True)
        write(args.write)
    if args.manifest:
        if not args.sources or not args.profiles:
            parser.error("--manifest requires --sources and --profiles")
        print("Compiled / templates / Off", check_manifest(args.manifest, args.sources, args.profiles))
    if args.check_logs:
        assert equivalent_value('json/{"x":[1.000, true]}', 'json/{"x":[1e0,true]}')
        assert not equivalent_value('json/[true,{"x":false}]', 'json/[1,{"x":0}]')
        assert not equivalent_value("json/9007199254740992.0", "json/9007199254740993.0")
        pg, _ = outcomes(args.check_logs / "PostgreSql.log", "reference")
        references = {group: outcomes(args.check_logs / "PostgreSql.log", "reference" + group)[0] for group in CHANGING_INPUTS}
        differences = []
        for family in ("PostgreSql", "Sqlite", "MySql", "MariaDb"):
            counts, different, prepared = check_database(pg, args.check_logs / (family + ".log"), family)
            print(family, dict(counts), "different", len(different), "prepared", sorted(prepared))
            for diff in different:
                print(family, json.dumps(diff))
            differences.extend(different)
            for group, reference in references.items():
                counts, different, _ = check_database(reference, args.check_logs / (family + ".log"), family, group)
                print(family, "changing " + group[1:], dict(counts), "different", len(different))
                for diff in different:
                    print(family, group, json.dumps(diff))
                differences.extend(different)
        if differences:
            raise SystemExit("SQL/JSON results differ from the direct PostgreSQL reference.")
    if not (args.write or args.check_logs or args.manifest):
        parser.error("choose --write, --manifest or --check-logs")
