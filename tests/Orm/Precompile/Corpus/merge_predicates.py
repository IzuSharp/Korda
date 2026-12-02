"""Bind MERGE match classes, ordered actions and typed predicate inputs to their source declarations."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


SIMPLE = {
    "merge.target", "merge.using", "merge.using-dual", "merge.matched-delete", "merge.matched-update",
    "merge.delete", "merge.update",
}
PREDICATES = {
    "merge.on", "merge.on-and", "merge.on-or", "merge.on-and-not", "merge.on-or-not",
    "merge.on-and-exists", "merge.on-or-exists", "merge.on-and-not-exists", "merge.on-or-not-exists",
    "merge.matched", "merge.by-target", "merge.by-source", "merge.clause-where", "merge.delete-where",
}


def arguments(row, method, truth):
    word = "true" if truth else "false"
    boolean = "Sql.True()" if truth else "Sql.False()"
    if row["Signature"].endswith("()"):
        return ""
    last = method["Parameters"][-1]["Type"]
    if last.startswith("Korda.Orm.Query"):
        return f"Sql.Select(Sql.One()).Where({boolean})"
    if last == "Korda.Orm.Condition":
        return boolean
    if last == "Korda.Orm.Condition[]":
        return "new Condition[] { Sql.True(), " + boolean + " }"
    if last == "Korda.Orm.Field`1<System.Boolean>":
        return f"Sql.Literal({word})"
    if last == "Korda.Orm.Field`1<System.Nullable`1<System.Boolean>>":
        return f"Sql.Literal((bool?){word if truth is not None else 'null'}, SqlTypes.NullableBoolean)"
    field = f"Sql.Literal({word})"
    if last == "Korda.Orm.SqlFragment":
        return f'Sql.Fragment(PostgreSqlProfile.Create(), "{{0}}", new SqlTemplatePart[] {{ SqlTemplatePart.From({field}) }})'
    if last == "Korda.Orm.IField[]":
        return f'PostgreSqlProfile.Create(), "{{0}}", {field}, new IField[] {{ }}'
    if last == "Korda.Orm.SqlTemplatePart[]":
        if row["Signature"].endswith("(String sql)"):
            return f'PostgreSqlProfile.Create(), "{word.upper()}", new SqlTemplatePart[] {{ }}'
        return f'PostgreSqlProfile.Create(), "{{0}}", new SqlTemplatePart[] {{ SqlTemplatePart.From({field}) }}'
    raise ValueError((row["Id"], method, truth))


def apply(row, method, truth):
    operation = row["OperationId"]
    setup = ('var t=Table.Define(Sql.Name("merge_predicate_target")); var src=Table.Define(Sql.Name("merge_predicate_input")); '
             'var id=t.Column("id",SqlTypes.Int32); var val=t.Column("v",SqlTypes.Int32); var input=src.Column("id",SqlTypes.Int32); ')
    target = "Sql.MergeInto(t)"
    if method["DeclaringType"] == "Korda.Orm.WithMergeTarget":
        target = 'Sql.With("witness","n").As(Sql.Select(Sql.Literal(1))).MergeInto(t)'
    using = target + (".UsingDual()" if operation == "merge.using-dual" else ".Using(src)")
    on = using + (".On(Sql.True())" if operation == "merge.using-dual" else ".On(id.Eq(input))")
    effect = "Deleted"
    initial = "Matched"
    insert = ".ThenInsert(id,val).Values(input,Sql.Literal(707))"
    if operation in SIMPLE:
        tail = {"merge.matched-update": ".WhenMatchedThenUpdate().Set(val,Sql.Literal(707))",
                "merge.update": ".WhenMatched().ThenUpdate().Set(val,Sql.Literal(707))",
                "merge.delete": ".WhenMatched().ThenDelete()"}.get(operation, ".WhenMatchedThenDelete()")
        command = on + tail
        if "Update" in tail: effect = "Updated"
    else:
        args = arguments(row, method, truth)
        call = f".{method['MethodName']}({args})"
        active = truth is True
        if operation == "merge.on":
            command = using + call + ".WhenMatchedThenDelete()"
        elif operation.startswith("merge.on-"):
            predicate = "Sql.False()" if operation.startswith("merge.on-or") else "Sql.True()"
            command = using + f".On({predicate})" + call + ".WhenMatchedThenDelete()"
            if "-not" in operation:
                active = truth is False
        elif operation == "merge.delete-where":
            command = on + ".WhenMatchedThenUpdate().Set(val,Sql.Literal(707))" + call
            if not active: effect = "Updated"
        elif operation == "merge.by-target":
            initial, effect = "Missing", "Inserted"
            command = on + call + insert
        elif operation == "merge.by-source":
            initial = "UnmatchedSource"
            command = on + call + ".ThenDelete()"
        elif operation == "merge.matched":
            command = on + call + ".ThenDelete()"
        elif operation == "merge.clause-where":
            if row["DeclaringType"] == "org.jooq.MergeNotMatchedWhereStep":
                command = on + ".WhenNotMatchedByTarget()" + insert + call
                initial, effect = "Missing", "Inserted"
            else:
                command = on + ".WhenMatchedThenDelete()" + call
        else:
            raise ValueError(operation)
        if not active and operation != "merge.delete-where":
            effect = "Unchanged"
    return setup + "return " + command + ".Execute(session);", initial, effect


def write(destination):
    rows = json.loads((Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M04.json").read_bytes())["Signatures"]
    cases = defaultdict(list)
    manifest = []
    for row in rows:
        op = row["OperationId"]
        if op not in SIMPLE | PREDICATES: continue
        group = "Merge" + "".join(part.title() for part in op.partition(".")[2].split("-"))
        for i, method in enumerate(row["CSharpMethods"]):
            if op in SIMPLE or row["Signature"].endswith("()"): variants = [True]
            elif method["Parameters"][-1]["Type"] == "Korda.Orm.Field`1<System.Nullable`1<System.Boolean>>": variants = [True, False, None]
            else: variants = [True, False]
            for j, truth in enumerate(variants):
                name = row["DeclaringType"].rsplit(".", 1)[-1] + row["Id"].rsplit(".", 1)[-1] + str(i) + str(j)
                body, initial, effect = apply(row, method, truth)
                cases[group].append((name, body, initial, effect, "Sql.Fragment" if "PostgreSqlProfile.Create()" in body else "Merge"))
                manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method)))
    write_groups(destination, cases, manifest, "merge-predicates.json")


def write_groups(destination, cases, manifest, filename, reason="Compare ordered MERGE actions and null predicates."):
    destination.mkdir(parents=True, exist_ok=True)
    for group, entries in cases.items():
        methods = "\n".join(f"    internal static int {name}(OrmSession session) {{ {body} }}" for name, body, _, _, _ in entries)
        body = "\n{\n" + methods + "\n}\n"
        controls = "\n".join(f'        check("{name}","{initial}","{effect}","{refusal}",{group}.{name},Ordinary{group}.{name});'
                             for name, _, initial, effect, refusal in entries)
        (destination/(group+".cs")).write_text("using Korda.Orm;\nusing Korda.Orm.Execution;\n" +
            "internal static class " + group + body + f'[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="{reason}")]\n' +
            "internal static class Ordinary" + group + body + "internal static class " + group + "Controls\n{\n" +
            "    internal static void Run(System.Action<string,string,string,string,System.Func<OrmSession,int>,System.Func<OrmSession,int>> check)\n    {\n" +
            controls + "\n    }\n}\n")
    (destination/filename).write_text(json.dumps(manifest, indent=2)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
