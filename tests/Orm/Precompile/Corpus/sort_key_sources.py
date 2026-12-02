"""Observe direction, NULL placement, field replacement and finite preference ranks in executed SQL."""
from collections import defaultdict
from hashlib import sha256
from pathlib import Path
import json
import sys

from scalar_operators import documentation_id


def write(directory):
    root = Path(__file__).resolve().parents[4]
    source = json.loads((root / "src/Orm/Language/Catalog/operations/Q09.json").read_bytes())
    cases, groups = [], defaultdict(list)
    a, b = (f'table.Column("{name}", SqlTypes.NullableInt32)' for name in ("a", "b"))
    row = 'table.Column("row_id", SqlTypes.Int32)'
    query = f"Sql.Select({row}).From(table)"
    terms = {
        "Asc": (a + ".Asc(NullOrder.Last)", "LastAsc"),
        "Desc": (a + ".Desc(NullOrder.First)", "FirstDesc"),
        "SortDefault": (a + ".SortDefault().NullsLast()", "LastAsc"),
        "Sort": (a + ".Sort(SortDirection.Descending).NullsLast()", "LastDesc"),
        "WithField": (b + f".Desc(NullOrder.First).WithField({a})", "FirstDesc"),
        "WithSortOrder": (a + ".Asc(NullOrder.Last).WithSortOrder(SortDirection.Descending)", "LastDesc"),
        "WithNullOrdering": (a + ".Asc(NullOrder.Last).WithNullOrdering(NullOrder.First)", "FirstAsc"),
    }
    for decl in source["Signatures"]:
        if decl["OperationId"] not in {"order.key", "order.preference"}:
            continue
        for method in decl["CSharpMethods"]:
            target = method["MethodName"]
            symbol = documentation_id(method)
            name = "Sort" + sha256((decl["Id"] + symbol).encode()).hexdigest()[:24]
            if decl["OperationId"] == "order.key":
                group = "SortKeyTerms"
                if target in ("NullsFirst", "NullsLast"):
                    sort = method["Parameters"][0]["Type"] == "Korda.Orm.SortField"
                    receiver = a + ".Desc()" if sort else a
                    term = f"{receiver}.{target}()"
                    scenario = ("First" if target == "NullsFirst" else "Last") + ("Desc" if sort else "Asc")
                else:
                    term, scenario = terms[target]
                call = (f'{{ var table = Table.Define(Sql.Name("cursor_nulls")); return '
                        f'{query}.OrderBy({term}, {row}.Asc()).ToList(session); }}')
            else:
                group = "SortKeyPreferences"
                key = "Sql.Value(value)"
                if target in {"SortAsc", "SortDesc"}:
                    array = "new int[] { 2, 4, 2, 1 }"
                    if "IEnumerable" in method["Parameters"][1]["Type"]:
                        array = "(IEnumerable<int>)" + array
                    term, threshold, scenario = f"{key}.{target}({array})", "Sql.Literal((int?)2)", target
                else:
                    signature = method["Parameters"][2]["Type"]
                    if target == "SortReference":
                        kind, descriptor, ranks, cutoff, scenario = "string", "Text", ['"m"', '"a"', '"z"'], '"m"', "Map"
                    elif "Nullable" in signature:
                        kind, descriptor, ranks, cutoff, scenario = "int?", "NullableInt32", ["null", "10", "30"], "(int?)15", "NullableMap"
                    else:
                        kind, descriptor, ranks, cutoff, scenario = "int", "Int32", ["15", "10", "30"], "(int?)15", "Map"
                    values = ", ".join(f"new({k}, {rank})" for k, rank in zip((2, 4, 1), ranks, strict=True))
                    term = f"{key}.{target}(new KeyValuePair<int,{kind}>[] {{ {values} }}, SqlTypes.{descriptor})"
                    threshold = f"Sql.Literal({cutoff})"
                call = f"=> Sql.Select(Sql.Value(value)).OrderBy({term}.NullsLast()).SeekAfter({threshold}).ToList(session);"
            groups[group].append((name, scenario, call))
            cases.append(dict(method=name, group=group, source=decl["Id"], symbol=symbol))
    assert len({c["source"] for c in cases}) == 16 and len(cases) == 18
    directory.mkdir(parents=True, exist_ok=True)
    for group, entries in groups.items():
        preference = group == "SortKeyPreferences"
        parameter = ", int value" if preference else ""
        members = "\n".join(f"    internal static List<int> {name}(OrmSession session{parameter}) {call}" for name, _, call in entries)
        controls = "\n".join(f'        check("{name}", "{scenario}", {group}.{name}, Ordinary{group}.{name});'
                             for name, scenario, _ in entries)
        code = ("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
                f"internal static class {group}\n{{\n{members}\n}}\n"
                '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Observe original ordering and cursor membership.")]\n'
                f"internal static class Ordinary{group}\n{{\n{members}\n}}\n"
                f"internal static class {group}Controls\n{{\n    internal static void Run(System.Action<string,string,"
                + ("System.Func<OrmSession,int,List<int>>,System.Func<OrmSession,int,List<int>>" if preference
                   else "System.Func<OrmSession,List<int>>,System.Func<OrmSession,List<int>>")
                + "> check)\n    {\n" + controls + "\n    }\n}\n")
        (directory / (group + ".cs")).write_text(code)
    (directory / "sort-keys.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
