"""Resolve source-specific parameterized settings through the public render, bind and execution boundaries."""
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


FACTORIES = {"PostgreSql": "PostgreSqlProfile.Create()", "Sqlite": "SqliteProfile.Create()",
             "MySql": "MySqlProfile.Create(0)", "MariaDb": "MariaDbProfile.Create(0)"}


def write(directory, families, physical=False):
    root = Path(__file__).resolve().parents[4]
    path = root / "src/Orm/Language/Catalog/operations/R02.json"
    signatures = [row for row in json.loads(path.read_bytes())["Signatures"]
                  if any(p["Type"].startswith("Korda.Orm.Param`1") for m in row["CSharpMethods"] for p in m["Parameters"])]
    directory.mkdir(parents=True, exist_ok=True)
    rows = []
    for family in families:
        members, ordinary, calls = [], [], []
        group = "BoundSettings" + family
        for declaration in signatures:
            for method in declaration["CSharpMethods"]:
                name = f"Case{len(members):02}"
                operation = method["MethodName"]
                field = operation == "WithValue" and "Field`" in method["Parameters"][1]["Type"]
                key = '"application_name"' if field and family == "PostgreSql" else '"sql_safe_updates"'
                if operation == "WithValue" or method["Parameters"][0]["Type"] == "Korda.Orm.SqlName":
                    key = f"Sql.Name({key})"
                combined = family in ("MySql", "MariaDb") and operation == "Set" and method["Parameters"][0]["Type"] == "Korda.Orm.SqlName"
                if field:
                    expression = (f'Sql.Set({key}, Sql.Literal("discard")).WithValue(Sql.Literal("applied"))'
                                  if family == "PostgreSql" else f"Sql.Set({key}, Sql.Zero()).WithValue(Sql.One())")
                    body = expression + ".Execute(s); return 1;"
                else:
                    expression = (f"Sql.Set({key}, Sql.Zero()).WithValue(p)" if operation == "WithValue"
                                  else f"Sql.{operation}({key}, p)")
                    if operation == "SetLocal":
                        expression += ".WithLocal(false)"
                    supplied = "ParameterValues.Empty.With(p, 1)"
                    bound = (f"SqlRenderer.RenderAndBind({expression}, {FACTORIES[family]}, {supplied})" if combined else
                             f"SqlRenderer.Render({expression}, {FACTORIES[family]}).Bind({supplied})")
                    body = 'var p = Sql.Param("input", SqlTypes.Int32); ' + f"return {bound}.Execute(s);"
                method_text = f"    internal static int {name}(OrmSession s) {{ {body} }}"
                ordinary.append(method_text)
                if physical and not field and family in ("Sqlite", "PostgreSql"):
                    method_text = ('    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Execute the declared profile refusal on the driver.")]\n'
                                   + method_text)
                members.append(method_text)
                calls.append(f'        check("{name}", {str(field).lower()}, {group}.{name}, Ordinary{group}.{name});')
                row = dict(group=group, method=name, source=declaration["Id"], symbol=documentation_id(method),
                           scenario="field" if field else family)
                if combined:
                    row["combined"] = True
                if not field and family in ("Sqlite", "PostgreSql"):
                    row["expectedDiagnostic"] = "ORMPC009"
                rows.append(row)
        setting = ('Sql.Set(Sql.Name("application_name"), Sql.Literal("applied"))' if family == "PostgreSql" else
                   'Sql.Set(Sql.Name("sql_safe_updates"), Sql.One())')
        for name, expression in (("LiteralCombined", f"SqlRenderer.RenderAndBind({setting}, {FACTORIES[family]}, ParameterValues.Empty)"),
                                 ("LiteralSeparate", f"SqlRenderer.Render({setting}, {FACTORIES[family]}).Bind(ParameterValues.Empty)")):
            method_text = f"    internal static int {name}(OrmSession s) {{ {expression}.Execute(s); return 1; }}"
            members.append(method_text)
            ordinary.append(method_text)
            calls.append(f'        check("{name}", true, {group}.{name}, Ordinary{group}.{name});')
        def body(methods):
            return "\n{\n" + "\n".join(methods) + "\n}\n"
        (directory / (group + ".cs")).write_text(
            "using System;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\ninternal static class " + group + body(members)
            + '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary setting and original parameter bag.")]\n'
            + "internal static class Ordinary" + group + body(ordinary) + "internal static class " + group + "Controls\n{\n"
            + "    internal static void Run(Action<string,bool,Func<OrmSession,int>,Func<OrmSession,int>> check)\n    {\n"
            + "\n".join(calls) + "\n    }\n}\n")
    (directory / "explicit-setting-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]), [arg for arg in sys.argv[2:] if arg != "--physical"] or list(FACTORIES), "--physical" in sys.argv[2:])
