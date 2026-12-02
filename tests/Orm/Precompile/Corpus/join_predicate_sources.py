"""Generate predicate and USING calls for each pinned query/table JOIN overload."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from qualified_join_sources import PROFILES, declaration as qualified_join
from scalar_operators import documentation_id

APPLIED = {"join.cross-apply": "CrossApply", "join.outer-apply": "OuterApply",
           "join.stage.left-semi": "Semi", "join.stage.left-anti": "Anti"}
OPS = {"join.on", "join.extend-predicate", "join.using", "join.append"}
LEFT_ID = 'left.Column("id", SqlTypes.Int32)'
RIGHT_ID = 'right.Column("id", SqlTypes.Int32)'
EQUAL = LEFT_ID + ".Eq(" + RIGHT_ID + ")"
MATCH_TWO = RIGHT_ID + ".Eq(Sql.Two())"


def predicate(row, method, profile):
    signature = row["Signature"]
    parameter = method["Parameters"][-1]["Type"]
    if "TableLike<?>" in signature:
        witness = 'Table.Define(Sql.Name("join_witness"))'
        return (f"Sql.Select(Sql.One()).From({witness})" if "Query`" in parameter else witness), "Exists", False
    if parameter == "Korda.Orm.Condition[]":
        return "new Condition[] { Sql.True(), " + MATCH_TWO + " }", "Two", False
    if parameter == "Korda.Orm.Condition":
        return MATCH_TWO, "Two", False
    if parameter.startswith("Korda.Orm.Field`"):
        return ("Sql.Literal((bool?)null)", "Null", False) if "Nullable" in parameter else ("Sql.Literal(false)", "False", False)
    has_input = "Object..." in signature
    uses_parts = "QueryPart..." in signature or parameter == "Korda.Orm.SqlFragment"
    if has_input or uses_parts:
        part = "Sql.Value(gate)" if has_input else "Sql.Literal(2)"
        pattern = '"right_rows.id > {0}"'
        children = f"new SqlTemplatePart[] {{ SqlTemplatePart.From({part}) }}"
    else:
        pattern = '"right_rows.id > 1"'
        children = "new SqlTemplatePart[] { }"
    if parameter == "Korda.Orm.SqlFragment":
        args = f"Sql.Fragment({profile}, {pattern}, {children})"
    elif parameter == "Korda.Orm.SqlTemplatePart[]":
        args = f"{profile}, {pattern}, {children}"
    else:
        raise ValueError((row["Id"], parameter))
    return args, "Gate" if has_input else "OverTwo" if uses_parts else "OverOne", True


def declaration(row, method, profile):
    op = row["OperationId"]
    query = not row["DeclaringType"].startswith("org.jooq.Table")
    receiver = "Sql.Select(Sql.One()).From(left)" if query else "left"
    stage = f"JoinOperations.InnerJoin({receiver}, right)"
    name = method["MethodName"]
    combine = "On"
    raw = False
    if op == "join.using":
        pairs = f"new JoinColumnPair[] {{ Sql.JoinColumns({LEFT_ID}, {RIGHT_ID}) }}"
        params = method["Parameters"]
        if "IEnumerable" in params[-1]["Type"]:
            pairs = "(System.Collections.Generic.IEnumerable<JoinColumnPair>)" + pairs
        if name == "AddJoinUsing":
            args = [receiver, "right"]
            args.extend({"type":"JoinKind.Inner", "kind":"JoinKind.Inner", "hint":"(JoinHint?)null"}[p["Name"]]
                        for p in params[2:-1])
            expr = f"JoinOperations.{name}({', '.join([*args, pairs])})"
        else:
            expr = f"{stage}.{name}({pairs})"
        rule = "Equal"
    elif op == "join.append":
        args = [receiver, "right"]
        for param in method["Parameters"][2:-1]:
            args.append("(JoinHint?)null" if "JoinHint" in param["Type"] else "JoinKind.Inner")
        args.append("new Condition[] { " + EQUAL + ", Sql.True() }" if "Condition..." in row["Signature"] else EQUAL)
        expr = f"JoinOperations.{name}({', '.join(args)})"
        rule = "Equal"
    else:
        args,rule,raw = predicate(row,method,profile)
        if op == "join.on":
            expr = f"{stage}.{name}({args})"
        else:
            combine = name
            expr = f"JoinOperations.{name}({stage}.On({EQUAL}), {args})"
    if not query:
        expr = f"Sql.Select(Sql.One()).From({expr})"
    return expr, rule, combine, raw


def write(directory, family):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q02.json").read_bytes())
    directory.mkdir(exist_ok=True, parents=True)
    groups=defaultdict(list)
    cases=[]
    for row in catalog["Signatures"]:
        if row["OperationId"] not in OPS and row["OperationId"] not in APPLIED:
            continue
        for ordinal, method in enumerate(row["CSharpMethods"]):
            if row["OperationId"] in APPLIED:
                body, rule = qualified_join(row, method, family)
                combine = APPLIED[row["OperationId"]]
                raw = rule != "None"
            else:
                expression, rule, combine, raw = declaration(row, method, PROFILES[family])
                body = ('{ var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows")); '
                        f'return {expression}.ToList(session); }}')
            group = "Predicate" + "".join(piece.title().replace("-", "") for piece in row["OperationId"].split(".")[1:])
            name="Join"+row["Id"].rsplit(".",1)[1]+"_"+str(ordinal)
            groups[group].append((name,body,rule,combine,raw))
            cases.append(dict(group=group,method=name,source=row["Id"],symbol=documentation_id(method),
                              rule=rule,combine=combine,raw=raw,
                              noSupportedProfile=combine in {"CrossApply", "OuterApply"} and raw and family in {"MariaDb", "Sqlite"}))
    assert len(cases)==113 and len({c["source"] for c in cases})==95
    for group,entries in groups.items():
        body="\n{\n"+"\n".join(
            f"    internal static List<int> {name}(OrmSession session, int gate) {method_body}"
            for name,method_body,_,_,_ in entries)+"\n}\n"
        controls="\n".join(f'        check("{name}", "{rule}", "{combine}", {str(raw).lower()}, {group}.{name}, Ordinary{group}.{name});'
                           for name,_,rule,combine,raw in entries)
        (directory/(group+".cs")).write_text("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"+
            "internal static class "+group+body+'[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare query and table join predicates.")]\n'+
            "internal static class Ordinary"+group+body+"internal static class "+group+"Controls\n{\n"+
            "    internal static void Run(System.Action<string,string,string,bool,System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>> check)\n    {\n"+
            controls+"\n    }\n}\n")
    (directory/"join-predicates.json").write_text(json.dumps(cases,indent=2)+"\n")


if __name__=="__main__":
    write(Path(sys.argv[1]),sys.argv[2])
