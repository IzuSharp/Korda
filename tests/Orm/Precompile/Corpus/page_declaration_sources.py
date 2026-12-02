"""Compare the pinned OFFSET, LIMIT, PERCENT and WITH TIES declarations with a sorted multiset."""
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
    select = 'Sql.Select(Sql.Literal({}).As("page_value"))'
    dataset = select.format(3) + "".join(".UnionAll(" + select.format(n) + ")" for n in (2, 4, 1, 2)) + ".OrderBy(1)"
    for source in catalog["Signatures"]:
        op = source["OperationId"]
        if op not in {"query.limit", "query.offset", "query.fetch-percent", "query.fetch-ties"}:
            continue
        java = source["DeclaringType"].rsplit(".", 1)[-1]
        for method in source["CSharpMethods"]:
            owner = method["DeclaringType"].split(".")[-1]
            target = method["MethodName"]
            query = dataset
            args = []
            scenario = "Limit"
            if op in {"query.limit", "query.offset"}:
                counts = method["Parameters"][1:]
                operands = source["Signature"].split("(", 1)[1].removesuffix(")").split(", ")
                if len(counts) == 2:
                    scenario = "LimitAfterOffset"
                elif op == "query.offset":
                    scenario = "Offset"
                    if java == "SelectOffsetStep":
                        query += ".LimitLiteral(2)"
                        scenario = "OffsetAfterLimit"
                elif java == "SelectLimitAfterOffsetStep":
                    query += ".Offset(1)"
                    scenario = "LimitAfterOffset"
                elif java == "SelectSeekLimitStep":
                    query += ".SeekAfter(Sql.Literal(1))"
                    scenario = "LimitAfterSeek"
                for i, (param, operand) in enumerate(zip(counts, operands, strict=True)):
                    count = "1" if len(counts) == 2 and i == 0 else "count"
                    kind = param["Type"]
                    if "Int64" in kind:
                        count = "(long)" + count
                    field = kind.startswith("Korda.Orm.Field") or kind == "Korda.Orm.IField" or (
                        kind == "Korda.Orm.PageCount" and operand.startswith("Field"))
                    args.append("Sql.Value(" + count + ")" if field else count)
            else:
                after_offset = "AfterOffset" in java
                if after_offset:
                    query += ".Offset(1)"
                if op == "query.fetch-percent":
                    query += ".LimitLiteral(40)"
                    scenario = "PercentAfterOffset" if after_offset else "Percent"
                else:
                    query += ".LimitLiteral(2)" if not after_offset else ".LimitLiteral(1)"
                    scenario = "TiesAfterOffset" if after_offset else "Ties"
                if target.startswith("Set"):
                    args.append("true")
            call = f"{owner}.{target}({', '.join([query, *args])}).ToList(session)"
            symbol = documentation_id(method)
            method_name = "Page" + sha256((source["Id"] + symbol).encode()).hexdigest()[:24]
            group = "Page" + {"query.limit": "Limits", "query.offset": "Offsets",
                              "query.fetch-percent": "Percent", "query.fetch-ties": "Ties"}[op]
            groups[group].append((method_name, call, scenario))
            cases.append(dict(group=group, method=method_name, source=source["Id"], symbol=symbol))
    assert len({c["source"] for c in cases}) == 32
    directory.mkdir(parents=True, exist_ok=True)
    for group, entries in groups.items():
        methods = "\n".join(f"    internal static List<int> {name}(OrmSession session, int count) => {call};"
                            for name, call, _ in entries)
        comparisons = "\n".join(f'        check("{name}", "{scenario}", {group}.{name}, Ordinary{group}.{name});'
                                for name, _, scenario in entries)
        code = ("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group}\n{{\n{methods}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare pagination against the original multiset.")]\n'
                f"internal static class Ordinary{group}\n{{\n{methods}\n}}\n"
                f"internal static class {group}Controls\n{{\n"
                "    internal static void Run(System.Action<string,string,System.Func<OrmSession,int,List<int>>,"
                "System.Func<OrmSession,int,List<int>>> check)\n    {\n" + comparisons + "\n    }\n}\n")
        (directory / (group + ".cs")).write_text(code)
    (directory / "page-declarations.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
