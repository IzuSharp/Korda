"""Check both MERGE assignment stages and each pinned field, raw, map, record and subquery signature."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def assignments(method):
    parameters = [p["Type"] for p in method["Parameters"]]
    if method["MethodName"] == "SetNull":
        return [(".SetNull(score)", "NullScore")]
    source = parameters[-1]
    if source == "Korda.Orm.Assignment[]":
        return [(".Set(new Assignment[] { Sql.Set(score,Sql.Literal((int?)707)) })", "Score")]
    if "IReadOnlyDictionary" in source:
        return [(".Set(new System.Collections.Generic.Dictionary<IField,object?> { [score] = 707 })", "Score")]
    if source == "!!0":
        return [(".Set(score,(int?)707)", "Score")]
    if source.startswith("Korda.Orm.Field"):
        return [(".Set(score,Sql.Literal((int?)707))", "Score")]
    if source.startswith("Korda.Orm.Query"):
        if method["MethodName"] == "SetReference":
            field, literal, outcome = "label", 'Sql.Literal("written",SqlTypes.Text)', "Label"
        else:
            field, outcome = "score", "Score"
            literal = "Sql.Literal((int?)707)" if "Nullable" in source else "Sql.Literal(707)"
        query = "Sql.Select(" + literal + ")"
        return [(f".{method['MethodName']}({field},{query})", outcome),
                (f".{method['MethodName']}({field},{query}.Where(Sql.False()))", "Null" + outcome)]
    raise ValueError(method)


def write(destination):
    rows = json.loads((Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M04.json").read_bytes())["Signatures"]
    cases = defaultdict(list)
    manifest = []
    for row in rows:
        if row["OperationId"] not in ("merge.set", "merge.set-null"):
            continue
        matched = row["DeclaringType"] == "org.jooq.MergeMatchedSetStep"
        group = "MergeMatchedAssignments" if matched else "MergeMissingAssignments"
        setup = ('var t=Table.Define(Sql.Name("merge_assignment_target")); var src=Table.Define(Sql.Name("merge_predicate_input")); '
                 'var id=t.Column("id",SqlTypes.Int32); var score=t.Column("score",SqlTypes.NullableInt32); '
                 'var label=t.Column("label",SqlTypes.NullableText); var marker=t.Column("marker",SqlTypes.Int32); '
                 'var input=src.Column("id",SqlTypes.Int32); ')
        base = "Sql.MergeInto(t).Using(src).On(id.Eq(input))"
        base += ".WhenMatchedThenUpdate()" if matched else ".WhenNotMatchedThenInsert()"
        for i, method in enumerate(row["CSharpMethods"]):
            continued = method["Parameters"][0]["Type"] == "Korda.Orm.MergeAssigned"
            prefix = base + (".Set(marker,Sql.Literal(37))" if continued else "")
            for j, (setter, effect) in enumerate(assignments(method)):
                name = "Assignment" + row["Id"].rsplit(".", 1)[-1] + str(i) + str(j)
                initial = ("Matched" if matched else "Missing") + ("Continued" if continued else "First")
                body = setup + "return " + prefix + setter + ".Execute(session);"
                cases[group].append((name, body, initial, effect, "Merge"))
                manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method)))
    write_groups(destination, cases, manifest, "merge-assignments.json")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
