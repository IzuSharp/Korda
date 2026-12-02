"""Exercise the pinned SELECT ordering degrees, numeric positions, replace and append forms."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q09.json").read_bytes())
    groups = defaultdict(list)
    cases = []
    id_field = 'table.Column("row_id", SqlTypes.Int32)'
    def column(i):
        return f'table.Column("k{i}", SqlTypes.Int32)'
    def directed(i):
        return column(i) + ".Order(SortDirection." + ("Ascending" if i % 2 else "Descending") + ")"
    for source in catalog["Signatures"]:
        if source["OperationId"] != "query.order":
            continue
        method, = source["CSharpMethods"]
        args = method["Parameters"][1:]
        owner = method["DeclaringType"].split(".")[-1]
        name = method["MethodName"]
        is_append = name == "AddOrderBy"
        base = f"Sql.Select({id_field}).From(table)"
        first = 1
        if is_append:
            base += f".OrderBy({column(1)}.Asc())"
            first = 2
        else:
            base += f".OrderBy({id_field}.Desc())"
        rule = "Keys"
        if method["GenericArity"] > 1:
            width = len(args)
            inputs = ", ".join(directed(i) for i in range(1, width + 1))
        else:
            kind = args[0]["Type"]
            width = 3
            if kind == "System.Int32[]":
                inputs = "new int[] { 1 }"
                rule = "KeyThenId" if is_append else "Id"
            elif name == "WithOrderBy":
                terms = ", ".join(column(i) + (".Asc()" if i % 2 else ".Desc()") for i in range(first, width + 1))
                inputs = "new SortField[] { " + terms + " }"
            else:
                inputs = "new IOrderField[] { " + ", ".join(directed(i) for i in range(first, width + 1)) + " }"
                if kind.startswith("System.Collections.Generic.IEnumerable"):
                    inputs = "(System.Collections.Generic.IEnumerable<IOrderField>)" + inputs
        method_name = "Order" + sha256(source["Id"].encode()).hexdigest()[:24]
        group = "PhysicalOrder" + ("Fixed" if method["GenericArity"] > 1 else "Variable")
        body = ('{ var table = Table.Define(Sql.Name("cursor_rows")); '
                f'return {owner}.{name}({base}, {inputs}).ToList(session); }}')
        groups[group].append((method_name, body, width, rule))
        cases.append(dict(group=group, method=method_name, source=source["Id"], symbol=documentation_id(method)))
    assert len(cases) == len({item["source"] for item in cases}) == 29
    directory.mkdir(exist_ok=True, parents=True)
    for group, entries in groups.items():
        methods = "\n".join(f"    internal static List<int> {name}(OrmSession session) {body}" for name, body, _, _ in entries)
        checks = "\n".join(f'        check("{name}", {width}, "{rule}", {group}.{name}, Ordinary{group}.{name});'
                           for name, _, width, rule in entries)
        text = ("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group}\n{{\n{methods}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Observe the original key and position order.")]\n'
                f"internal static class Ordinary{group}\n{{\n{methods}\n}}\ninternal static class {group}Controls\n{{\n"
                f"    internal static void Run(System.Action<string,int,string,System.Func<OrmSession,List<int>>,System.Func<OrmSession,List<int>>> check)\n    {{\n{checks}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(text)
    (directory / "order-declarations.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
