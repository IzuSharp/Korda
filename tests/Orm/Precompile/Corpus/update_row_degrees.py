"""Compare fixed and variable UPDATE row/subquery assignments at all supported degrees."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def write(destination):
    catalog = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M02.json"
    manifest, cases = [], defaultdict(list)
    for source in json.loads(catalog.read_bytes())["Signatures"]:
        if source["OperationId"] not in {"update.set-row-value", "update.set-row-query"}:
            continue
        method, = source["CSharpMethods"]
        variable = method["Parameters"][1]["Type"] == "Korda.Orm.RowExpressionN"
        width = 5 if variable else method["GenericArity"]
        group = "UpdateRowVariable" if variable else f"UpdateRow{width:02}"
        ordinals = range(1, width + 1)
        setup = ('var t=Table.Define(Sql.Name("update_row_target")); var id=t.Column("id",SqlTypes.Int32); '
                 'var marker=t.Column("marker",SqlTypes.Int32); ' +
                 ' '.join(f'var c{i}=t.Column("c{i}",SqlTypes.Int32);' for i in ordinals))
        columns = ','.join('c' + str(i) for i in ordinals)
        fields = ','.join(f'Sql.Literal({200+i})' for i in ordinals)
        def row(args): return "Sql.Row(" + ("new IField[] {" + args + "}" if variable else args) + ")"
        target = row(columns)
        value = "Sql.Select(" + fields + ")" if source["OperationId"] == "update.set-row-query" else row(fields)
        previous = source["DeclaringType"] == "org.jooq.UpdateQuery"
        base = "Sql.Update(t)" + (".Set(marker,Sql.Literal(71))" if previous else "")
        body = setup + f" return {base}.Set({target},{value}).Where(id.Eq(Sql.Literal(201))).Execute(session);"
        name = source['DeclaringType'].rsplit('.',1)[-1] + source['Id'].rsplit('.',1)[-1]
        cases[group].append((name, body, str(width), "Previous" if previous else "First", "Ordinary"))
        manifest.append(dict(group=group, method=name, source=source["Id"], symbol=documentation_id(method)))
    write_groups(destination, cases, manifest, "update-row-degrees.json", "Compare ordinary row assignments and positional updates.")


if __name__ == "__main__": write(Path(sys.argv[1]))
