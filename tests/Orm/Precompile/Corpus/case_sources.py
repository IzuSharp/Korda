"""Exercise the pinned A07 builders, conditional operands and immutable model receivers."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

FAMILIES = ("PostgreSql", "Sqlite", "MySql", "MariaDb")
INT = "SqlTypes.Int32"
NULL_INT = "SqlTypes.NullableInt32"
TEXT = "SqlTypes.Text"


def literal(value):
    witness = "<string?>" if value.startswith("(string?)") else ""
    return f"Sql.Literal{witness}({value})"


def argument(kind, value, slots):
    if kind.startswith("Korda.Orm.Field"):
        return literal(value)
    if kind.startswith("Korda.Orm.Query"):
        return "Sql.Select(" + literal(value) + ")"
    if kind.startswith("Korda.Orm.Param"):
        name = "slot" + str(len(slots))
        descriptor = TEXT if '"' in value else NULL_INT if "int?" in value else INT
        slots.append((name, value, descriptor))
        return name
    return value


def condition(kind, selected=True):
    if kind == "Korda.Orm.Condition":
        return "Sql.True()" if selected else "Sql.False()"
    truth = "true" if selected else "false"
    return literal(("(bool?)" if "Nullable" in kind else "") + truth)


def control(expression, expected, slots=()):
    query = "Sql.Select(" + expression + ")"
    if not slots:
        return [(f"{{ var got={query}.Single(session); return got == {expected} ? 1 : 0; }}", "Scalar")]
    cases = []
    for family in FAMILIES:
        profile = family + "Profile.Create(" + ("0" if family in ("MySql", "MariaDb") else "") + ")"
        bound = "ParameterValues.Empty" + "".join(f".With({name},{value})" for name, value, _ in slots)
        declarations = " ".join(f'var {name}=Sql.Param("{name}",{descriptor});' for name, _, descriptor in slots)
        cases.append((f"{{ {declarations} var got=SqlRenderer.RenderAndBind({query},{profile},{bound}).Single(session); return got == {expected} ? 1 : 0; }}",family))
    return cases


def model_cases(receiver, name):
    searched = "Sql.Case(SqlTypes.Int32).When(Sql.False(),Sql.Literal(31)).Else(Sql.Literal(47))"
    simple = "Sql.Case(Sql.Literal(5),SqlTypes.Int32).When(Sql.Literal(4),Sql.Literal(31)).Else(Sql.Literal(47))"
    decode = "Sql.Decode(Sql.Literal(5),Sql.Literal(47),new (Field<int>,Field<int>)[] { (Sql.Literal(4),Sql.Literal(31)) })"
    if name not in ("WithValueBranches", "GetValueBranches"):
        decode = "Sql.Decode(Sql.Literal(5),Sql.Literal(4),Sql.Literal(31),new IField[] { Sql.Literal(47) })"
    native = {"CaseSearched": searched, "CaseSimple": simple, "Decode": decode,
              "Iif": "Sql.Iif(Sql.False(),Sql.Literal(31),Sql.Literal(47))",
              "Nvl2": "Sql.Nvl2(Sql.Literal(5),Sql.Literal(31),Sql.Literal(47))",
              "Nvl": "Sql.Nvl(Sql.Literal(5),Sql.Literal(47))",
              "Nullif": "Sql.Literal(5).NullIf(Sql.Literal(47))"}[receiver]
    if name == "GetIfCondition":
        return control("Sql.Field(" + native + ".GetIfCondition())", "false")
    if name in ("GetValueBranches", "GetSearchedBranches"):
        return control(native + f".{name}().First!.Second.AsField(SqlTypes.Int32)", "31")
    if name == "WithValueBranches":
        branches = "Sql.Case(Sql.Literal(5),SqlTypes.Int32).When(Sql.Literal(5),Sql.Literal(53)).Else(Sql.One()).GetValueBranches()"
        return control(native + f".{name}({branches})", "53")
    if name == "WithSearchedBranches":
        branches = "Sql.Case(SqlTypes.Int32).When(Sql.True(),Sql.Literal(53)).Else(Sql.One()).GetSearchedBranches()"
        return control(native + f".{name}({branches})", "53")
    getters = {"GetCaseElse": 47, "GetCaseValue": 5, "GetIfFalse": 47, "GetIfTrue": 31, "GetNullIfOther": 47,
               "GetNullFunctionValue": 5, "GetNvlDefault": 47,"GetNvl2Value": 5}
    if name in getters:
        return control(native + f".{name}()!.AsField(SqlTypes.Int32)", str(getters[name]))
    if name == "WithNvlDefault":
        native = "Sql.Nvl(Sql.Literal<int?>(null),Sql.Literal((int?)47))"
        return control(native + ".WithNvlDefault(Sql.Literal((int?)53))", "53")
    if name == "WithNullIfOther":
        return control(native + ".WithNullIfOther(Sql.Literal(5))", "null")
    if name == "WithNullFunctionValue":
        return control(native + ".WithNullFunctionValue(Sql.Literal(53))", "53")
    value, expected = {"WithCaseElse": (53,53), "WithCaseValue": (4,31)}[name]
    return control(native + f".{name}(Sql.Literal({value}))", str(expected))


def step(owner, name, kinds):
    slots = []
    if name in ("MapValues","MapFields"):
        bound = owner == "CaseOperations"
        receiver = "Sql.Case(Sql.Literal(2),SqlTypes.Int32)" if bound else "Sql.Case(Sql.Literal(2))"
        if name == "MapFields":
            entries = "new KeyValuePair<Field<int>,Field<int>>[] { new(Sql.One(),Sql.Literal(31)),new(Sql.Two(),Sql.Literal(47)) }"
        else:
            entries = "new KeyValuePair<int,int>[] { new(1,31),new(2,47) }"
            if not bound:
                entries += "," + INT
        return control(f"{receiver}.{name}({entries}).Else(Sql.Zero())", "47")
    if name == "Value":
        inp = argument(kinds[0], "5", slots)
        tail = ("," + INT) if len(kinds) == 2 else ""
        return control(f"Sql.Case().Value({inp}{tail}).When(Sql.Literal(5),Sql.Literal(31)).Else(Sql.Zero())", "31")
    reference = name.endswith("Reference")
    result = '"match"' if reference else "31"
    miss = '"miss"' if reference else "47"
    simple = "SimpleCaseBuilder" in kinds[0]
    if owner == "CaseOperations":
        if name.startswith("Else"):
            searched = not simple
            secondary = "Query" in kinds[1]
            descriptor = "SqlTypes.NullableText" if reference else NULL_INT if secondary else INT
            first = '(string?)"first"' if reference else "(int?)19" if secondary else "19"
            begin = f"Sql.Case({descriptor}).When(Sql.False(),{literal(first)})" if searched else "Sql.Case(Sql.Literal(5),SqlTypes.Int32).When(Sql.One(),Sql.Literal(19))"
            fallback = argument(kinds[1], miss, slots)
            return control(f"{begin}.{name}({fallback})", miss, slots)
        source_kinds = kinds[1:]
        if simple:
            begin = "Sql.Case(Sql.Literal(5),SqlTypes.Int32).When(Sql.One(),Sql.Literal(19))"
        else:
            secondary = "Query" in source_kinds[1]
            descriptor = "SqlTypes.NullableText" if reference else NULL_INT if secondary else INT
            first = '(string?)"first"' if reference else "(int?)19" if secondary else "19"
            begin = f"Sql.Case({descriptor}).When(Sql.False(),{literal(first)})"
    else:
        begin = {"Case": "Sql.Case()", "Sql": "Sql", "CaseValueStep`1": "Sql.Case(Sql.Literal(5))"}[owner]
        source_kinds = kinds
    selected = argument(source_kinds[0],"5",slots) if simple or owner.startswith("CaseValueStep") else condition(source_kinds[0])
    expected = argument(source_kinds[1],result,slots)
    descriptor = ("," + INT) if len(source_kinds) > 2 else ""
    fallback = '(string?)"miss"' if reference else "(int?)47" if "Query" in source_kinds[1] else "47"
    expr = f"{begin}.{name}({selected},{expected}{descriptor}).Else({literal(fallback)})"
    return control(expr, result, slots)


def conditional(owner,name,kinds):
    slots = []
    if name in ("Case","Choose","Decode") and not kinds:
        return control(f"Sql.{name}().When(Sql.True(),Sql.Literal(31)).Else(Sql.Literal(47))","31")
    if name in ("Choose","Case") and "[]" not in kinds[-1]:
        if kinds[0].startswith("Korda.Orm.SqlType"):
            return control(f"Sql.{name}(SqlTypes.Int32).When(Sql.True(),Sql.Literal(31)).Else(Sql.Literal(47))","31")
        initial = argument(kinds[0],"5",slots)
        descriptor = "," + INT if len(kinds)>1 else ""
        return control(f"Sql.{name}({initial}{descriptor}).When(Sql.Literal(5),Sql.Literal(31)).Else(Sql.Literal(47))","31")
    if name == "Choose":
        index = argument(kinds[0],"2",slots)
        choices = "new Field<int>[] { Sql.Literal(31),Sql.Literal(47) }" if kinds[-1].startswith("Korda.Orm.Field") else "new int[] {31,47}"
        types = (INT + ",") if len(kinds) == 4 else ""
        return control(f"Sql.Choose<int,int?>({index},{types}SqlTypes.NullableInt32,{choices})","47")
    if name in ("If","Iif","Nvl2"):
        cases = []
        for present in (True,False):
            witness = literal("(int?)3" if present else "(int?)null") if name == "Nvl2" else ("Sql.True()" if present else "Sql.Unknown()")
            yes,no = argument(kinds[1],"31",slots),argument(kinds[2],"47",slots)
            descriptor = ("," + INT) if len(kinds)==4 else ""
            cases.extend(control(f"Sql.{name}({witness},{yes},{no}{descriptor})", "31" if present else "47"))
        return cases
    if name in ("Greatest","Least"):
        if owner == "FieldOperations":
            expr = f"Sql.Literal(31).{name}(new int[] {{47,19}})"
        elif kinds[0].startswith("Korda.Orm.SqlType"):
            expr = f"Sql.{name}(SqlTypes.Int32,31,new int[] {{47,19}})"
        else:
            expr = f"Sql.{name}(Sql.Literal(31),new Field<int>[] {{Sql.Literal(47),Sql.Literal(19)}})"
        return control(expr,"47" if name=="Greatest" else "19")
    if name == "FirstNonNull":
        operands = "Sql.Literal((int?)null),new Field<int?>[] {Sql.Literal((int?)47)}" if kinds[0].startswith("Korda.Orm.Field") else "(int?)null,new int?[] {47,19}"
        return control(f"Sql.FirstNonNull<int?>({operands})","47")
    if name.startswith("Decode"):
        reference = name.endswith("Reference")
        output = '"match"' if reference else "31"
        typed = kinds[1].startswith("Korda.Orm.Field")
        a,b = argument(kinds[0],"5",slots),argument(kinds[1],"5",slots)
        c = argument(kinds[2],output,slots)
        prefix = a + "." + name if owner=="FieldOperations" else "Sql."+name
        parameters = ([b,c] if owner=="FieldOperations" else [a,b,c])
        if len(kinds)==4:
            other = '"other"' if reference else "47"
            parameters.append("new IField[] {Sql.Literal(7),"+literal(other)+"}" if typed else "new object?[] {7," + other + "}")
        return control(prefix + "(" + ",".join(parameters) + ")",output)
    if name in ("Nvl","IfNull","IsNull"):
        left = argument(kinds[0],"(int?)null",slots)
        right = argument(kinds[1],"(int?)47",slots)
        descriptor = ("," + NULL_INT) if len(kinds)==3 else ""
        return control(f"Sql.{name}<int?>({left},{right}{descriptor})","47")
    if name.startswith("NullIf"):
        reference = name.endswith("Reference")
        nullable = "System.Nullable" in kinds[0]
        a = '"first"' if reference else "(int?)5" if nullable else "5"
        left = argument(kinds[0],a,slots)
        other = argument(kinds[1],a,slots)
        method = name + ("<string>" if reference else "<int>")
        expr = f"{left}.{method}({other})" if owner=="FieldOperations" else f"Sql.{method}({left},{other})"
        return control(expr,"null",slots)
    if name.startswith("Coalesce"):
        reference = name.endswith("Reference")
        if len(kinds)==3:
            fields = kinds[1].startswith("Korda.Orm.Field")
            tail = "new Field<int?>[] {Sql.Literal((int?)19)}" if fields else "new int?[] {19}"
            left = "Sql.Literal((int?)null)"
            right = argument(kinds[1],"(int?)47",slots)
            expr = f"Sql.Coalesce<int?>({left},{right},{tail})" if owner=="Sql" else f"{left}.Coalesce<int?>({right},{tail})"
        else:
            source = "Sql.Literal<string?>(null)" if reference else "Sql.Literal((int?)null)"
            fallback = '"match"' if reference else "47"
            expr = f"{source}.{name}({argument(kinds[1],fallback,slots)})"
        return control(expr,'"match"' if reference else "47",slots)
    raise ValueError((owner,name,kinds))


def write(directory, only=None):
    directory.mkdir(parents=True,exist_ok=True)
    path = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/A07.json"
    groups = defaultdict(list)
    manifest = []
    for row in json.loads(path.read_bytes())["Signatures"]:
        if row["Disposition"] in ("non-language","unsupported-mode","source-unavailable"):
            continue
        source_owner = row["DeclaringType"].split(".")[-1]
        for ordinal, binding in enumerate(row["CSharpMethods"]):
            if only is not None and row["Id"] not in only:
                continue
            owner = binding["DeclaringType"].split(".")[-1]
            name = binding["MethodName"]
            kinds = [p["Type"] for p in binding["Parameters"]]
            if owner.endswith("Model"):
                cases = model_cases(source_owner,name)
            elif owner in ("Case","CaseOperations","CaseValueStep`1") or name.startswith("When"):
                cases = step(owner,name,kinds)
            else:
                cases = conditional(owner,name,kinds)
            for index, (query, scenario) in enumerate(cases):
                group = f"CaseSource{len(manifest) // 20:02}"
                method = "Verify" + source_owner + row["Id"].rsplit(".",1)[-1] + f"m{ordinal}c{index}"
                groups[group].append((method,query,1,False))
                manifest.append(dict(group=group,method=method,source=row["Id"],symbol=documentation_id(binding),scenario=scenario,renderAndBind=scenario in FAMILIES))
    write_groups(directory,groups,"Compare conditional branches and model operands on the installed provider.")
    for group in groups:
        source = directory / (group + ".cs")
        source.write_text("using System.Collections.Generic;\n" + source.read_text())
    (directory/"case-sources.json").write_text(json.dumps(manifest,indent=2)+"\n")


if __name__=="__main__":
    write(Path(sys.argv[1]))
