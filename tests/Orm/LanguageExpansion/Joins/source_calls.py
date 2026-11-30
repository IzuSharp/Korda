"""Compile closed calls to every C# method bound to a Q02 source signature."""
import json
import re
from pathlib import Path
from table_alias_calls import calls as table_alias_calls

HERE = Path(__file__).resolve().parent
CATALOG = HERE.parents[3] / "src/Orm/Language/Catalog/operations/Q02.json"

def generate(path):
    data = json.loads(CATALOG.read_text())
    rows = data["Signatures"]
    assert len(rows) == 372 and all(r["CSharpMethods"] for r in rows)
    methods = {}
    for row in rows:
        src = row["Signature"]
        args = src[src.index("(") + 1:src.rindex(")")]
        for method in row["CSharpMethods"]:
            types = [p["Type"] for p in method["Parameters"]]
            if args.startswith("SQL "):
                assert "Korda.Orm.SqlFragment" in types, row["Id"]
            if args.startswith("String ") and not src.split("(")[0].endswith("returning"):
                assert "Korda.Orm.SqlProfile" in types and any(t.endswith("SqlTemplatePart[]") for t in types), row["Id"]
            if args.startswith("Name "): assert "Korda.Orm.SqlName" in types, row["Id"]
            if args.startswith("Path<"): assert "Korda.Orm.JoinPath" in types, row["Id"]
            if "$" in src:
                setter = bool(args)
                assert method["MethodName"].startswith("With" if setter else "Get"), row["Id"]
            if "Field<Boolean> condition" in src: assert any("Boolean" in t for t in types), row["Id"]
            methods[(method["DeclaringType"], method["MethodName"], tuple(types))] = method

    # Korda also exposes typed projection and template adapters for operations whose
    # Java declaration uses a single TableLike carrier. Compile their own identities.
    for op in data["Operations"]:
        if op["OperationId"] not in {"join.complete-optional", "join.project-as", "join.membership", "join.divide-by"}:
            continue
        for method in op["CSharpMethods"]:
            host, name = method["DeclaringType"], method["MethodName"]
            types = tuple(p["Type"] for p in method["Parameters"])
            if host == "Korda.Orm.JoinOperations" and name in ("LeftAntiJoin", "LeftSemiJoin") or (
                host in ("Korda.Orm.JoinOnStep`1", "Korda.Orm.JoinedTable", "Korda.Orm.DivideByCondition")
                and name in ("Complete", "As", "Returning")):
                methods[host, name, types] = method

    setup = """using Korda.Orm;
internal static class JoinSourceCalls
{
    internal static void Verify()
    {
        var a = Table.Define(Sql.Name("call_a"));
        var b = Table.Define(Sql.Name("call_b"));
        var x = a.Column("id", SqlTypes.Int32);
        var y = b.Column("id", SqlTypes.Int32);
        var start = Sql.Select(x).From(a);
        var group = a.Join(b).On(x.Eq(y));
        var qualified = start.Join(b).On(x.Eq(y));
        var key = Sql.ForeignKey(y).References(a, x);
        var path = new JoinPath(b, key);
        var profile = new Fixture(DatabaseFamily.PostgreSql).Profile;
        var cond = Sql.True();
        var truth = Sql.Literal(true, SqlTypes.Boolean);
        var predicate = Sql.Fragment(profile, "TRUE");
        var relation = Sql.Fragment(profile, "call_b");
        var shape = Sql.Project<int>(y).Shape;
        var pair = Sql.JoinColumns(x, y);
        JoinColumnPair[] pairs = [pair];
        var stage = start.Join(path, JoinKind.Inner);
        var division = a.DivideBy(b);
        var match = division.On(x.Eq(y));
        var inverse = key.Inverse();
"""
    calls = []
    for (host, name, _), m in sorted(methods.items()):
        host = host.split(".")[-1]
        on = host in ("JoinOnStep`1", "DivideByOnStep", "DivideByCondition", "InverseForeignKey")
        receiver = {"JoinOnStep`1": "stage", "DivideByOnStep": "division", "DivideByCondition": "match",
                    "InverseForeignKey": "inverse", "JoinedTable": "group"}.get(host, host)
        prep = []
        for i,p in enumerate(m["Parameters"]):
            kind = p["Type"].replace("Korda.Orm.", "").replace("System.Collections.Generic.", "").replace("System.", "")
            relation_text = name.endswith(("Join", "Apply")) or name == "Join"
            # AddJoin calls take a condition and never a template.
            role = p["Name"]
            if kind == "TableLike":
                expr = "a" if i == 0 and host == "JoinOperations" or name == "WithTable1" else "b"
            elif kind in ("Query`1<!!0>", "Query`1<!!1>"):
                expr = "qualified" if host == "JoinOperations" and i == 0 and name.startswith(("And", "Or")) else "start"
            elif kind == "Projection`1<!!0>": expr = 'Sql.Project<int>(x.As("id"))'
            elif kind == "JoinedTable":
                expr = "a.FullJoin(b).On(cond)" if "PartitionBy" in name else "group"
            elif kind == "SqlFragment": expr = "relation" if relation_text else "predicate"
            elif kind == "String":
                expr = '"local_result"' if role == "alias" else '"call_b"' if relation_text else '"TRUE"'
            elif kind == "JoinKind":
                expr = "JoinKind.NaturalInner" if name == "NaturalJoin" else "JoinKind.Inner"
            elif kind in ("IField[]", "IEnumerable`1<IField>"):
                column = "y" if "Key" in name or "PartitionBy2" in name else "x"
                expr = f"new IField[] {{ {column} }}"
            else:
                expr = {"Condition":"cond", "Condition[]":"new Condition[] {cond}", "Field`1<Boolean>":"truth",
                        "Field`1<Nullable`1<Boolean>>":"truth.Nullable()", "JoinColumnPair[]":"pairs",
                        "IEnumerable`1<JoinColumnPair>":"(IEnumerable<JoinColumnPair>)pairs",
                        "JoinPath":"path", "Table":"b", "ResultShape":"shape", "SqlConstraint":"key",
                        "SqlConstraint[]":"Array.Empty<SqlConstraint>()", "SqlName":'Sql.Name("call_b")',
                        "SqlProfile":"profile", "SqlTemplatePart[]":"Array.Empty<SqlTemplatePart>()",
                        "String[]":'new string[] {"idx"}', "Boolean":"true", "Nullable`1<JoinHint>":"(JoinHint?)null"}[kind]
            # A collection overload must retain its parameter type at overload resolution.
            if kind == "IEnumerable`1<IField>": expr = "(IEnumerable<IField>)" + expr
            prep.append(expr)
        generic = "<int>" if m["GenericArity"] == 1 else ""
        calls.append(f"        _ = {receiver}.{name}{generic}({', '.join(prep)});")
    table_calls, table_count = table_alias_calls()
    calls.extend(table_calls)
    path.write_text(setup + "\n".join(calls) + "\n    }\n}\n")
    return len(methods) + table_count

if __name__ == "__main__":
    import sys
    print(generate(Path(sys.argv[1])), "distinct source-bound C# methods")
