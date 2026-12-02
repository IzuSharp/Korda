"""Match pinned array, zipped and lateral sources to their physical cardinalities."""
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def example(row, method):
    op = row["OperationId"]
    if op == "relation.unnest":
        parameter = method["Parameters"][-1]["Type"]
        values = "new int?[] { 7, null, 7, 19 }"
        if parameter.startswith("Korda.Orm.Field"):
            setup = ""
            source = "Sql.Unnest(Sql.ArrayType(SqlTypes.NullableInt32), Sql.Array(Sql.ArrayType(SqlTypes.NullableInt32), Sql.Literal((int?)7), Sql.Literal((int?)null), Sql.Literal((int?)7), Sql.Literal((int?)19)))"
        else:
            setup = ""
            if parameter.startswith("System.Collections.Generic"):
                values = "(System.Collections.Generic.IEnumerable<int?>)" + values
            source = "Sql.Unnest(SqlTypes.NullableInt32, " + values + ")"
        return setup, f"Sql.Select(Sql.Count()).From({source})", 4, "array.sql-type"
    if op == "relation.lateral":
        return "", 'Sql.Select(Sql.Count()).From(Sql.Lateral(Table.Define(Sql.Name("table_source_rows"))))', 3, ""
    two = "Sql.GenerateSeries(Sql.One(), Sql.Two())"
    five = "Sql.GenerateSeries(Sql.One(), Sql.Literal(5))"
    zipped = f"Sql.RowsFrom({two}, {five})"
    if op == "relation.rows-from":
        return f"var t = {zipped};", 'Sql.Select(Sql.Count()).From(t).Where(t.Column("generate_series", SqlTypes.NullableInt32).IsNull())', 3, "relation.rows-from"
    if op == "relation.rows-from.get-tables":
        return "", f"Sql.Select(Sql.Count()).From({zipped}.GetTables()[1])", 5, ""
    raise ValueError(op)


def write(directory, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())
    group = "Q03TableFunctions"
    rows, primary, ordinary, calls = [], [], [], []
    for row in catalog["Signatures"]:
        if row["OperationId"] not in {"relation.unnest", "relation.lateral", "relation.rows-from", "relation.rows-from.get-tables"}:
            continue
        # The result-valued cursor is exercised with its own declared set-returning function.
        method, = [method for method in row["CSharpMethods"]
                   if "SqlTableFunction" not in method["DeclaringType"] and
                   all("SqlTableFunction" not in parameter["Type"] for parameter in method["Parameters"])]
        name = "TableSource" + sha256(row["Id"].encode()).hexdigest()[:24]
        setup, query, expected, refusal = example(row, method)
        definition = f"    internal static long {name}(OrmSession s) {{ {setup} return {query}.Single(s); }}"
        if sqlite_only and refusal:
            primary.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
        primary.append(definition)
        ordinary.append(definition)
        calls.append(f'        check("{name}", {expected}, "{refusal}", {group}.{name}, Ordinary{group}.{name});')
        rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method),
                         operation=row["OperationId"], refusal=refusal))
    lateral = next(row for row in rows if row["operation"] == "relation.lateral")
    name = lateral["method"] + "Join"
    setup = 'var left = Table.Define(Sql.Name("table_source_rows")); var right = Table.Define(Sql.Name("table_source_keys"));'
    query = 'Sql.Select(Sql.Count()).From(Sql.Lateral(left.Join(right).On(left.Column("n", SqlTypes.Int32).Eq(right.Column("k", SqlTypes.Int32)))))'
    joined = f"    internal static long {name}(OrmSession s) {{ {setup} return {query}.Single(s); }}"
    primary.append(joined)
    ordinary.append(joined)
    calls.append(f'        check("{name}", 2, "", {group}.{name}, Ordinary{group}.{name});')
    rows.append(dict(lateral, method=name))
    assert len(rows) == 10 and len({row["source"] for row in rows}) == 9
    directory.mkdir(exist_ok=True, parents=True)
    lines = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;", f"internal static class {group}", "{",
             *primary, "}", '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the original table source.")]',
             f"internal static class Ordinary{group}", "{", *ordinary, "}", f"internal static class {group}Controls", "{",
             "    internal static void Run(Action<string,long,string,Func<OrmSession,long>,Func<OrmSession,long>> check)", "    {",
             *calls, "    }", "}"]
    (directory / (group + ".cs")).write_text("\n".join(lines) + "\n")
    (directory / "table-function-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
