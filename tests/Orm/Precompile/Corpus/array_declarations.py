"""Exercise each pinned array overload with its original operand kinds and independent results."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


INTS = "Sql.ArrayType(SqlTypes.Int32)"
TEXTS = "Sql.ArrayType(SqlTypes.NullableText)"


def field(value):
    text = json.dumps(value)
    return f"Sql.Literal({text})"


def array(*values):
    return "Sql.Array("+",".join([INTS,*map(field,values)])+")"


def raw_array(*values):
    return "SqlArray<int>.Create(SqlTypes.Int32, ["+",".join(map(str,values))+"])"


def item(expression, index, strings=False):
    descriptor = "SqlTypes.NullableText" if strings else "SqlTypes.NullableInt32"
    return f"Sql.ArrayGet({TEXTS if strings else INTS},{expression},{field(index)},{descriptor})"


def projected(expression, expected):
    return f'{{ var result = Sql.Select({expression}).Single(session); return result == {json.dumps(expected)} ? 1 : 0; }}'


def ordinary(row, bound):
    name = bound["MethodName"]
    args = bound["Parameters"]
    signature = row["Signature"]
    if name == "Array":
        key = args[1]["Type"]
        if "Enumerable" in key:
            field_values = "Field" in key
            t = "Field<int>" if field_values else "int"
            operands = f"(System.Collections.Generic.IEnumerable<{t}>)[{field(3)},{field(7)}]" if field_values else "(System.Collections.Generic.IEnumerable<int>)[3,7]"
        elif "Query" in key:
            operands = "Sql.Select(Sql.Literal(7))"
        else:
            operands = field(3)+","+field(7)
        return [(item(f'Sql.Array({INTS},{operands})', 1 if "Query" in key else 2),7)]
    strings = name == "StringToArray"
    values = [TEXTS if strings else INTS]
    has_null_string = "nullString)" in signature
    has_bounds = " bounds)" in signature
    for p in args[1:]:
        k, t = p["Name"], p["Type"]
        is_field = t.startswith("Korda.Orm.Field")
        if k in ("array","left","right"):
            sample = (7,11) if k=="right" else (3,7)
            values.append(array(*sample) if is_field else raw_array(*sample))
        elif k in ("item","index","value","search","replacement") and t != "System.String":
            number = {"item":7, "index":2, "value":13, "search":3, "replacement":13}[k]
            values.append(field(number) if is_field else str(number))
        elif k in ("text","delimiter","nullString"):
            if k=="nullString" and not has_null_string:continue
            value = {"text":"a,X,b","delimiter":"," if strings else "|","nullString":"X"}[k]
            values.append(field(value) if is_field else json.dumps(value))
        elif k in ("bounds","dimensions"):
            if k=="bounds" and not has_bounds:continue
            n=0 if k=="bounds" else 3
            values.append(array(n) if is_field else "new int[] { "+str(n)+" }")
        elif k == "result":
            values.append(INTS if name=="ArrayMap" else "SqlTypes.NullableInt32")
        elif k in ("mapper","predicate","expression"):
            body = "x => x" if name=="ArrayMap" else f"x => x.Gt({field(4)})"
            values.append(f'Sql.Lambda("item",SqlTypes.Int32,{body})' if "Lambda" in t else body)
        else:
            raise ValueError((name,k,t))
    expression = "Sql."+name+"("+",".join(values)+")"
    if name in ("ArrayAnyMatch","ArrayAllMatch","ArrayNoneMatch","ArrayContains","ArrayOverlap"):
        cases=[("Sql.Field("+expression+")", name in ("ArrayAnyMatch","ArrayContains","ArrayOverlap"))]
        if name in ("ArrayAnyMatch","ArrayAllMatch","ArrayNoneMatch"):
            short=values.copy()
            short[1]=array() if args[1]["Type"].startswith("Korda.Orm.Field") else raw_array()
            cases.append(("Sql.Field(Sql."+name+"("+",".join(short)+"))",name!="ArrayAnyMatch"))
        return cases
    if name in ("ArrayToString","ArrayGet","Cardinality","ArrayLength"):
        cases=[(expression, {"ArrayToString":"3|7","ArrayGet":7,"Cardinality":2,"ArrayLength":2}[name])]
        if name in ("Cardinality","ArrayLength"):
            empty=array() if args[1]["Type"].startswith("Korda.Orm.Field") else raw_array()
            cases.append((f"Sql.{name}({INTS},{empty})", 0 if name=="Cardinality" else None))
        if name=="ArrayGet":
            other=values.copy()
            other[2]=field(9) if args[2]["Type"].startswith("Korda.Orm.Field") else "9"
            cases.append(("Sql.ArrayGet("+",".join(other)+")", None))
        return cases
    if name=="StringToArray":
        return [(item(expression,2,True),None if has_null_string else "X")]
    index, expected = {"ArrayAppend":(3,7),"ArrayPrepend":(1,7),"ArrayConcat":(4,11),"ArrayCat":(4,11),
                       "ArrayReverse":(1,7),"ArrayRemove":(1,7),"ArrayReplace":(1,13),"ArrayMap":(2,7),
                       "ArrayFilter":(1,7),"ArrayFill":(0 if has_bounds else 3,13)}[name]
    return [(item(expression,index),expected)]


def model(row, bound):
    method=bound["MethodName"]; replacing=method.startswith("With"); op=row["DeclaringType"].split(".")[-1]
    operand=method.removeprefix("With").removeprefix("Get").removeprefix(op)
    first=array(3,7);other=array(7,11);extra=array(13)
    if method=="GetArrayElements":
        return [(f"Sql.Literal({first}.GetArrayElements().Length)",2)]
    if method=="GetArrayQuery":
        query=f"Sql.Array({INTS},Sql.Select({field(7)})).GetArrayQuery(SqlTypes.Int32)"
        return [(query,7)]
    fun = {"ArrayFilter":"x => x.Gt(Sql.One())","ArrayMap":"x => x",
           "ArrayAnyMatch":"x => x.Gt(Sql.One())","ArrayAllMatch":"x => x.Gt(Sql.One())","ArrayNoneMatch":"x => x.Gt(Sql.One())"}
    params = {"ArrayAppend":[INTS,first,field(5)],"ArrayPrepend":[INTS,field(5),first],
              "ArrayConcat":[INTS,first,other],"ArrayOverlap":[INTS,first,other],"ArrayContains":[INTS,first,field(7)],
              "ArrayGet":[INTS,first,field(2),"SqlTypes.NullableInt32"], "Cardinality":[INTS,first],
              "ArrayToString":[INTS,first,field("|"),field("_")],"ArrayRemove":[INTS,first,field(3)],
              "ArrayReplace":[INTS,first,field(3),field(9)],"ArrayReverse":[INTS,first],
              "StringToArray":[TEXTS,field("x,y"),field(","),field("_")]}
    if op in fun:
        params[op]=[INTS,first]+([INTS] if op=="ArrayMap" else [])+[fun[op]]
    model_expr=f"Sql.{op}("+",".join(params[op])+")"
    getter="Get"+op+operand
    if operand in ("Predicate","Mapper"):
        mapping=operand=="Mapper"
        access=f"Sql.{op}("+",".join(params[op])+")"
        if replacing:
            new_body="x => Sql.Two()" if mapping else "x => x.Gt("+field(4)+")"
            access+=f'.{method}(Sql.Lambda("other",SqlTypes.Int32,{new_body}))'
        lam=access+"."+getter+"("+("SqlTypes.Int32,SqlTypes.Int32" if mapping else "SqlTypes.Int32")+")"
        if mapping:
            return [(item(f"Sql.ArrayMap({INTS},{first},{INTS},{lam})",2),2 if replacing else 7)]
        apply=f"Sql.{op}({INTS},{first},{lam})"
        if op=="ArrayFilter":
            return [(item(apply,1),7 if replacing else 3)]
        expected=op=="ArrayAnyMatch" or op=="ArrayAllMatch" and not replacing
        return [("Sql.Field("+apply+")",expected)]
    if operand in ("Array","Array1","Array2"):
        if replacing:model_expr+=f".{method}({extra})"
        recovered=model_expr+"."+getter+"().AsField("+INTS+".Type)"
        return [(item(recovered,1),13 if replacing else 7 if operand=="Array2" else 3)]
    baseline={"Append":5,"Prepend":5,"Value":7,"Index":2,"Remove":3,"Replace":9,"Search":3,
              "Delimiter":"," if op=="StringToArray" else "|","NullString":"_","String":"x,y"}[operand]
    target="changed" if isinstance(baseline,str) else 17
    if replacing:model_expr+=f".{method}({field(target)})"
    sqltype="SqlTypes.Text" if isinstance(baseline,str) else "SqlTypes.Int32"
    return [(model_expr+"."+getter+"()"+("!" if operand=="NullString" else "")+".AsField("+sqltype+")",target if replacing else baseline)]


def capability(method, expression):
    if method in ("ArrayMap","ArrayFilter","ArrayAnyMatch","ArrayAllMatch","ArrayNoneMatch") or method.endswith(("Predicate","Mapper")):
        return "array.sql-type"
    if method in ("ArrayOverlap","ArrayContains","ArrayToString","ArrayLength","Cardinality"):
        return method
    if method.endswith("ArrayGetIndex"):
        return None
    if expression.startswith("Sql.ArrayGet("):
        return "ArrayGet"
    return None


def write(directory, only=None):
    directory.mkdir(parents=True,exist_ok=True)
    path=Path(__file__).resolve().parents[4]/"src/Orm/Language/Catalog/operations/E11.json"
    records=[]; groups=defaultdict(list)
    for row in json.loads(path.read_bytes())["Signatures"]:
        if not row["CSharpMethods"] or row["Disposition"] in ("non-language","unsupported-mode","source-unavailable") or only is not None and row["Id"] not in only:continue
        for n,b in enumerate(row["CSharpMethods"]):
            getter=b["MethodName"]=="GetArrayQuery"
            cases = model(row,b) if ".QOM." in row["DeclaringType"] else ordinary(row,b)
            for i,(expression,expected) in enumerate(cases):
                site = f'{{ var result = {expression}.Single(session); return result == {expected} ? 1 : 0; }}' if getter else projected(expression,expected)
                name="Verify"+row["DeclaringType"].split(".")[-1]+row["Id"].rsplit(".",1)[-1]+f"m{n}c{i}"
                group=f"ArrayDeclaration{len(records)//18:02}"
                groups[group].append((name,site,1,False))
                records.append(dict(group=group,method=name,source=row["Id"],symbol=documentation_id(b),nonPostgres=capability(b["MethodName"],expression)))
    write_groups(directory,groups,"Check the original SQL array operand positions and database result.")
    (directory/"array-declarations.json").write_text(json.dumps(records,indent=2)+"\n")


if __name__=="__main__":
    write(Path(sys.argv[1]))
