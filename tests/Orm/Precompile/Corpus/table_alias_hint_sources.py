"""Bind table aliases and index hint forms to distinguishable physical sources."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


VALUES = "Sql.Values(Sql.Row(Sql.Literal(17)), Sql.Row(Sql.Literal(23)), Sql.Row(Sql.Literal(17)))"
ORIGINAL = 'Table.Define(Sql.Name("hint_original"))'
REPLACEMENT = 'Table.Define(Sql.Name("hint_replacement"))'


def alias(method):
    if method["DeclaringType"] == "Korda.Orm.Table":
        return f'Sql.Select(Sql.Count()).From({ORIGINAL}.As("visible_rows"))', "2L", False, ["visible_rows"], []
    inputs = [p["Type"] for p in method["Parameters"][1:]]
    form = inputs[0]
    alias_name = {"System.String": '"visible_rows"', "Korda.Orm.SqlName": 'Sql.Name("visible_rows")',
                  "Korda.Orm.TableLike": 'Table.Define(Sql.Name("visible_rows"))'}[form]
    args = [VALUES, alias_name]
    if len(inputs) > 1:
        kind = {"System.String": ("string", '"mapped_column"'),
                "Korda.Orm.SqlName": ("SqlName", 'Sql.Name("mapped_column")'),
                "Korda.Orm.TableLike": ("IField", 'Sql.One().As("mapped_column")')}[form]
        typ, expr = kind
        shape = inputs[-1]
        if "System.Func" in shape:
            arg = "static (column, index) => " if "Func`3" in shape else "static column => "
            args.append(arg + expr)
        else:
            cast = f"(IEnumerable<{typ}>)" if "IEnumerable" in shape else ""
            args.append(f"{cast}new {typ}[] {{ {expr} }}")
    relation = f"TableAliases.{method['MethodName']}({', '.join(args)})"
    return f"Sql.Select(Sql.Count()).From({relation})", "3L", False, ["visible_rows", *(["mapped_column"] if len(inputs)>1 else [])], []


def declaration(operation, method):
    name = method["MethodName"]
    if operation == "relation.table-alias":
        return alias(method)
    if operation == "relation.table-alias-model":
        source = f'TableAliases.As({VALUES}, "visible_rows")'
        if name == "GetAlias":
            return f"Sql.Select(Sql.Literal({source}.GetAlias().Last(), SqlTypes.Text))", '"visible_rows"', False, ["visible_rows"], []
        return f"Sql.Select(Sql.Count()).From({source}.{name}())", "3L", False, [], ["visible_rows"]
    index = '"hint_probe"'
    original = f'JoinOperations.UseIndex({ORIGINAL}, new string[] {{ {index} }})'
    if name == "GetHintedTable":
        return f"Sql.Select(Sql.Count()).From({original}.GetHintedTable())", "2L", False, ["hint_original"], ["USE INDEX"]
    if name == "WithHintedTable":
        source = original + f".WithHintedTable({REPLACEMENT})"
        return f"Sql.Select(Sql.Count()).From({source})", "4L", True, ["hint_replacement","USE INDEX","hint_probe"], ["hint_original"]
    source = f'JoinOperations.{name}({ORIGINAL}, new string[] {{ {index} }})'
    verb = name.split("Index",1)[0].upper() + " INDEX"
    suffix = " FOR GROUP BY" if name.endswith("ForGroupBy") else " FOR ORDER BY" if name.endswith("ForOrderBy") else ""
    return f"Sql.Select(Sql.Count()).From({source})", "2L", True, ["hint_original",verb+suffix,"hint_probe"], []


def write(directory, *, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    family = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())
    groups, rows = defaultdict(list), []
    for row in family["Signatures"]:
        op = row["OperationId"]
        if op not in {"relation.table-alias", "relation.table-alias-model", "relation.index-hint", "relation.hint-model", "relation.hint-model.get-hinted-table"}:
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            name = "Relation" + sha256(row["Id"].encode()).hexdigest()[:24] + "_" + str(index)
            group = "Q03TableAlias" if "alias" in op else "Q03IndexHint"
            command, expected, requires_hint, tokens, forbidden = declaration(op, method)
            groups[group].append((name,command,expected,requires_hint))
            rows.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method),
                             operation=op, hint=requires_hint, tokens=tokens, forbidden=forbidden))
    assert len(rows) == 41 and len({r["source"] for r in rows}) == 40
    directory.mkdir(parents=True, exist_ok=True)
    for group, items in groups.items():
        def methods(primary):
            result=[]
            for name,command,_,needs_hint in items:
                if primary and sqlite_only and needs_hint:
                    result.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
                result.append(f"    internal static object {name}(OrmSession session) => {command}.Single(session);")
            return "\n".join(result)
        calls = "\n".join(f'        check("{name}", {expected}, {str(h).lower()}, {group}.{name}, Ordinary{group}.{name});'
                          for name,_,expected,h in items)
        (directory/(group+".cs")).write_text(
            "using System;\nusing System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n" +
            f"internal static class {group}\n{{\n{methods(True)}\n}}\n"+
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check the original relation and its physical rows.")]\n'+
            f"internal static class Ordinary{group}\n{{\n{methods(False)}\n}}\n"+
            f"internal static class {group}Controls\n{{\n"+
            "    internal static void Run(Action<string,object,bool,Func<OrmSession,object>,Func<OrmSession,object>> check)\n"+
            f"    {{\n{calls}\n    }}\n}}\n")
    (directory/"table-alias-hint-sources.json").write_text(json.dumps(rows,indent=2)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
