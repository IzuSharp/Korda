"""Generate exact SQL SELECT, SELECT DISTINCT and constant query sources from Q01."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q01.json").read_bytes())
    directory.mkdir(parents=True, exist_ok=True)
    groups = defaultdict(list)
    cases = []
    for row in catalog["Signatures"]:
        operation = row["OperationId"]
        if operation not in {"select.projection", "select.distinct-projection", "select.one", "select.zero", "select.count"}:
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            symbol = method["MethodName"]
            if method["Parameters"]:
                width = method["GenericArity"] or 3
                fields = ", ".join(f'Sql.Literal({30+i}).As("raw{i}")' for i in range(1, width+1))
                if not method["GenericArity"]:
                    fields = "new ISelectFieldOrAsterisk[] { " + fields + " }"
                    if "IEnumerable" in method["Parameters"][0]["Type"]:
                        fields = "(System.Collections.Generic.IEnumerable<ISelectFieldOrAsterisk>)" + fields
                body = f"Sql.{symbol}({fields})"
                aliases = ", ".join(f'"out{i}"' for i in range(1, width+1))
                cte = f'Sql.Name("select_output").Fields(new string[] {{ {aliases} }}).As({body})'
                query = f'Sql.With(new Cte[] {{ {cte} }}).SelectFrom(Sql.Name("select_output"), Sql.Select(Sql.One().As("out{width}")).Projection).Single(session)'
                expected = 30 + width
            else:
                width = 1
                query = f"(int)Sql.{symbol}().Single(session)"
                expected = 0 if symbol == "SelectZero" else 1
            name = "Query" + row["DeclaringType"].split(".")[-1] + row["Id"].rsplit(".",1)[-1] + str(index)
            group = f"SelectDegree{width:02}"
            groups[group].append((name, query, expected, False))
            cases.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method),
                              distinct=operation == "select.distinct-projection"))
    if len({r["source"] for r in cases}) != 104 or len(cases) != 104:
        raise ValueError("The pinned Q01 SELECT declaration inventory changed")
    write_groups(directory, groups)
    (directory / "select-degrees.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
