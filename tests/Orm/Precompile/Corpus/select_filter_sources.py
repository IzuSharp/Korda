"""Bind and execute each jOOQ WHERE, HAVING and QUALIFY declaration on its original receiver."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from qualified_join_sources import PROFILES
from scalar_operators import documentation_id


CLAUSES = {"select.where": "Where", "select.having": "Having", "query.qualify": "Qualify"}
ID = 'table.Column("id", SqlTypes.Int32)'
MATCH = ID + ".Le(Sql.Two())"


def inputs(row, method, profile):
    parameters = method["Parameters"][1:]
    last = parameters[-1]["Type"]
    explicit_or = any(p["Type"] == "Korda.Orm.ConditionOperator" for p in parameters)
    prefix = "ConditionOperator.Or, " if explicit_or else ""
    if last == "Korda.Orm.Condition":
        return prefix + MATCH, "AtMostTwo", False
    if last == "Korda.Orm.Condition[]" or last.startswith("System.Collections.Generic.IEnumerable"):
        tail = "Sql.False()" if explicit_or else "Sql.True()"
        array = "new Condition[] { " + MATCH + ", " + tail + " }"
        cast = "(System.Collections.Generic.IEnumerable<Condition>)" if last.startswith("System.Collections") else ""
        return prefix + cast + array, "AtMostTwo", False
    if last.startswith("Korda.Orm.Field"):
        return ("Sql.Literal((bool?)null)", "Null", False) if "Nullable" in last else ("Sql.Literal(false)", "False", False)
    if last == "Korda.Orm.TableLike":
        return 'Table.Define(Sql.Name("filter_witness"))', "Exists", False
    if last == "Korda.Orm.IField[]":
        return profile + ', "{0} < 2", Sql.Value(gate), new IField[] { }', "Gate", True
    has_part = "QueryPart..." in row["Signature"] or last == "Korda.Orm.SqlFragment"
    text = '"{0} < 2"' if has_part else '"1 > 2"'
    parts = 'new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }' if has_part else 'new SqlTemplatePart[] { }'
    if last == "Korda.Orm.SqlFragment":
        return f"Sql.Fragment({profile}, {text}, {parts})", "True", True
    assert last == "Korda.Orm.SqlTemplatePart[]", (row["Id"], last)
    return f"{profile}, {text}, {parts}", "True" if has_part else "False", True


def write(directory, family):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q01.json").read_bytes())
    groups = defaultdict(list)
    cases = []
    for row in catalog["Signatures"]:
        clause = CLAUSES.get(row["OperationId"])
        if clause is None:
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            name = method["MethodName"]
            owner = method["DeclaringType"].split(".")[-1]
            call, rule, raw = inputs(row, method, PROFILES[family])
            combine = "Or" if name.startswith("Or") or "ConditionOperator.Or" in call else "And" if name.startswith(("And", "Add")) else "Set"
            query = f"Sql.Select({ID}).From(table)"
            if clause == "Having":
                query += f".GroupBy(new IGroupField[] {{ {ID} }})"
            if combine != "Set":
                seed = ID + (".Eq(Sql.One())" if combine == "Or" else ".Ge(Sql.Two())")
                query += f".{clause}({seed})"
            stable = "Filter" + sha256(row["Id"].encode()).hexdigest()[:24] + "_" + str(index)
            body = ('{ var table = Table.Define(Sql.Name("filter_rows")); '
                    f'return {owner}.{name}({query}, {call}).ToList(session); }}')
            group = "Filter" + clause + combine
            groups[group].append((stable, body))
            negate = "Not" in name
            cases.append(dict(group=group, source=row["Id"], symbol=documentation_id(method), method=stable,
                              clause=clause, combine=combine, rule=rule, negate=negate, raw=raw))
    assert len(cases) == 119 and len({r["source"] for r in cases}) == 104
    directory.mkdir(exist_ok=True, parents=True)
    for group, entries in groups.items():
        methods = "\n".join(f"    internal static List<int> {name}(OrmSession session, int gate) {body}" for name, body in entries)
        calls = "\n".join(f'        check("{r["method"]}", "{r["clause"]}", "{r["combine"]}", "{r["rule"]}", '
                          f'{str(r["negate"]).lower()}, {str(r["raw"]).lower()}, {group}.{r["method"]}, Ordinary{group}.{r["method"]});'
                          for r in cases if r["group"] == group)
        signature = "string,string,string,string,bool,bool,System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>"
        text = ("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group}\n{{\n{methods}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary filter and its physical input rows.")]\n'
                f"internal static class Ordinary{group}\n{{\n{methods}\n}}\ninternal static class {group}Controls\n{{\n"
                f"    internal static void Run(System.Action<{signature}> check)\n    {{\n{calls}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(text)
    (directory / "select-filters.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
