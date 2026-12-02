"""Bind the exact seek overload for every fixed degree, dynamic degree and append form."""

from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

from scalar_operators import documentation_id


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q09.json").read_bytes())
    groups = defaultdict(list)
    cases = []
    for source in catalog["Signatures"]:
        if source["OperationId"] != "query.seek":
            continue
        fixed = re.fullmatch(r"org\.jooq\.SelectSeekStep(\d+)", source["DeclaringType"])
        width = int(fixed[1]) if fixed else 3
        before = "Before(" in source["Signature"]
        method, = source["CSharpMethods"]
        symbol = documentation_id(method)
        name = "Seek" + sha256(source["Id"].encode()).hexdigest()[:24]
        group = "SeekDegree" + str(width) if fixed else "SeekVariable"
        keys = [f'table.Column("k{i}", SqlTypes.Int32).{"Asc" if i % 2 else "Desc"}()' for i in range(1, width + 1)]
        values = ["10 + shift", *(str(i * 10) for i in range(2, width + 1))]
        id_key = method["Parameters"][-1]["Type"] == "System.Object[]"
        if id_key:
            width = 1
            keys = ['table.Column("row_id", SqlTypes.Int32).Asc()']
            values = ["10 + shift"]
        order = ', '.join(keys)
        query = f'Sql.Select(table.Column("row_id", SqlTypes.Int32)).From(table).OrderBy(new SortField[] {{ {order} }})'
        types = [p["Type"] for p in method["Parameters"]]
        if types[-1] == "System.Object[]":
            args = ("true" if before else "false") + ", new object?[] { " + ", ".join(values) + " }"
        elif types[-1] == "Korda.Orm.IField[]" or types[-1].startswith("System.Collections.Generic.IEnumerable"):
            fields = ", ".join("Sql.Value(" + value + ")" if i == 0 else "Sql.Literal(" + value + ")" for i,value in enumerate(values))
            args = "new IField[] { " + fields + " }"
            if types[-1].startswith("System.Collections.Generic.IEnumerable"):
                args = "(System.Collections.Generic.IEnumerable<IField>)" + args
        else:
            assert len(types) == width + 1 and types[1].startswith("!!"), (source["Id"], types)
            args = ", ".join(values)
        owner = method["DeclaringType"].split(".")[-1]
        body = ('{ var table = Table.Define(Sql.Name("cursor_rows")); '
                f'return {owner}.{method["MethodName"]}({query}, {args}).ToList(session); }}')
        bound_keys = width if types[1].startswith("!!") else 1
        groups[group].append((name,body,width,before,id_key,bound_keys))
        cases.append(dict(group=group,method=name,source=source["Id"],symbol=symbol,width=width,before=before,idKey=id_key,boundKeys=bound_keys))
    assert len(cases) == len({c["source"] for c in cases}) == 142
    directory.mkdir(parents=True, exist_ok=True)
    for group, entries in groups.items():
        imports = "using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
        methods = "\n".join(f"    internal static List<int> {name}(OrmSession session, int shift) {body}" for name,body,_,_,_,_ in entries)
        controls = "\n".join(f'        check("{name}", {width}, {str(before).lower()}, {str(id_key).lower()}, {bound_keys}, {group}.{name}, Ordinary{group}.{name});'
                             for name,_,width,before,id_key,bound_keys in entries)
        signature = "string,int,bool,bool,int,System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>"
        text = (f"{imports}internal static class {group}\n{{\n{methods}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check ordered seek direction and composite cursor bounds.")]\n'
                f"internal static class Ordinary{group}\n{{\n{methods}\n}}\ninternal static class {group}Controls\n{{\n"
                f"    internal static void Run(System.Action<{signature}> check)\n    {{\n{controls}\n    }}\n}}\n")
        (directory / (group + ".cs")).write_text(text)
    (directory / "seek-declarations.json").write_text(json.dumps(cases,indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
