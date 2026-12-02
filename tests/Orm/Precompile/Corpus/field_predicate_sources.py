"""Create executable cases for individual Field, Comparator and predicate-model declarations."""
from collections import defaultdict
import operator
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
OPERATORS = {
    "Eq": operator.eq, "IsNotDistinctFrom": operator.eq, "Ne": operator.ne, "IsDistinctFrom": operator.ne,
    "Le": operator.le, "Ge": operator.ge, "Lt": operator.lt, "Gt": operator.gt,
    "Compare": operator.ge, "CompareWith": operator.ge,
}


def field(n):
    return f"Sql.Literal({n})"


def query(n):
    return f"Sql.Select({field(n)})"


def checked(name, method):
    """Return setup, condition, true-row cardinality, and the provider-bound array flag."""
    target = method["MethodName"]
    owner = method["DeclaringType"].split(".")[-1]
    types = [p["Type"] for p in method["Parameters"]]
    selector = types[-1] if types else ""
    java = name["DeclaringType"].split(".")[-1]
    if owner == "OperatorMetadata":
        expressions = {
            "Inverse": ('SqlComparator.Greater.Inverse().ToSql()', '"<="'),
            "Mirror": ('SqlComparator.Greater.Mirror() is not null', 'true'),
            "SupportsNulls": ('SqlComparator.IsNotDistinctFrom.SupportsNulls()', 'true'),
            "SupportsQuantifier": ('SqlComparator.NotIn.SupportsQuantifier()', 'false'),
            "SupportsSubselect": ('SqlComparator.NotIn.SupportsSubselect()', 'true'),
            "ToKeyword": ('SqlComparator.IsNotDistinctFrom.ToKeyword().Text', '"is not distinct from"'),
            "ToSql": ('SqlComparator.NotEqual.ToSql()', '"<>"'),
        }
        value, expected = expressions[target]
        yield [], f"Sql.Literal({value}).Eq(Sql.Literal({expected}))", 1, False
        return
    if target == "And" or "Between" in target:
        for a in (4,9):
            rhs = lambda n: field(n) if "Field" in selector else str(n)
            if target == "And":
                call = f"{field(a)}.Between(Sql.Literal(2)).And({rhs(7)})"
            elif len(types)==2:
                call = f"{field(a)}.{target}({rhs(2)}).And({field(7)})"
            else:
                call = f"{field(a)}.{target}({rhs(2)}, {rhs(7)})"
            yield [],call,int((2<=a<=7) != target.startswith("Not")),False
        return
    if target in OPERATORS:
        for a,b in ((4,4),(2,7),(7,2)):
            array = "QuantifiedArray" in selector
            if array: rhs=f"Sql.Any(SqlTypes.Int32, {field(b)})"
            elif "QuantifiedQuery" in selector: rhs=f"Sql.Any({query(b)})"
            elif "Query" in selector: rhs=query(b)
            elif "Field" in selector: rhs=field(b)
            elif selector=="!!0":rhs=str(b)
            else:raise ValueError((target,types))
            token={"Compare":"ComparisonKind.Ge, ","CompareWith":"SqlComparator.GreaterOrEqual, "}.get(target,"")
            yield [], f"{field(a)}.{target}({token}{rhs})",int(OPERATORS[target](a,b)),array
        return
    if target in ("In","NotIn"):
        for a in (4,7):
            setup=[]
            if "DynamicRecord" in selector:
                setup=['var t = Table.Define(Sql.Name("record_bounds"));', 'var col = t.Column("n", SqlTypes.Int32);',
                       'var r = Sql.SelectDynamic(col).From(t).Where(col.Eq(4)).First(s);']
                arg="(System.Collections.Generic.IEnumerable<DynamicRecord>) new[] {r,r}"
            elif "IEnumerable" in selector:arg="(System.Collections.Generic.IEnumerable<int>)new int[]{4,4}"
            elif "Query" in selector:arg=query(4)
            else:arg='new Field<int>[] {Sql.Literal(4), Sql.Literal(4)}'
            yield setup, f"{field(a)}.{target}({arg})", int((a==4) != (target=="NotIn")),False
        return
    if target in ("IsNull","IsNotNull"):
        for n,empty in (("null",True),("4",False)):
            yield [],f"Sql.Literal<int?>({n}, SqlTypes.NullableInt32).{target}()",int(empty == (target=="IsNull")),False
        return
    if target in ("Exists","NotExists","Unique","NotUnique") and "Query" in selector:
        for duplicate in (True,False):
            inner="Sql.Select(Sql.One())"
            if target in ("Exists","NotExists") and not duplicate:inner+=".Where(Sql.False())"
            if target in ("Unique","NotUnique") and duplicate:inner+=".UnionAll(Sql.Select(Sql.One()))"
            yield [],f"Sql.{target}({inner})",int(duplicate == (target in ("Exists","NotUnique"))),False
        if target in ("Exists", "NotExists"):
            # The original TableLike receiver can also denote a physical table.
            for present in (True, False):
                setup = ['var table = Table.Define(Sql.Name("record_bounds"));']
                inner = "Sql.Select(Sql.One()).From(table)"
                if not present:
                    inner += ".Where(Sql.False())"
                yield setup, f"Sql.{target}({inner})", int(present == (target == "Exists")), False
        return
    if target in ("Any","All"):
        if "Query" in selector: inner=query(2);array=False
        elif len(types)==2 and types[0].startswith("Korda.Orm.SqlArrayType"):
            inner="Sql.ArrayType(SqlTypes.Int32), Sql.Array(Sql.ArrayType(SqlTypes.Int32),Sql.Two(),Sql.Literal(4))";array=True
        elif "Field" in selector: inner="SqlTypes.Int32, Sql.Two(), Sql.Literal(4)";array=True
        else:inner="SqlTypes.Int32, new int[]{2,4}";array=True
        yield [],f"Sql.Two().Eq(Sql.{target}({inner}))",int(not array or target=="Any"),array
        return
    if owner!="PredicateModel":
        return
    negated = java.startswith("Not") or java.startswith("IsNot") or java.startswith("SelectIsNot")
    arr = "Array" in types[0]
    operand = "Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two())" if arr else "Sql.Any(Sql.Select(Sql.Two()))"
    membership = "Sql.Two()."+("NotIn" if negated else "In")+"(Sql.One(),Sql.Two())"
    null_test = "Sql.Two()."+("IsNotNull" if negated else "IsNull")+"()"
    feature = {
        "GetSymmetric": ("Sql.Literal(Sql.Two().BetweenSymmetric(Sql.Two(),Sql.One()).GetSymmetric()).Eq(true)",1),
        "WithSymmetric": ("Sql.Two().BetweenSymmetric(Sql.Two(),Sql.One()).WithSymmetric(false)",0),
        "GetExistsQuery": ("Sql.Literal(Sql.Exists(Sql.Select(Sql.Two())).GetExistsQuery().Columns.Length).Eq(1)",1),
        "GetUniqueQuery": ("Sql.Literal(Sql.Unique(Sql.Select(Sql.Two())).GetUniqueQuery().Columns.Length).Eq(1)",1),
        "WithExistsQuery": ("Sql.Exists(Sql.Select(Sql.Two())).WithExistsQuery(Sql.Select(Sql.Two()).Where(Sql.False()))",0),
        "WithUniqueQuery": ("Sql.Unique(Sql.Select(Sql.Two())).WithUniqueQuery(Sql.Select(Sql.Two()).UnionAll(Sql.Select(Sql.Two())))",0),
        "GetInField": (membership+".GetInField().AsField(SqlTypes.Int32).Eq(2)",1),
        "GetInList": (membership+".GetInList().Last!.AsField(SqlTypes.Int32).Eq(2)",1),
        "GetNullTestField": (null_test+".GetNullTestField().AsField(SqlTypes.Int32).Eq(2)",1),
        "WithNullTestField": (null_test+".WithNullTestField(Sql.Literal<int?>(null,SqlTypes.NullableInt32))",int(not negated)),
        "GetNullTestQuery": ("Sql.Literal(Sql.Select(Sql.Two())."+("IsNotNull" if negated else "IsNull")+"().GetNullTestQuery().Columns.Length).Eq(1)",1),
        "GetArray": ("Sql.Cardinality(Sql.ArrayType(SqlTypes.Int32),"+operand+".GetArray().AsField(Sql.ArrayType(SqlTypes.Int32).Type)).Eq(2)",1),
        "WithArray": ("Sql.Two().Eq("+operand+".WithArray(Sql.Array(Sql.ArrayType(SqlTypes.Int32),Sql.Literal(4))))",0),
        "GetQuantifier": ("Sql.Literal((int)"+operand+".GetQuantifier()).Eq((int)Quantifier.Any)",1),
        "WithQuantifier": ("Sql.Two().Eq("+operand+".WithQuantifier(Quantifier.All))",int(not arr)),
        "GetQuery": ("Sql.Two().Eq("+operand+".GetQuery())",1),
        "WithQuery": ("Sql.Two().Eq("+operand+".WithQuery(Sql.Select(Sql.Literal(4))))",0),
    }
    expression,expected=feature[target]
    yield [],expression,expected,arr and target!="GetQuantifier"


