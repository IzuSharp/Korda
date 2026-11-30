"""Exercise the compiled CLR method selected for each pinned table alias and filter."""
import json
from pathlib import Path


def calls():
    path = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/Q03.json"
    source = json.loads(path.read_text())["Signatures"]
    aliases = [r for r in source if r.get("OperationId") in (
        "relation.table-alias", "relation.table-identity", "relation.table-alias-model",
        "relation.table-filter", "relation.table-filter-fragment", "relation.table-filter-exists")]
    assert len(aliases) == 40 and all(r["CSharpMethods"] for r in aliases)
    methods = {json.dumps(m, sort_keys=True): m for row in aliases for m in row["CSharpMethods"]}
    lines = ['        var declared = a.WithColumns(x);', '        var tableAlias = declared.As("inspected");']
    for m in methods.values():
        name = m["MethodName"]
        if m["DeclaringType"] == "Korda.Orm.Table":
            lines.append('        _ = declared.As("physical");')
            continue
        args = []
        for i, p in enumerate(m["Parameters"]):
            kind = p["Type"].replace("Korda.Orm.", "").replace("System.Collections.Generic.", "").replace("System.", "")
            if not i:
                value = "tableAlias" if name.startswith("Get") else "declared"
            elif kind.startswith("Func"):
                result = kind.split(",")[-1].rstrip(">")
                output = {"String": '"renamed"', "SqlName": 'Sql.Name("renamed")', "IField": 'x.As("renamed")'}[result]
                value = ("(c, i)" if kind.startswith("Func`3") else "c") + " => " + output
            elif "IEnumerable" in kind or kind.endswith("[]") and p["Name"] == "columns":
                typ = kind.split("<")[1][:-1] if "IEnumerable" in kind else kind[:-2]
                item = {"String": '"renamed"', "IField": "x", "SqlName": 'Sql.Name("renamed")', "Condition": "cond"}[typ]
                value = f"new {typ}[] {{ {item} }}"
                if "IEnumerable" in kind:
                    value = f"(IEnumerable<{typ}>)" + value
            elif kind == "String":
                value = ('"{0} = 1"' if any(t["Name"] == "first" for t in m["Parameters"]) else '"TRUE"') if name == "Where" else '"named"'
            else:
                value = {"SqlName": 'Sql.Name("named")', "TableLike": "b", "Condition": "cond",
                         "Condition[]": "new Condition[] { cond }", "SqlProfile": "profile", "SqlFragment": "predicate",
                         "SqlTemplatePart[]": "Array.Empty<SqlTemplatePart>()", "IField": "x", "IField[]": "Array.Empty<IField>()",
                         "Field`1<Boolean>": "truth", "Field`1<Nullable`1<Boolean>>": "truth.Nullable()",
                         "Query`1<!!0>": "start"}[kind]
            args.append(value)
        generic = "<int>" if m["GenericArity"] else ""
        lines.append(f"        _ = TableAliases.{name}{generic}({', '.join(args)});")
    return lines, len(methods)
