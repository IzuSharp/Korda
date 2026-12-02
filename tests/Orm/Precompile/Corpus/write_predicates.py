"""Bind INSERT-conflict, UPDATE and DELETE predicate declarations to concrete parameter shapes and row effects."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import arguments, write_groups
from scalar_operators import documentation_id


MUTATION_SUFFIXES = {"where", "and", "or", "and-not", "or-not", "where-exists", "where-not-exists", "and-exists",
                     "and-not-exists", "or-exists", "or-not-exists", "append-conditions"}
SETUP = ('var t=Table.Define(Sql.Name("write_predicate_target")); var src=Table.Define(Sql.Name("write_predicate_input")); '
         'var id=t.Column("id",SqlTypes.Int32); var val=t.Column("v",SqlTypes.Int32); ')
CONFLICT = 'Sql.InsertInto(t,id,val).Values(Sql.Literal(201),Sql.Literal(701)).OnConflict(id).BeginUpdate().Set(val,Sql.Literal(707)).AsInsert()'


def build(row, method, family, truth, combine):
    name = method["MethodName"]
    types = [p["Type"] for p in method["Parameters"]]
    last = types[-1]
    flags = "Sql.True()" if truth else "Sql.False()"
    if last.endswith("<Korda.Orm.Condition>") or last == "Korda.Orm.Condition[]":
        neutral = "Sql.False()" if combine == "Or" else "Sql.True()"
        arg = "new Condition[] { " + neutral + ", " + flags + " }"
        if "IEnumerable" in last:
            arg = "(System.Collections.Generic.IEnumerable<Condition>)" + arg
    elif last == "Korda.Orm.TableLike":
        arg = "src"
    else:
        arg = arguments(row, method, truth)
    if "Korda.Orm.ConditionOperator" in types:
        arg = "ConditionOperator." + combine + "," + arg
    base = {"Insert": CONFLICT, "Update": "Sql.Update(t).Set(val,Sql.Literal(707))", "Delete": "Sql.DeleteFrom(t)"}[family]
    compose = name.startswith(("And", "Or")) or name == "AddConditions"
    if compose:
        initial = "Sql.False()" if name.startswith("Or") or combine == "Or" else "Sql.True()"
        base += (".ConflictUpdateWhere(" if family == "Insert" else ".Where(") + initial + ")"
    if method["DeclaringType"] == "Korda.Orm.InsertConflictUpdate":
        base = base.removesuffix(".AsInsert()")
    options = method["DeclaringType"] == "Korda.Orm.InsertConflictOptions"
    if options:
        base += ".ConflictOptions()"
    statement = base + f".{name}({arg})" + (".AsInsert()" if options else "")
    if family != "Insert":
        statement += ".And(id.Eq(Sql.Literal(201)))"
    active = truth is False if "Not" in name else truth is True
    effect = ("Deleted" if family == "Delete" else "Updated") if active else "Unchanged"
    return SETUP + "return " + statement + ".Execute(session);", family + ("Rows" if truth is True else "Empty"), effect, ("Sql.Fragment" if "PostgreSqlProfile.Create()" in arg else "Ordinary")


def write(destination):
    catalog = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations"
    manifest, cases = [], defaultdict(list)
    for family_id, family in (("M01", "Insert"), ("M02", "Update"), ("M03", "Delete")):
        rows = json.loads((catalog / (family_id + ".json")).read_bytes())["Signatures"]
        operations = {"insert.update-where", "insert.option-update-where"} if family == "Insert" else {family.lower() + "." + suffix for suffix in MUTATION_SUFFIXES}
        for row in rows:
            if row["OperationId"] not in operations: continue
            for i, method in enumerate(row["CSharpMethods"]):
                last = method["Parameters"][-1]["Type"]
                truths = (True, False, None) if last == "Korda.Orm.Field`1<System.Nullable`1<System.Boolean>>" else (True, False)
                choices = ("And", "Or") if any(p['Type']=='Korda.Orm.ConditionOperator' for p in method['Parameters']) else ("And",)
                group = family + "Predicate" + method["MethodName"]
                for j, value in enumerate(truths):
                    for k, combine in enumerate(choices):
                        name = row['DeclaringType'].rsplit('.',1)[-1] + row['Id'].rsplit('.',1)[-1] + str(i) + str(j) + str(k)
                        body, initial, effect, refusal = build(row, method, family, value, combine)
                        cases[group].append((name, body, initial, effect, refusal))
                        manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method)))
    write_groups(destination, cases, manifest, "write-predicates.json", "Compare ordinary write predicates and mutation effects.")


if __name__ == "__main__": write(Path(sys.argv[1]))
