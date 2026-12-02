"""Verify the named, fragment, ordered and replaced relation inputs of UPDATE and DELETE."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def source_argument(row, method):
    param = method["Parameters"][-1]["Type"]
    text = '"(SELECT n FROM write_relation_input WHERE {0} = 3)"'
    literal = "Sql.Literal(3)"
    shape = 'Sql.Select(Sql.One().As("n")).Projection.Shape'
    if param == "Korda.Orm.SqlName":
        return 'Sql.Name("write_relation_input")', False
    if param == "Korda.Orm.TableLike[]":
        return "new TableLike[] { src }" if "..." in row["Signature"] else "src", False
    if param.startswith("System.Collections.Generic.IEnumerable"):
        return "(System.Collections.Generic.IEnumerable<TableLike>)new TableLike[] { src }", False
    parts = "new SqlTemplatePart[] { SqlTemplatePart.From(" + literal + ") }"
    if param == "Korda.Orm.ResultShape":
        return f'Sql.Fragment(PostgreSqlProfile.Create(),{text},{parts}),"dat",{shape}', True
    if param == "Korda.Orm.IField[]":
        return f'PostgreSqlProfile.Create(),{text},"dat",{shape},{literal},new IField[] {{ }}', True
    if param == "Korda.Orm.SqlTemplatePart[]":
        if row["Signature"].endswith("(String sql)"):
            text, parts = '"(SELECT n FROM write_relation_input)"', "new SqlTemplatePart[] {}"
        return f'PostgreSqlProfile.Create(),{text},"dat",{shape},{parts}', True
    raise ValueError(row["Id"])


def build(row, method, kind):
    action = kind.title()
    label = row["OperationId"].split(".", 1)[1]
    source = "From" if kind == "update" else "Using"
    start = "Sql.Update(t).Set(val,Sql.Literal(707))" if kind == "update" else "Sql.DeleteFrom(t)"
    guard = ".Where(id.Eq(Sql.Literal(201)))"
    setup = ('var t=Table.Define(Sql.Name("write_relation_target")); var src=Table.Define(Sql.Name("write_relation_input")); '
             'var prior=Table.Define(Sql.Name("write_relation_prior")); var id=t.Column("id",SqlTypes.Int32); '
             'var val=t.Column("v",SqlTypes.Int32); ')
    mode, foreign = "Target", False
    if label in ("source", "append-source"):
        args, foreign = source_argument(row, method)
        mode = "Append" if label == "append-source" else "From"
        command = start + guard + (f".{source}(prior)" if mode == "Append" else "") + f".{method['MethodName']}({args})"
    elif label == "target":
        command = start + guard
    elif label in (f"model-{kind}-get-" + ("from" if kind == "update" else "using"),
                    f"model-{kind}-with-" + ("from" if kind == "update" else "using")):
        mode = "From"
        original = start + guard
        command = original + f".{source}(prior).With{source}({original}.{source}(src).Get{source}())"
    elif label in (f"model-{kind}-get-where",f"model-{kind}-with-where"):
        command = start + ".Where(Sql.False()).WithWhere(" + start + guard + ".GetWhere())"
    elif label in ("model-update-get-table","model-delete-get-from"):
        name = "GetTable" if kind == "update" else "GetFrom"
        command = start.replace("(t)",f"({start}.{name}())",1) + guard
    elif label in ("model-update-with-table","model-delete-with-from"):
        fn = "Sql.Update" if kind == "update" else "Sql.DeleteFrom"
        change = "WithTable" if kind == "update" else "WithFrom"
        command = start.replace(fn+"(t)",fn+"(prior)."+change+"(t)",1) + guard
    elif label in ("model-update-get-set","model-update-with-set"):
        command = "Sql.Update(t).Set(val,Sql.Literal(99)).WithSet(" + start + ".GetSet())" + guard
    else:
        return None
    return setup + "return " + command + ".Execute(session);", action, mode, "Foreign" if foreign else "Portable"


def write(destination):
    groups, manifest = defaultdict(list), []
    for family,kind in (("M02","update"),("M03","delete")):
        path = Path(__file__).resolve().parents[4] / f"src/Orm/Language/Catalog/operations/{family}.json"
        for row in json.loads(path.read_bytes())["Signatures"]:
            if not row["CSharpMethods"]:
                continue
            method = row["CSharpMethods"][0]
            sample = build(row, method, kind)
            if sample is None:
                continue
            group = "WriteRelation" + kind.title() + sample[2]
            name = row["DeclaringType"].rsplit(".",1)[-1] + row["Id"].rsplit(".",1)[-1]
            groups[group].append((name,*sample))
            manifest.append(dict(group=group,method=name,source=row["Id"],symbol=documentation_id(method)))
    write_groups(destination, groups, manifest, "write-relations.json", "Compare write sources and their empty or replaced inputs.")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
