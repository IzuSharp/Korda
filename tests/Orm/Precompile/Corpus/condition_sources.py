"""Test three-valued and structural SQL conditions at every pinned A04 declaration."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

FAMILIES = ("PostgreSql","Sqlite","MySql","MariaDb")


def projected(expression, expected, declarations="", scenario="Scalar"):
    return (f"{{ {declarations} var got=Sql.Select({expression}).Single(session); return got == {expected} ? 1 : 0; }}",scenario)


def condition(expr, expected, declarations="", scenario="Scalar"):
    return projected("Sql.Field("+expr+")",expected,declarations,scenario)


def predicate_input(kind, state):
    if kind == "Korda.Orm.Condition":
        return {"true":"Sql.True()", "false":"Sql.False()", "null":"Sql.Unknown()"}[state]
    if "Nullable" in kind: return f"Sql.Literal((bool?){state})"
    return "Sql.Literal("+state+")"


def binary(name, kind):
    base = name.removesuffix("Not")
    negated = name.endswith("Not")
    rows=[]
    for left in (False,True):
        for right in (False,True,None):
            if right is None and kind.endswith("<System.Boolean>"):continue
            l="Sql.True()" if left else "Sql.False()"
            r=predicate_input(kind,"null" if right is None else str(right).lower())
            b=not right if negated and right is not None else right
            if base=="And": outcome=b if left else False
            elif base=="Or":outcome=True if left else b
            else:outcome=None if b is None else left!=b
            rows.append(condition(f"ConditionOperations.{name}({l},{r})", "null" if outcome is None else str(outcome).lower()))
    return rows


def declare_fragment(sig,name,kind):
    rows=[]
    for family in FAMILIES:
        factory=family+"Profile.Create("+("0" if family in ("MariaDb","MySql") else "")+")"
        tag="Fragment"+family
        if "QueryPart" in sig:
            parts=',"{1} > {0} AND {1} > 0",SqlTemplatePart.From(Sql.Literal(3)),SqlTemplatePart.From(Sql.Literal(7))'
        elif "Object..." in sig or kind=="Korda.Orm.SqlFragment":
            parts=',"{1} > {0} AND {1} > 0",SqlTemplatePart.From(Sql.Value(3)),SqlTemplatePart.From(Sql.Value(7))'
        else:
            parts=',"7 > 3"'
        node=factory+parts
        if kind=="Korda.Orm.SqlFragment":node="Sql.Fragment("+node+")"
        left="Sql.True()" if name=="And" else "Sql.False()"
        rows.append(condition(f"{left}.{name}({node})","true",scenario=tag))
    return rows


def public(row,binding):
    owner=binding["DeclaringType"].split(".")[-1];name=binding["MethodName"];args=[p["Type"] for p in binding["Parameters"]];sig=row["Signature"]
    if name in ("IsFalse","IsTrue"):
        values=[("true",name=="IsTrue"),("false",name=="IsFalse")]
        samples = [(v,str(ok).lower()) for v,ok in values]
        samples += [("(bool?)null","null"), ("(short?)null","null"), ("1",str(name=="IsTrue").lower()),
                    ("0L",str(name=="IsFalse").lower()), ('"yes"',str(name=="IsTrue").lower()),
                    ('"OFF"',str(name=="IsFalse").lower()), ('"no match"',"false")]
        return [condition(f"Sql.Literal({v}).{name}()",expected) for v,expected in samples]
    if name=="Identity":
        return [condition(f"ConditionOperator.{op}.Identity()",str(op=="And").lower()) for op in ("And","Or","Xor")]
    if name in ("ToSql","ToKeyword"):
        return [projected("Sql.Literal(ConditionOperator."+op+"."+name+"()"+(".Text" if name=="ToKeyword" else "")+",SqlTypes.Text)",json.dumps(op.lower())) for op in ("And","Or","Xor")]
    if name in ("True","False","Unknown","NoCondition"):
        cases=[condition("Sql."+name+"()",{"True":"true","False":"false","Unknown":"null","NoCondition":"null"}[name])]
        if name=="NoCondition":
            cases.append(("{ var got=Sql.Select(Sql.One()).Where(Sql.NoCondition()).Single(session); return got == 1 ? 1 : 0; }","Scalar"))
        return cases
    if name in ("GetCondition","WithCondition"):
        inp="Sql.Field(Sql.Unknown())"
        return [condition(inp+".GetCondition()","null")] if name=="GetCondition" else [projected(inp+".WithCondition(Sql.True())","true")]
    if name in ("GetBooleanField","GetNotField"):
        inp="Sql.Condition(Sql.Literal((bool?)null))"+(".Not()" if name=="GetNotField" else "")
        return [projected(inp+"."+name+"().AsField(SqlTypes.NullableBoolean)","null")]
    if name in ("WithBooleanField","WithNotField"):
        inp="Sql.Condition(Sql.Literal(true))"+(".Not()" if name=="WithNotField" else "")
        nullable="Nullable" in args[-1]
        val="(bool?)null" if nullable else "false"
        expected="null" if nullable else "true" if name=="WithNotField" else "false"
        return [condition(f"{inp}.{name}(Sql.Literal({val}))",expected)]
    if name in ("GetNotCondition","WithNotCondition"):
        inp="Sql.Condition(Sql.Literal(true)).Not()"
        return [condition(inp+".GetNotCondition()","true") if name=="GetNotCondition" else condition(inp+".WithNotCondition(Sql.Unknown())","null")]
    if name=="AddConditions":
        data="new Condition[] { Sql.False(),Sql.True() }"
        if "IEnumerable" in args[-1]:data="(System.Collections.Generic.IEnumerable<Condition>)"+data
        op="ConditionOperator.Or," if len(args)==3 else ""
        if "Condition condition)" in sig:data="Sql.True()"
        output="true" if op or data=="Sql.True()" else "false"
        left = "Sql.False()" if op else "Sql.True()"
        cases = [condition(left+".AddConditions("+op+data+")",output)]
        if "Condition condition)" not in sig:
            empty = "new Condition[] { }"
            if "IEnumerable" in args[-1]:
                empty = "(System.Collections.Generic.IEnumerable<Condition>)" + empty
            cases.append(condition("Sql.Unknown().AddConditions("+op+empty+")","null"))
        return cases
    if name in ("And","Or","Xor") and (args[-1] in ("Korda.Orm.SqlFragment","Korda.Orm.SqlTemplatePart[]")):
        return declare_fragment(sig,name,args[1])
    if owner=="ConditionOperations" and len(args)==2:
        if "Query" in args[1]:
            base=name.split("NotExists")[0].split("Exists")[0]
            lhs="Sql.True()" if base=="And" else "Sql.False()"
            return [condition(f"{lhs}.{name}(Sql.Select(Sql.One()).Where(Sql.{test}()))",str(hit!=("NotExists" in name)).lower())
                    for test,hit in (("True",True),("False",False))]
        return binary(name,args[1])
    if name=="Not":
        if owner=="Sql":
            values=("true","false","null") if "Nullable" in args[0] else ("true","false")
            return [projected(f"Sql.Not({predicate_input(args[0],v)})",{"true":"false","false":"true","null":"null"}[v]) for v in values]
        return [condition("Sql.Unknown().Not()","null"),condition("Sql.False().Not()","true")]
    if name=="Condition" and args[0]=="Korda.Orm.DynamicRecord":
        pre="var row=__RECORD_INPUT__.Row!;"
        return [condition(f"Sql.Condition(row,Sql.Literal({number}))",str(number==3).lower(),pre) for number in (3,7)]
    if name=="Condition" and "KeyValuePair" in args[0]:
        pre="new System.Collections.Generic.KeyValuePair<Field<int>,int>[]"
        return [condition("Sql.Condition("+pre+" { new(Sql.One(),1), new(Sql.Two(),"+str(n)+") })",str(n==2).lower()) for n in (2,7)]
    if name=="Condition" and args[0]!="Korda.Orm.ConditionOperator":
        values=("true","false","null") if "Nullable" in args[0] else ("true","false")
        return [condition("Sql.Condition("+(("(bool?)"+v) if not args[0].startswith("Korda.Orm.Field") else predicate_input(args[0],v))+")",v) for v in values]
    if name in ("And","Or","Xor","Condition"):
        ops=("And","Or","Xor") if name=="Condition" else (name,)
        rows=[]
        for op in ops:
            prefix = "ConditionOperator."+op+"," if name=="Condition" else ""
            if "Condition left, Condition right" in sig:
                for left, right, expected in (("Sql.True()","Sql.False()",str(op!="And").lower()),
                                              ("Sql.NoCondition()","Sql.Unknown()","null")):
                    rows.append(condition("Sql."+name+"("+prefix+left+","+right+")",expected))
                continue
            for operands, expected in (([],str(op=="And").lower()),
                    (["Sql.NoCondition()","Sql.True()","Sql.False()"],str(op!="And").lower()),
                    (["Sql.NoCondition()","Sql.NoCondition()"],"null")):
                array = "new Condition[] { " + ", ".join(operands) + " }"
                if "IEnumerable" in args[-1]:
                    array = "(System.Collections.Generic.IEnumerable<Condition>)"+array
                rows.append(condition("Sql."+name+"("+prefix+array+")",expected))
        return rows
    raise ValueError((owner,name,args))


def write(directory, only=None, *, profiles=FAMILIES):
    directory.mkdir(parents=True,exist_ok=True)
    path=Path(__file__).resolve().parents[4]/"src/Orm/Language/Catalog/operations/A04.json"
    manifest=[]
    groups=defaultdict(list)
    for row in json.loads(path.read_bytes())["Signatures"]:
        if row["Disposition"] in ("non-language","source-unavailable","unsupported-mode") or only is not None and row["Id"] not in only:continue
        for ordinal,binding in enumerate(row["CSharpMethods"]):
            for index,(source,scenario) in enumerate(public(row,binding)):
                if scenario.startswith("Fragment") and scenario.removeprefix("Fragment") not in profiles:
                    continue
                owner=row["DeclaringType"].split(".")[-1]
                method="Verify"+owner+row["Id"].rsplit(".",1)[-1]+f"m{ordinal}c{index}"
                group=f"ConditionSource{len(manifest)//23:02}"
                groups[group].append((method,source,1,False))
                manifest.append(dict(group=group,method=method,source=row["Id"],symbol=documentation_id(binding),scenario=scenario))
    write_groups(directory,groups,"Execute the ordinary three-valued condition and its original source inputs.")
    for group in groups:
        path=directory/(group+".cs")
        source=path.read_text()
        if "__RECORD_INPUT__" in source:
            source=source.replace("__RECORD_INPUT__",group+"Input")
            path.write_text(source+"internal static class "+group+"Input { internal static DynamicRecord? Row { get; set; } }\n")
    (directory/"condition-sources.json").write_text(json.dumps(manifest,indent=2)+"\n")


if __name__=="__main__":
    write(Path(sys.argv[1]))
