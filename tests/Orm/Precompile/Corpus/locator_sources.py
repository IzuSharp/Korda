"""Map each pinned row locator, OID and parent-only scan to a physical source."""
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def example(method):
    name = method["MethodName"]
    if name == "Only":
        owner = method["DeclaringType"].split(".")[-1]
        return "", f'Sql.Select(Sql.Count()).From({owner}.Only(Table.Define(Sql.Name("locator_parent"))))', "parent", "PostgreSql", "table.only.postgresql"
    setup = 'var a = Table.Define(Sql.Name("locator_kept")); '
    sqlite = 'var kept = a.WithColumns(a.Column("n", SqlTypes.Int32)).WithSqliteRowId(true); '
    heap = 'var kept = a.WithPostgresHeap(); '
    if name == "PostgresOid":
        setup += 'var oid = SqlTypes.Define<uint>(new(new("postgresql.oid"), typeof(uint), SqlNullability.NonNull, new())); var kept = a.WithColumns(a.Column("oid", oid)); '
        return setup, "Sql.Select(PhysicalRowLocators.PostgresOid(kept)).From(kept)", "oid", "PostgreSql", "table.physical-row-locator"
    if name == "GetRowIdTable":
        return setup + heap, 'Sql.Select(Sql.Count()).From(kept.PostgresTupleId(SqlTypes.Binary, "application.codec").GetRowIdTable())', "count", "all", ""
    if name == "WithRowIdTable":
        setup += 'var origin = Table.Define(Sql.Name("locator_original")); var old = origin.WithColumns(origin.Column("n", SqlTypes.Int32)).WithSqliteRowId(true); '
        expr = "old.RowId(SqlTypes.Int64).WithRowIdTable(kept)"
    elif name == "WithPostgresRowIdTable":
        setup += 'var old = Table.Define(Sql.Name("locator_original")).WithPostgresHeap(); '
        expr = 'old.PostgresTupleId(SqlTypes.TupleId, "postgresql.tid.exact.v1").WithPostgresRowIdTable(kept)'
    elif name == "PostgresTupleId":
        expr = 'kept.PostgresTupleId(SqlTypes.TupleId, "postgresql.tid.exact.v1")'
    elif name == "SqliteRowId":
        expr = "PhysicalRowLocators.SqliteRowId(kept)"
    elif name == "RowId":
        expr = "kept.RowId(SqlTypes.Int64)" if "Int64" in method["ReturnType"] else "kept.RowId(SqlTypes.TupleId)"
    else:
        raise ValueError(name)
    sqlite_source = "Int64" in method["ReturnType"]
    return setup + (sqlite if sqlite_source else heap), f"Sql.Select({expr}).From(kept)", "row" if sqlite_source else "tid", "Sqlite" if sqlite_source else "PostgreSql", "table.physical-row-locator"


def write(directory, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())
    operations = {"relation.rowid", "relation.rowid.get-row-id-table", "sqlite.unqualified-rowid", "postgresql.declared-oid", "relation.only"}
    entries = []
    rows = []
    for row in catalog["Signatures"]:
        if row["OperationId"] not in operations:
            continue
        for i, method in enumerate(row["CSharpMethods"]):
            name = "Locator" + sha256(row["Id"].encode()).hexdigest()[:24] + "_" + str(i)
            setup, query, expected, family, refusal = example(method)
            entries.append((name, setup, query, expected, family, refusal))
            rows.append(dict(group="Q03PhysicalLocators", method=name, source=row["Id"], symbol=documentation_id(method),
                             operation=row["OperationId"], family=family, refusal=refusal))
    assert len(entries) == 9 and len({x["source"] for x in rows}) == 6
    directory.mkdir(exist_ok=True, parents=True)
    def methods(primary):
        output = []
        for name, setup, query, _, family, _ in entries:
            if primary and sqlite_only and family == "PostgreSql":
                output.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
            output.append(f"    internal static object {name}(OrmSession session) {{ {setup} return {query}.Single(session); }}")
        return "\n".join(output)
    group = "Q03PhysicalLocators"
    calls = "\n".join(f'        check("{name}", "{expected}", "{family}", "{refusal}", {group}.{name}, Ordinary{group}.{name});'
                      for name, _, _, expected, family, refusal in entries)
    code = ("using System;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
            f"internal static class {group}\n{{\n{methods(True)}\n}}\n"
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the original physical row locator.")]\n'
            f"internal static class Ordinary{group}\n{{\n{methods(False)}\n}}\n"
            f"internal static class {group}Controls\n{{\n"
            "    internal static void Run(Action<string,string,string,string,Func<OrmSession,object>,Func<OrmSession,object>> check)"
            f"\n    {{\n{calls}\n    }}\n}}\n")
    (directory / (group + ".cs")).write_text(code)
    (directory / "locator-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
