"""Exercise each pinned MERGE QOM member against its real match category and replacement."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


SETUP = ('var t=Table.Define(Sql.Name("merge_model_target")); var alt=Table.Define(Sql.Name("merge_model_alt")); '
         'var src=Table.Define(Sql.Name("merge_model_input")); var empty=Table.Define(Sql.Name("merge_model_empty")); '
         'var id=t.Column("id",SqlTypes.Int32); var other=src.Column("id",SqlTypes.Int32); ')
MODEL = ('var command=Sql.MergeInto(t).Using(src).On(id.Eq(other))'
         '.WhenMatched().ThenUpdate().Set(id,other)'
         '.WhenNotMatchedByTarget().ThenInsert(id).Values(other)'
         '.WhenNotMatchedBySource().ThenDelete(); ')


def model_cases(operation, member):
    key = operation.removeprefix("merge.model-merge-")
    if key in {"get-into", "with-into", "get-on", "with-on", "get-using", "with-using"}:
        def mutation(table, relation, condition):
            return f"Sql.MergeInto({table}).Using({relation}).On({condition}).WhenMatchedThenDelete()"
        for flip in (False, True):
            setup = SETUP + "var original=" + mutation("t" if flip else "alt", "src" if flip else "empty", "Sql.True()" if flip else "Sql.False()") + "; "
            basis = mutation("t", "src", "Sql.True()")
            if key.endswith("into"):
                arg = "original.GetInto()" if key.startswith("get") else ("t" if flip else "alt")
                command, effect = basis + ".WithInto(" + arg + ")", "Target" if flip else "Alternate"
            elif key.endswith("using"):
                arg = "original.GetUsing()" if key.startswith("get") else ("src" if flip else "empty")
                command, effect = basis + ".WithUsing(" + arg + ")", "Target" if flip else "None"
            else:
                arg = "original.GetOn()" if key.startswith("get") else ("Sql.True()" if flip else "Sql.False()")
                command, effect = basis + ".WithOn(" + arg + ")", "Target" if flip else "None"
            yield setup + "return " + command + ".Execute(session);", "Write", effect
        return
    if key == "get-with":
        for with_cte in (True, False):
            target = 'Sql.With("w","n").As(Sql.Select(Sql.One())).MergeInto(t)' if with_cte else "Sql.MergeInto(t)"
            yield (SETUP + "var m=" + target + ".Using(src).On(Sql.True()).WhenMatchedThenDelete(); " +
                   "return Sql.Select(Sql.Literal(m.GetWith() is not null)).Single(session) ? 1 : 0;", "Scalar", str(int(with_cte)))
        return
    setup = SETUP + MODEL
    if key.startswith(("with-when", "get-when")):
        getter = "Get" + member.removeprefix("Get").removeprefix("With")
        for empty in (True, False):
            if member.startswith("Get"):
                owner = 'Sql.MergeInto(t).Using(src).On(Sql.True())' if empty else 'command'
            else:
                items = "new MergeModelAction[] { }" if empty else f"command.{getter}()"
                owner = f"command.{member}({items})"
            yield setup + f"return Sql.Select(Sql.Literal({owner}.{getter}().Length)).Single(session);", "Scalar", str(int(not empty))
        return
    if key.startswith("matched-"):
        actions = "command.GetWhenMatched()"
    elif key.startswith("not-matched-by-source-"):
        actions = "command.GetWhenNotMatchedBySource()"
    else:
        actions = "command.GetWhenNotMatched()"
    action = actions + "[0]"
    for flip in (False, True):
        if member.endswith("Where"):
            read = f"{action}.WithWhere({'Sql.True()' if flip else 'null'}).GetWhere() is not null"
        elif member.endswith("Delete"):
            read = f"{action}.WithDelete({'true' if flip else 'false'}).GetDelete()"
        elif member.endswith("UpdateSet"):
            values = "command.GetWhenMatched()[0].GetUpdateSet()" if flip else "new MutationAssignment[] { }"
            read = f"{action}.WithUpdateSet({values}).GetUpdateSet().Length"
        elif member.endswith("Values"):
            values = action + ".GetValues()" if flip else "new MutationRow[] { }"
            read = f"{action}.WithValues({values}).GetValues().Length"
        elif member.endswith("Columns"):
            values = action + ".GetColumns()" if flip else "new MutationField[] { }"
            read = f"{action}.WithColumns({values}).GetColumns().Length"
        else:
            raise ValueError(member)
        convert = " ? 1 : 0" if member.endswith(("Where", "Delete")) else ""
        yield setup + f"return Sql.Select(Sql.Literal({read})).Single(session){convert};", "Scalar", str(int(flip))


def write(destination):
    rows = json.loads((Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M04.json").read_bytes())["Signatures"]
    manifest, cases = [], defaultdict(list)
    for row in rows:
        op = row["OperationId"]
        if not op.startswith("merge.model-"):
            continue
        method, = row["CSharpMethods"]
        for i, (body, initial, effect) in enumerate(model_cases(op, method["MethodName"])):
            group = "MergeModel" + initial
            name = "Model" + "".join(part.title() for part in op.split("-")[2:]) + str(i)
            cases[group].append((name, body, initial, effect, "Merge"))
            entry = dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method))
            if method["DeclaringType"] == "Korda.Orm.MergeModelAction" and method["MethodName"].endswith(("Where", "Delete", "UpdateSet")):
                entry["selectedOperation"] = op
            manifest.append(entry)
    write_groups(destination, cases, manifest, "merge-models.json")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
