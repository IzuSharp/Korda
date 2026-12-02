"""Verify ordered SELECT projections and definition lists following a CTE prefix."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


def query(operation, binding):
    definition = 'Sql.Name("prior_cte").Fields("in_value").As(Sql.Select(Sql.Literal(9)))'
    prefix = f'Sql.With(new Cte[] {{ {definition} }})'
    name = binding["MethodName"]
    types = [p["Type"] for p in binding["Parameters"]]
    typed = binding["GenericArity"]
    read = '.SelectFrom(Sql.Name("prior_cte"), Sql.Select(Sql.One().As("in_value")).Projection).Single(session)'
    if operation in {"cte.start", "cte.recursive", "cte.append", "cte.replace-definitions"}:
        receiver = 'Sql.With("initial", "c").As(Sql.Select(Sql.One()))' if operation in {"cte.append", "cte.replace-definitions"} else "Sql"
        arg = definition if typed else f'new Cte[] {{ {definition} }}'
        if "IEnumerable" in types[0]:
            arg = "(System.Collections.Generic.IEnumerable<Cte>)" + arg
        return receiver + f".{name}({arg})" + read, 9, 1
    if name in {"SelectOne", "SelectZero", "SelectCount"}:
        return "(int)" + prefix + f'.{name}().From(Table.Define(Sql.Name("prior_cte"))).Single(session)', int(name != "SelectZero"), 1
    width = typed or 3
    values = ", ".join(f'Sql.Literal({20+i}).As("old{i}")' for i in range(1, width + 1))
    if "Projection" in types[0]:
        values = f"Sql.Select({values}).Projection"
    elif typed == 0:
        values = f"new ISelectFieldOrAsterisk[] {{ {values} }}"
        if "IEnumerable" in types[0]:
            values = "(System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)" + values
    body = prefix + f'.{name}({values}).From(Table.Define(Sql.Name("prior_cte")))'
    aliases = ", ".join(f'"out{i}"' for i in range(1, width+1))
    outer = f'Sql.Name("cte_final").Fields(new string[] {{ {aliases} }}).As({body})'
    return f'Sql.With(new Cte[] {{ {outer} }}).SelectFrom(Sql.Name("cte_final"), Sql.Select(Sql.One().As("out{width}")).Projection).Single(session)', 20 + width, width


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q05.json").read_bytes())
    operations = {"cte.select", "cte.select-distinct", "cte.select-one", "cte.select-zero", "cte.select-count",
                  "cte.start", "cte.recursive", "cte.append", "cte.replace-definitions"}
    rows = []
    groups = defaultdict(list)
    for row in catalog["Signatures"]:
        if row["OperationId"] not in operations:
            continue
        for i, method in enumerate(row["CSharpMethods"]):
            statement, expected, width = query(row["OperationId"], method)
            group = f"CteQuery{width:02}"
            name = "Query" + row["DeclaringType"].split(".")[-1] + row["Id"].rsplit(".", 1)[-1] + str(i)
            groups[group].append((name, statement, expected, False))
            rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method),
                             distinct=row["OperationId"] == "cte.select-distinct"))
    if len({r["source"] for r in rows}) != 62 or len(rows) != 64:
        raise ValueError(f'Unexpected CTE query inventory: {len({r["source"] for r in rows})} declarations, {len(rows)} CLR entries')
    write_groups(directory, groups)
    (directory / "cte-prefix-queries.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
