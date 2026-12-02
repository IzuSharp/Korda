"""Exercise the non-filter Q01 query model and FROM source declarations."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from qualified_join_sources import PROFILES
from scalar_operators import documentation_id


OWNERS = {
    "DSLContext": {"selectFrom", "selectQuery"},
    "DSL": {"selectFrom"},
    "Select": {"$distinct", "$distinctOn", "$from", "$having", "$intoTable", "$qualify", "$select",
               "$where", "$with", "getSelect", "isNotNull", "isNull"},
    "SelectFinalStep": {"getQuery"},
    "SelectFromStep": {"from", "hint"},
    "SelectIntoStep": {"into"},
    "SelectOptionStep": {"option"},
    "SelectQuery": {"addDistinctOn", "addFrom", "addHint", "addOption", "addSelect", "setDistinct", "setInto",
                    "setWithCheckOption", "setWithReadOnly"},
    "SelectSelectStep": {"select"},
}

TABLE = 'var t = Table.Define(Sql.Name("model_rows"));'
SECOND = 'var u = Table.Define(Sql.Name("model_witness"));'
FIELD = 't.Column("k", SqlTypes.Int32)'
LABEL = 't.Column("label", SqlTypes.Text)'
OUTPUT = 'Sql.Select(Sql.Literal(-11).As("k")).Projection'
INDICES = 'new IField[] { ' + FIELD + ', ' + LABEL + ' }'
QUERY = 'Sql.Select(' + FIELD + ').From(t)'
SET = "31,31,73"


def ordered(query, cell=None):
    read = query + ".ToList(session)"
    if cell is not None:
        read += ".Select(r => " + cell + ")"
    return 'string.Join(",", ' + read + ".Order())"


def parts(kind, type_id, values):
    array = "new " + type_id + "[] { " + values + " }"
    return "(IEnumerable<" + type_id + ">)" + array if "IEnumerable" in kind else array


def expression(row, clr, family):
    op, name = row["OperationId"], clr["MethodName"]
    args = {p["Name"]: p["Type"] for p in clr["Parameters"]}
    profile = PROFILES[family]
    if op in ("select.from-table", "select.from"):
        start = op == "select.from-table"
        if "profile" in args or "fragment" in args:
            plain = "(String sql)" in row["Signature"]
            predicate = "31" if plain else "{0}"
            text = f'"(SELECT k FROM model_rows WHERE k = {predicate})"'
            fragment = 'new SqlTemplatePart[] { }' if plain else 'new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(31)) }'
            output = OUTPUT if start else OUTPUT + ".Shape"
            inputs = (f'Sql.Fragment({profile}, {text}, {fragment}), "r", {output}' if "fragment" in args else
                      f'{profile}, {text}, "r", {output}, ' +
                      ('Sql.Literal(31), new IField[] { }' if "firstBinding" in args else fragment))
            q = ("Sql.SelectFrom(" if start else "Sql.Select(Sql.Literal(7)).From(") + inputs + ")"
            return "", ordered(q), "31,31" if start else "7,7", "fragment"
        if "name" in args:
            q = ('Sql.SelectFrom(Sql.Name("model_rows"), ' + OUTPUT + ')' if start else
                 'Sql.Select(Sql.Literal(7)).From(Sql.Name("model_rows"))')
            return "", ordered(q), SET if start else "7,7,7", ""
        if start or clr["DeclaringType"].endswith("SelectQueryStart"):
            q = ("Sql.SelectFrom(" if start else "Sql.Select().From(") + (
                't, ' + INDICES if "columns" in args else 't.WithColumns(' + FIELD + ', ' + LABEL + ')') + ')'
            return TABLE, ordered(q, 'r.Get(1, SqlTypes.Text) + r.Get(0, SqlTypes.Int32)'), "a31,b31,c73", ""
        if "tables" in args:
            inputs = parts(args["tables"], "TableLike", "t,u")
            return TABLE + SECOND, ordered("Sql.Select(" + FIELD + ").From(" + inputs + ")"), "31,31,31,31,73,73", ""
        return TABLE, ordered(QUERY), SET, ""
    if op == "select.start":
        return TABLE, ordered("Sql.SelectQuery(t, " + INDICES + ")", "r.Get(0, SqlTypes.Int32)"), SET, ""
    if op == "select.start-unspecified":
        return TABLE, ordered("Sql.SelectQuery().AddSelect(new ISelectFieldOrAsterisk[] { " + FIELD + " }).From(t)",
                              "r.Get(0,SqlTypes.Int32)"), SET, ""
    if op == "select.append-from":
        value = parts(args["tables"], "TableLike", "u") if "tables" in args else "u"
        return TABLE + SECOND, ordered(QUERY + ".AddFrom(" + value + ")"), "31,31,31,31,73,73", ""
    if op == "select.from-model":
        arg = "Sql.SelectOne().From(u).GetFrom()" if "group" in args else "(IEnumerable<TableLike>)new TableLike[] { u }"
        return TABLE + SECOND, ordered("Sql.Select(Sql.Literal(7)).From(t).WithFrom(" + arg + ")"), "7,7", ""
    if op == "select.inspect-from":
        return TABLE + SECOND, "Sql.Select(Sql.Literal(Sql.SelectOne().From(t,u).GetFrom().JoinCount)).Single(session)", 1, ""
    if op in ("select.plain-distinct", "select.inspect-distinct"):
        flag = QUERY + ".Distinct().GetDistinct()" if name == "GetDistinct" else "true"
        return TABLE, ordered(QUERY + ".WithDistinct(" + flag + ")"), "31,73", ""
    if op == "query.distinct-on":
        key = parts(args.get("keys", ""), "ISelectFieldOrAsterisk", FIELD)
        if name == "GetDistinctOn":
            return TABLE, "Sql.Select(Sql.Literal(" + QUERY + ".AddDistinctOn(" + key + ").GetDistinctOn().Length)).Single(session)", 1, ""
        q = QUERY + "." + name + "(" + key + ").OrderBy(" + FIELD + ".Asc())"
        return TABLE, ordered(q), "31,73", ""
    if op.startswith("select.inspect-") and name in ("GetWhere","GetHaving","GetQualify") or op == "select.filter-model":
        clause = name.removeprefix("Get").removeprefix("With")
        query = QUERY + (".GroupBy(" + FIELD + ")" if clause == "Having" else "")
        condition = FIELD + ".Gt(Sql.Literal(40))"
        if name.startswith("Get"):
            condition = query + ".With" + clause + "(" + condition + ").Get" + clause + "()"
        return TABLE, ordered(query + ".With" + clause + "(" + condition + ")"), "73", ""
    if op == "select.append-fields":
        if clr["DeclaringType"].endswith("SelectQueryStart"):
            return TABLE, ordered("Sql.SelectQuery().AddSelect(new ISelectFieldOrAsterisk[] { " + FIELD + " }).From(t)",
                                  "r.Get(0,SqlTypes.Int32)"), SET, ""
        fields = parts(args["fields"], "ISelectFieldOrAsterisk", LABEL)
        return TABLE, ordered(QUERY + ".AddSelect(" + fields + ")", "r.Get(1,SqlTypes.Text) + r.Get(0,SqlTypes.Int32)"), "a31,b31,c73", ""
    if op == "select.replace-fields":
        q = "Sql.Select(Sql.Literal(-11)).From(t).WithSelect("
        if "fields" in args:
            return TABLE, ordered(q + parts(args["fields"], "ISelectFieldOrAsterisk", FIELD) + ")", "r.Get(0,SqlTypes.Int32)"), SET, ""
        return TABLE, ordered(q + "Sql.Select(" + FIELD + ").Projection)"), SET, ""
    if name == "GetSelectParts":
        q = "Sql.Select(t.Asterisk(" + FIELD + "," + LABEL + ")).From(t)"
        return TABLE, "Sql.Select(Sql.Literal(" + q + ".GetSelectParts().Length)).Single(session)", 1, ""
    if op == "select.read-fields":
        q = "Sql.Select(t.Asterisk(" + FIELD + "," + LABEL + ")).From(t)"
        return TABLE, "Sql.Select(Sql.Literal(" + q + ".GetSelect().Length)).Single(session)", 2, ""
    if op == "select.get":
        return TABLE, ordered(QUERY + ".GetQuery()"), SET, ""
    if op in ("select.null-test", "select.not-null-test"):
        value = "Sql.Literal((int?)null,SqlTypes.NullableInt32)" if name == "IsNull" else "Sql.Literal((int?)13,SqlTypes.NullableInt32)"
        return "", "Sql.Select(Sql.Literal(37)).Where(Sql.Select(" + value + ")." + name + "()).Single(session)", 37, ""
    if op in ("select.hint", "select.option"):
        tail = '"/*+ MODEL_PROBE */"' if name == "Hint" else '"LIMIT 1"'
        q = QUERY + ".OrderBy(" + FIELD + ".Asc())." + name + "(" + profile + "," + tail + ")"
        return TABLE, ordered(q), SET if name == "Hint" else "31", name.lower()
    if op in ("select.with-model", "select.inspect-with"):
        clause = 'Sql.With("model_cte","k").As(Sql.Select(Sql.Literal(53)))'
        if name == "GetWith":
            clause = clause + ".SelectOne().GetWith()"
        q = 'Sql.SelectFrom(Sql.Name("model_cte"), ' + OUTPUT + ').WithClause(' + clause + ')'
        return "", ordered(q), "53", ""
    if op == "select.inspect-destination":
        q = 'Sql.Select(Sql.Literal(7)).From(Sql.SelectOne().Into(t).GetIntoTable())'
        return TABLE, ordered(q), "7,7,7", ""
    if op == "select.into":
        if name == "WithoutIntoTable":
            return TABLE, ordered(QUERY + ".Into(t).WithoutIntoTable()"), SET, ""
        dest = 'Table.Define(Sql.Name("model_dest"))'
        q = QUERY + (".Into(Table.Define(Sql.Name(\"model_unused\"))).WithIntoTable(" if name == "WithIntoTable" else ".Into(")
        return TABLE, q + dest + ").ToCommand().Execute(session)", 135, "create"
    if op in ("view.read-only","view.check-option"):
        q = 'Sql.CreateView("model_view").As(' + QUERY + '.Where(' + FIELD + '.Gt(Sql.Literal(0))).' + name + '()).ToCommand().Execute(session)'
        return TABLE, q, 135, "read-only" if name == "WithReadOnly" else "check-option"
    raise ValueError((row["Id"], clr))


def write(directory, family):
    source = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/Q01.json"
    records = []
    for row in json.loads(source.read_bytes())["Signatures"]:
        owner = row["DeclaringType"].split(".")[-1]
        name = row["Id"].split(".")[-2]
        if name not in OWNERS.get(owner, set()):
            continue
        for i, clr in enumerate(row["CSharpMethods"]):
            setup, command, expected, policy = expression(row, clr, family)
            key = "SelectModel" + sha256(row["Id"].encode()).hexdigest()[:16] + "_" + str(i)
            records.append((key, setup, command, expected, policy, row["Id"], documentation_id(clr), row["OperationId"]))
            if clr["MethodName"] == "GetSelectParts":
                implicit = "Sql.SelectFrom(t.WithColumns(" + FIELD + "," + LABEL + "))"
                explicit = "Sql.Select(t.Asterisk(" + FIELD + "," + LABEL + ")).From(t)"
                extra = "new ISelectFieldOrAsterisk[] { Sql.Literal(37).As(\"added\") }"
                for suffix, scope, expected in (
                    ("Implicit", "Sql.Select(Sql.Literal(" + implicit + ".GetSelectParts().Length)).Single(session)", 0),
                    ("AppendEmpty", ordered(implicit + ".AddSelect(new ISelectFieldOrAsterisk[] { })", "r.Get(1,SqlTypes.Text)"), "a,b,c"),
                    ("AppendImplicit", ordered(implicit + ".AddSelect(" + extra + ")", "r.Get(0,SqlTypes.Int32)"), "37,37,37"),
                    ("AppendExplicit", ordered(explicit + ".AddSelect(" + extra + ")", 'r.Get(1,SqlTypes.Text) + r.Get(2,SqlTypes.Int32)'), "a37,b37,c37"),
                ):
                    op = "select.append-fields" if suffix.startswith("Append") else row["OperationId"]
                    records.append((key + suffix, TABLE, scope, expected, "", row["Id"], documentation_id(clr), op))
    assert len({r[5] for r in records}) == 62
    groups = defaultdict(list)
    for r in records:
        groups["SelectModelFixed" if r[4] in ("hint","option","fragment") else "SelectModelCommon"].append(r)
    directory.mkdir(parents=True, exist_ok=True)
    manifest = []
    for group, cases in groups.items():
        bodies = "\n".join(f"    internal static object {k}(OrmSession session) {{ {s} return {q}; }}" for k,s,q,*_ in cases)
        checks = "\n".join(f"        check({json.dumps(k)}, {json.dumps(w)}, {json.dumps(p)}, {group}.{k}, Ordinary{group}.{k});"
                           for k,s,q,w,p,*_ in cases)
        (directory / (group+".cs")).write_text("using System; using System.Collections.Generic; using System.Linq; using Korda.Orm; using Korda.Orm.Execution;\n"
            f"internal static class {group}\n{{\n{bodies}\n}}\n"
            '[SqlPrecompile(SqlPrecompilePolicy.Off,Reason="Compare the SELECT source with the ordinary immutable query model.")]\n'
            f"internal static class Ordinary{group}\n{{\n{bodies}\n}}\ninternal static class {group}Controls\n{{\n"
            f"    internal static void Run(Action<string,object,string,Func<OrmSession,object>,Func<OrmSession,object>> check)\n    {{\n{checks}\n    }}\n}}\n")
        manifest.extend(dict(group=group,method=k,source=src,symbol=sym,operation=op,policy=p) for k,s,q,w,p,src,sym,op in cases)
    (directory / "select-model-sources.json").write_text(json.dumps(manifest, indent=2) + "\n")
    return manifest


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
