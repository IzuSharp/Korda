"""Compare bounded UPDATE/DELETE targets, sort precedence and typed returning-model replacements."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def examples(row, method, kind):
    op = row["OperationId"].partition(".")[2]
    action = kind.title()
    setup = ('var t=Table.Define(Sql.Name("write_limit_rows"),[new TableKeyDefinition(["id"],true,true)]); '
             'var id=t.Column("id",SqlTypes.Int32); var priority=t.Column("priority",SqlTypes.Int32); '
             'var val=t.Column("v",SqlTypes.Int32); ')
    base = "Sql.Update(t).Set(val,Sql.Literal(707))" if kind=="update" else "Sql.DeleteFrom(t)"
    one = base + ".Where(id.Eq(Sql.Literal(201)))"
    start = base + ".Where(id.Lt(Sql.Literal(900)))"
    order = start + ".OrderBy(id.Asc())"
    key = op.removeprefix("model-"+kind+"-")
    if op=="limit":
        argument = method["Parameters"][-1]["Type"]
        if "Korda.Orm.Param`" in argument:
            # The named handles have their own Render/Bind and real missing-bag controls in ExplicitMutationCases.
            return
        for limit in (0,1,2):
            input_value = str(limit)+("L" if "Int64" in argument else "")
            if argument.startswith("Korda.Orm.Field"):
                input_value = f"Sql.Literal({input_value})"
            yield setup + f"return {order}.Limit({input_value}).Execute(session);",action,("None","First","FirstTwo")[limit],"Count"
    elif op in ("order","add-order","order-position") or key in ("get-limit","with-limit","get-order-by","with-order-by"):
        if op=="order-position":
            command, effect, mode = start + ".OrderByOrdinal(1).Limit(Sql.Literal(1))","First","Ordinal"
        elif op in ("order","add-order"):
            args = "new SortField[] {id.Desc()}"
            if method["Parameters"][-1]["Type"].startswith("System.Collections.Generic.IEnumerable"):
                args = "(System.Collections.Generic.IEnumerable<SortField>)"+args
            stage = start + (".OrderBy(priority.Desc())" if op=="add-order" else "")
            command = f"{stage}.{method['MethodName']}({args}).Limit(Sql.Literal(1))"
            effect,mode = ("Middle" if op=="add-order" else "Last"),"Count"
        elif key.endswith("order-by"):
            command = order + ".WithOrderBy(" + start + ".OrderBy(id.Desc()).GetOrderBy()).Limit(Sql.Literal(1))"
            effect,mode = "Last","Count"
        else:
            command = order + ".Limit(Sql.Literal(1)).WithLimit(" + order + ".Limit(Sql.Literal(2)).GetLimit())"
            effect,mode = "FirstTwo","Count"
        yield setup + f"return {command}.Execute(session);", action,effect,mode
    elif key=="get-with":
        for present in (False,True):
            if present:
                target = 'Sql.With("witness","n").As(Sql.Select(Sql.One()))'
                builder = base.replace("Sql.Update(",target+".Update(").replace("Sql.DeleteFrom(",target+".DeleteFrom(")
            else:
                builder = base
            yield setup + f"var m={builder}.AllRows(); return Sql.Select(Sql.Literal(m.GetWith() is not null)).Single(session) ? 1 : 0;",action,"None","Metadata"+str(present)
    elif key.startswith("returning-"):
        core = one + ".ReturningResult(id)"
        action_member = kind.title()
        if key in ("returning-get-"+kind,"returning-with-"+kind):
            if key=="returning-get-"+kind:
                command = f"{core}.Get{action_member}().Execute(session)"
                mode="Count"
            else:
                prior = base + ".Where(Sql.False()).ReturningResult(id)"
                command = f"{prior}.With{action_member}({one}).Single(session)"
                mode="ReturnId"
        else:
            # Replacing the original value projection with the target's id changes the materialized scalar.
            command = f"{one}.ReturningResult(val).WithReturning({core}.GetReturning()).Single(session)"
            mode="ReturnId"
        yield setup+"return "+command+";",action,"First",mode


def write(directory):
    groups, manifest = defaultdict(list), []
    for family,kind in (("M02","update"),("M03","delete")):
        catalog=Path(__file__).resolve().parents[4] / f"src/Orm/Language/Catalog/operations/{family}.json"
        for row in json.loads(catalog.read_bytes())["Signatures"]:
            for i,method in enumerate(row["CSharpMethods"]):
                for j,sample in enumerate(examples(row,method,kind)):
                    group = "WriteTail"+kind.title()+sample[3]
                    member = row["DeclaringType"].rsplit(".",1)[-1]+row["Id"].rsplit(".",1)[-1]+str(i)+str(j)
                    groups[group].append((member,*sample))
                    manifest.append(dict(group=group,method=member,source=row["Id"],symbol=documentation_id(method)))
    write_groups(directory,groups,manifest,"write-limits.json","Compare bounded write selection, projection and the original stored rows.")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
