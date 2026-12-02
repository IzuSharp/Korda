"""Exercise every pinned SELECT set operation with overlapping input multisets."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def write(directory, *, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q08.json").read_bytes())
    groups, rows = defaultdict(list), []
    def multiset(items):
        selections = [f'Sql.Select({field}.As("set_value"))' for field in items]
        return selections[0] + "".join(f".UnionAll({other})" for other in selections[1:])
    left = multiset([f"Sql.Literal({n})" for n in (1, 1, 1, 2, 3)])
    right = multiset(["Sql.Value(pivot)", "Sql.Value(pivot)", "Sql.Literal(2)", "Sql.Literal(2)", "Sql.Literal(4)"])
    for source in catalog["Signatures"]:
        method, = source["CSharpMethods"]
        owner = method["DeclaringType"].split(".")[-1]
        target = method["MethodName"]
        name = "Compound" + sha256(source["Id"].encode()).hexdigest()[:24]
        group = "Compound" + source["DeclaringType"].rsplit(".", 1)[-1]
        limited = group == "CompoundSelect"
        a = left + (".OrderBy(1).LimitLiteral(4)" if limited else "")
        call = f"{owner}.{target}({a}, {right}).OrderBy(1).ToList(session)"
        groups[group].append((name, call, target, limited))
        rows.append(dict(group=group, method=name, source=source["Id"], symbol=documentation_id(method),
                         operation=target))
    assert len(rows) == len({r["source"] for r in rows}) == 18
    directory.mkdir(parents=True, exist_ok=True)
    for group, entries in groups.items():
        def declarations(primary):
            result = []
            for name, call, target, _ in entries:
                if primary and sqlite_only and target in {"ExceptAll", "IntersectAll"}:
                    result.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
                result.append(f"    internal static List<int> {name}(OrmSession session, int pivot) => {call};")
            return "\n".join(result)

        checks = "\n".join(f'        check("{name}", "{operation}", {str(limited).lower()}, {group}.{name}, Ordinary{group}.{name});'
                           for name, _, operation, limited in entries)
        text = ("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group}\n{{\n{declarations(True)}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Observe set multiplicity on the original query.")]\n'
                f"internal static class Ordinary{group}\n{{\n{declarations(False)}\n}}\n"
                f"internal static class {group}Controls\n{{\n    internal static void Run(System.Action<string,string,bool,"
                "System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>> check)\n    {\n"
                + checks + "\n    }\n}\n")
        (directory / (group + ".cs")).write_text(text)
    (directory / "compound-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
