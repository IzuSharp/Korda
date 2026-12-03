"""Trace the Result-valued branch of the two jOOQ cursor-to-table declarations."""
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


SOURCES = {"org.jooq.impl.DSL.table.1b7d31eef8fc3970023e2620",
           "org.jooq.impl.DSL.unnest.5e93a80046085d3383bdb9ac"}


def declaration():
    return ('new SqlTableFunctionSignature<DynamicRecord>(Sql.Name("set routines", "numbers"), '
            'Sql.RecordType(new IField[] { Sql.Literal(0, SqlTypes.Int32).As("reading"), '
            'Sql.Literal<string?>(null, SqlTypes.NullableText).As("label") }), '
            '"fixture.result-function", RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor)')


def write(directory, sqlite_only=False):
    directory.mkdir(parents=True, exist_ok=True)
    family = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/Q03.json"
    rows, cases = [], []
    group = "ResultFunctionSources"
    for row in json.loads(family.read_bytes())["Signatures"]:
        if row["Id"] not in SOURCES:
            continue
        for method in row["CSharpMethods"]:
            if "SqlTableFunction" not in method["DeclaringType"] + method["Parameters"][0]["Type"]:
                continue
            for n in (0, 3):
                name = "Result" + row["Id"].split(".")[-2].capitalize() + method["MethodName"] + str(n)
                call = declaration() + f".Call(Sql.Literal({n}, SqlTypes.Int32))"
                relation = "Sql.Unnest(" + call + ').As("returned", "first column", "second column")'
                query = "Sql.Select(Sql.Count()).From(" + relation + ")"
                body = f"{{ return {query}.Single(session) == {n} ? 1 : 0; }}"
                if method["MethodName"] == "Unnest":
                    body = (f"{{ var rows = Sql.SelectFrom({relation}).ToList(session); "
                            f"if (rows.Count != {n}) return 0; int seen = 0; "
                            "foreach (var row in rows) { "
                            'if (row.Shape.Columns.Length != 2 || row.Shape.Columns[0].Alias != "first column" || '
                            'row.Shape.Columns[1].Alias != "second column") return 0; '
                            "int i = row.Get(0, SqlTypes.Int32); string? label = row.Get(1, SqlTypes.NullableText); "
                            'if (i < 1 || i > 3 || label != (i == 2 ? null : (i == 1 ? "one" : "three"))) return 0; '
                            "seen |= 1 << i; } "
                            f"return seen == {14 if n else 0} ? 1 : 0; }}")
                cases.append((name, body, 1, False))
                rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method)))
    if len(cases) != 8 or {row["source"] for row in rows} != SOURCES:
        raise ValueError("The result-valued function-table source inventory changed.")
    write_groups(directory, {group: cases}, "Check the original set-returning routine on the selected database.")
    if sqlite_only:
        path = directory / (group + ".cs")
        path.write_text(path.read_text().replace(f"internal static class {group}\n",
            f"[SqlPrecompile(SqlPrecompilePolicy.Auto)]\ninternal static class {group}\n"))
    (directory / "result-function-sources.json").write_text(json.dumps(rows, indent=2) + "\n")
    return rows


if __name__ == "__main__":
    write(Path(sys.argv[1]))
