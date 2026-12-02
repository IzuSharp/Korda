"""Verify the exact keyed-SELECT overload whose only column is also its entire key."""
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def write(destination):
    declarations = json.loads((Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M04.json").read_bytes())["Signatures"]
    row, = (r for r in declarations if r["DeclaringType"] == "org.jooq.MergeValuesStep1" and r["OperationId"] == "keyed-merge.select")
    method, = row["CSharpMethods"]
    group, name = "MergeKeyOnly", "KeyedSelect"
    body = ('var t=Table.Define(Sql.Name("merge_key_only")); var id=t.Column("id",SqlTypes.Int32); '
            'return Sql.MergeInto(t,id).Key(id).Select(Sql.Select(Sql.Literal(201))).Execute(session);')
    write_groups(destination, {group: [(name, body, "KeyOnly", "Invalid", "KeyedMerge")]},
                 [dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method), expectedDiagnostic="ORMPC008")],
                 "merge-key-only.json")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