def write(destination):
    destination.mkdir(parents=True,exist_ok=True)
    rows=json.loads((ROOT/"src/Orm/Language/Catalog/operations/A05.json").read_bytes())["Signatures"]
    groups=defaultdict(list); entries=[]
    for row in rows:
        if row["Disposition"]=="non-language" or row["OperationId"]=="model.a05.sql.unique.constraint":
            continue
        if row["DeclaringType"].startswith("org.jooq.impl.QOM.Row") or row["Id"].split(".")[-2] in ("converse", "$converse"):
            continue
        for i,m in enumerate(row["CSharpMethods"]):
            for v,(setup,cond,answer,arr) in enumerate(checked(row,m)):
                refusal = None
                if m["MethodName"] in ("All", "Any") and m["Parameters"][-1]["Type"] == "!!0[]":
                    refusal = "KORM-DIALECT-001/comparison.quantified-array.storage"
                elif m["MethodName"] == "GetArray":
                    refusal = "KORM-DIALECT-001/Cardinality"
                group=f"FieldPredicate{len(entries)//25:02}"
                name=f"P{len(entries):03}_{i}_{v}"
                groups[group].append((name,setup,cond,answer,refusal))
                entries.append(dict(group=group,method=name,source=row["Id"],symbol=documentation_id(m),expected=answer,
                                    nonPostgresRefusal=refusal,materializedRecordProducers=sum("Sql.SelectDynamic" in line for line in setup)))
    for group,cases in groups.items():
        src=["using System;","using Korda.Orm;","using Korda.Orm.Execution;"]
        for prefix in ("","Ordinary"):
            if prefix:src+=['[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare ordinary field predicates.")]']
            src+=[f"internal static class {prefix}{group}", "{"]
            for name,setup,cond,answer,refusal in cases:
                src += [f"    internal static int {name}(OrmSession s)", "    {",*("        "+line for line in setup),
                        f"        return Sql.Select(Sql.Literal(41)).Where({cond}).ToList(s).Count;","    }"]
            src+=["}"]
        src += [f"internal static class {group}Controls","{","    internal static void Run(OrmSession session, Action<string,int,string?,Func<OrmSession,int>,Func<OrmSession,int>> check)","    {"]
        for name,setup,cond,answer,refusal in cases:
            src += [f'        check("{name}", {answer}, {json.dumps(refusal)}, {group}.{name}, Ordinary{group}.{name});']
        (destination/(group+".cs")).write_text("\n".join(src+["    }","}",""]))
    (destination/"field-predicates.json").write_text(json.dumps(entries,indent=2)+"\n")


if __name__=="__main__":
    write(Path(sys.argv[1]))
