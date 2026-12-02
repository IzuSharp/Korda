"""Verify WITH clause inspection and its six explicitly typed SELECT FROM declarations."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from qualified_join_sources import PROFILES
from scalar_operators import documentation_id


def query(row, method, family):
    prefix = 'Sql.With("source_scope", "marker").As(Sql.Select(Sql.Literal(73)))'
    op = row["OperationId"]
    if op == "cte.select-from":
        params = [p["Name"] for p in method["Parameters"]]
        output = 'Sql.Select(Sql.Literal(-11).As("chosen")).Projection'
        profile = PROFILES[family]
        if params[0] == "table":
            table = 'var t = Table.Define(Sql.Name("cte_physical"));'
            q = f'{prefix}.SelectFrom(t, new IField[] {{ t.Column("chosen", SqlTypes.Int32) }})'
            return table, q, "31", False
        if params[0] == "name":
            q = f'{prefix}.SelectFrom(Sql.Name("source_scope"), Sql.Select(Sql.Literal(-7).As("marker")).Projection)'
            return "", q, "73", False
        plain = row["Signature"].endswith("(String sql)")
        delta = "42" if plain else "{0}"
        sql = f'"(SELECT chosen FROM cte_physical WHERE chosen + {delta} = (SELECT marker FROM source_scope))"'
        parts = 'new SqlTemplatePart[] { }' if plain else 'new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(42)) }'
        if params[0] == "fragment":
            args = f'Sql.Fragment({profile}, {sql}, {parts}), "derived", {output}'
        else:
            tail = 'Sql.Literal(42), new IField[] { }' if "firstBinding" in params else parts
            args = f'{profile}, {sql}, "derived", {output}, {tail}'
        return "", f'{prefix}.SelectFrom({args})', "31", True
    decl = 'Sql.Name("inspection").Fields("left_field","right_field").AsMaterialized(Sql.Select(Sql.Literal(23),Sql.Literal(37)))'
    if op == "cte.model-body":
        return "", prefix + ".Definition.GetQuery().Select!", "73", False
    expressions = {
        "cte.model-columns": (decl + ".GetDerivedColumnList().GetColumnNames()[1].Last(), SqlTypes.Text", '"right_field"'),
        "cte.model-materialization": ("(int)" + decl + ".GetMaterialized()", "(int)CteMaterialization.Materialized"),
        "cte.model-names": ('Sql.Name("inspection").Fields(new string[] { "first","second","third" }).GetColumnNames()[2].Last(), SqlTypes.Text', '"third"'),
        "cte.model-name": ('Sql.Name("inspection").Fields(new string[] { "v" }).GetTableName().Last(), SqlTypes.Text', '"inspection"'),
        "cte.model-definitions": (prefix + '.With("second","n").As(Sql.Select(Sql.Literal(91))).GetCommonTableExpressions().Length', "2"),
        "cte.model-recursive": (prefix + ".GetRecursive()", "false"),
        "cte.change-recursive": (prefix + ".WithRecursive(true).GetRecursive()", "true"),
    }
    if op not in expressions:
        return None
    expression, expected = expressions[op]
    return "", f"Sql.Select(Sql.Literal({expression}))", expected, False


def write(directory, family):
    root = Path(__file__).resolve().parents[4]
    signatures = json.loads((root / "src/Orm/Language/Catalog/operations/Q05.json").read_bytes())["Signatures"]
    groups, rows = defaultdict(list), []
    for row in signatures:
        if row["OperationId"] not in {"cte.select-from", "cte.model-body", "cte.model-columns", "cte.model-materialization",
                                      "cte.model-names", "cte.model-name", "cte.model-definitions", "cte.model-recursive", "cte.change-recursive"}:
            continue
        method, = row["CSharpMethods"]
        setup, command, expected, raw = query(row, method, family)
        name = "Query" + sha256(row["Id"].encode()).hexdigest()[:24]
        group = "WithSources" if row["OperationId"] == "cte.select-from" else "WithInspection"
        read = ".Single(session)"
        if row["OperationId"] == "cte.select-from" and method["Parameters"][0]["Name"] == "table":
            read += ".Get(0, SqlTypes.Int32)"
        groups[group].append((name, f"{{ {setup} return {command}{read}; }}", expected, raw))
        rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method), operation=row["OperationId"]))
    assert len(rows) == len({r["source"] for r in rows}) == 14
    directory.mkdir(parents=True, exist_ok=True)
    for group, items in groups.items():
        defs = "\n".join(f"    internal static object {name}(OrmSession session) {body}" for name, body, _, _ in items)
        checks = "\n".join(f'        check("{name}", {expected}, {str(raw).lower()}, {group}.{name}, Ordinary{group}.{name});'
                           for name, _, expected, raw in items)
        source = (f"using System;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                  f"internal static class {group}\n{{\n{defs}\n}}\n"
                  '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check WITH model metadata and actual source rows.")]\n'
                  f"internal static class Ordinary{group}\n{{\n{defs}\n}}\n"
                  f"internal static class {group}Controls\n{{\n"
                  "    internal static void Run(Action<string,object,bool,Func<OrmSession,object>,Func<OrmSession,object>> check)\n"
                  f"    {{\n{checks}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(source)
    (directory / "with-query-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
