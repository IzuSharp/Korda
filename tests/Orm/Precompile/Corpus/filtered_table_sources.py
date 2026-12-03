"""Exercise named, optional and filtered tables using physical rows and exact-profile fragments."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from qualified_join_sources import PROFILES
from scalar_operators import documentation_id


def query(row, method, family):
    op = row["OperationId"]
    args = [p["Type"] for p in method["Parameters"]]
    setup = 'var t = Table.Define(Sql.Name("filter_input"));'
    column = 't.Column("id", SqlTypes.Int32)'
    predicate = column + ".Gt(Sql.Literal(2))"
    subset = f"new Condition[] {{ {predicate}, {column}.Lt(Sql.Literal(5)) }}"
    if op == "relation.table-filter":
        argument = {
            "Korda.Orm.Condition[]": (subset, 1), "Korda.Orm.Condition": (predicate, 2),
            "System.Collections.Generic.IEnumerable`1<Korda.Orm.Condition>":
                ("(System.Collections.Generic.IEnumerable<Condition>)" + subset, 1),
            "Korda.Orm.Field`1<System.Boolean>": ("Sql.Literal(false)", 0),
            "Korda.Orm.Field`1<System.Nullable`1<System.Boolean>>": ("Sql.Literal((bool?)false)", 0),
        }[args[1]]
        source, expected = f"TableAliases.Where(t, {argument[0]})", argument[1]
    elif op == "relation.table-filter-exists":
        if args[1] == "Korda.Orm.TableLike":
            other = 'Table.Define(Sql.Name("filter_empty"))'
            exists = False
        else:
            other = f'Sql.Select(Sql.Literal(7)).From(t).Where({column}.Eq(Sql.Literal(3)))'
            exists = True
        name = method["MethodName"]
        source = f"TableAliases.{name}(t, {other})"
        expected = 3 if (name == "WhereExists") == exists else 0
    elif op == "relation.table-filter-fragment":
        profile = PROFILES[family]
        template = '"{0} > 2"'
        parts = 'new SqlTemplatePart[] { SqlTemplatePart.From(' + column + ') }'
        if args[1] == "Korda.Orm.SqlFragment":
            arguments = f"Sql.Fragment({profile}, {template}, {parts})"
        elif "Object..." in row["Signature"]:
            arguments = f"{profile}, {template}, {column}, new IField[] {{ }}"
        elif "QueryPart..." in row["Signature"]:
            arguments = f"{profile}, {template}, {parts}"
        else:
            arguments = f'{profile}, "id > 2", new SqlTemplatePart[] {{ }}'
        source, expected = f"TableAliases.Where(t, {arguments})", 2
    elif op == "relation.table-identity":
        source, expected = "TableAliases.AsTable(t)", 3
    elif op == "relation.derived":
        source, expected = f'Sql.TableFrom(Sql.Select({column}).From(t).Where({predicate}), "filtered")', 2
    elif op == "relation.physical":
        setup = ""
        args = 'Sql.Name("filter_input")' + (', "input table"' if "Comment" in row["Signature"] else "")
        source, expected = f"Sql.NamedTable({args})", 3
    else:
        setup = ""
        source, expected = {"relation.dual": ("Sql.Dual()", 1), "relation.optional": ("Sql.NoTable()", 1)}[op]
    return setup, source, expected, op == "relation.table-filter-fragment"


def write(directory, family):
    root = Path(__file__).resolve().parents[4]
    rows = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())["Signatures"]
    operations = {"relation.table-filter", "relation.table-filter-exists", "relation.table-filter-fragment",
                  "relation.table-identity", "relation.derived", "relation.physical", "relation.dual", "relation.optional"}
    groups = defaultdict(list)
    manifest = []
    for row in rows:
        op = row["OperationId"]
        if op not in operations:
            continue
        group = "FilteredTables" if op.startswith("relation.table-filter") else "TableSources"
        for index, method in enumerate(row["CSharpMethods"]):
            name = "Relation" + sha256(row["Id"].encode()).hexdigest()[:24] + "_" + str(index)
            setup, source, expected, raw = query(row, method, family)
            groups[group].append((name, setup, source, expected, raw))
            manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method), operation=op))
    assert len(manifest) == 19 and len({r["source"] for r in manifest}) == 16
    directory.mkdir(parents=True, exist_ok=True)
    for group, items in groups.items():
        methods = "\n".join(f"    internal static long {name}(OrmSession session) {{ {setup} return Sql.Select(Sql.Count()).From({source}).Single(session); }}"
                            for name, setup, source, _, _ in items)
        checks = "\n".join(f'        check("{name}", {expected}, {str(raw).lower()}, {group}.{name}, Ordinary{group}.{name});'
                           for name, _, _, expected, raw in items)
        code = (f"using System;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group}\n{{\n{methods}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read original filtered table rows.")]\n'
                f"internal static class Ordinary{group}\n{{\n{methods}\n}}\n"
                f"internal static class {group}Controls\n{{\n"
                "    internal static void Run(Action<string,long,bool,Func<OrmSession,long>,Func<OrmSession,long>> check)"
                f"\n    {{\n{checks}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(code)
    (directory / "filtered-table-sources.json").write_text(json.dumps(manifest,indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
