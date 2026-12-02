"""Check RETURNING projections against pinned write operations, target shapes and ordinal order."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def example(row, method):
    _, role, shape = row["OperationId"].split(".")
    action = "insert" if role == "store" else role
    width = method["GenericArity"] if shape == "fixed" else 22 if shape == "all" else 2
    names = ["id"] + [f"c{i}" for i in range(1, width + 1)]
    columns = ",".join(f'root.Column("{n}",SqlTypes.Int32)' for n in names)
    table = 'Table.Define(Sql.Name("return_source_target"))'
    if shape == "identity":
        table = 'Table.Define(Sql.Name("return_source_target"),[new TableKeyDefinition(["id"],true,true)])'
    setup = f'var root={table}; var t=root.WithColumns({columns});' if shape == "all" else f"var t={table};"

    def column(name):
        return f't.Column("{name}",SqlTypes.Int32)'

    def expected(name):
        if name == "id":
            return 201
        if name == "c1" and action == "update":
            return 707
        return 300 + int(name[1:])

    id_field = column("id")
    command = {
        "insert": f"Sql.InsertInto(t,new IField[] {{{id_field}}}).Values(new IField[] {{Sql.Literal(201)}})",
        "delete": f"Sql.DeleteFrom(t).Where({id_field}.Eq(Sql.Literal(201)))",
        "update": f"Sql.Update(t).Set({column('c1')},Sql.Literal(707)).Where({id_field}.Eq(Sql.Literal(201)))",
    }[action]
    if role == "store":
        command = f"((Mutation){command})"
    if shape == "identity":
        args = f"t.Identity({id_field})"
        checks = ["result == 201"]
    elif shape == "fixed":
        projection = list(reversed(names[1:]))
        args = ",".join(map(column, projection))
        checks = [f"result{f'.Value{i}' if width>1 else ''} == {expected(n)}" for i,n in enumerate(projection,1)]
    else:
        projection = names if shape == "all" else ["c2", "id"]
        args = ""
        if shape == "fields":
            args = "new IFieldOrAsterisk[] {" + ",".join(map(column, projection)) + "}"
            if method["Parameters"][1]["Type"].startswith("System.Collections.Generic.IEnumerable"):
                args = "(System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)" + args
        checks = [f"result.Cells.Length == {len(projection)}"] + [
            f"result.Get({i},SqlTypes.Int32) == {expected(n)}" for i,n in enumerate(projection)]
    expression = f"{command}.{method['MethodName']}({args}).Single(session)"
    body = setup + f"var result={expression}; return " + " && ".join(checks) + " ? 1 : 0;"
    return body, action.title()


def write(destination):
    path = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M05.json"
    groups, manifest = defaultdict(list), []
    for row in json.loads(path.read_bytes())["Signatures"]:
        if not row["OperationId"].startswith("returning."):
            continue
        method, = row["CSharpMethods"]
        body, action = example(row, method)
        shape = row["OperationId"].rsplit(".",1)[1]
        group = "Returning" + action + shape.title()
        if shape == "fixed":
            group += str((method["GenericArity"]-1)//6)
        member = row["DeclaringType"].rsplit(".",1)[-1] + row["Id"].rsplit(".",1)[-1]
        groups[group].append((member,body,action,shape,"Returning"))
        manifest.append(dict(group=group,method=member,source=row["Id"],symbol=documentation_id(method), selectedOperation=row["OperationId"]))
    write_groups(destination, groups, manifest, "returning-sources.json", "Compare returned ordinals and persisted write results.")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
