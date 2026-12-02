"""Resolve routine metadata and anonymous-block sources against their declared CLR methods."""
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def routine(method):
    name = method["MethodName"]
    owner = method["DeclaringType"]
    if name in {"In", "Out", "InOut"}:
        argument = 'Sql.Name("input")' if method["Parameters"][0]["Type"] == "Korda.Orm.SqlName" else '"input"'
        value = f'(int)Sql.{name}({argument}, SqlTypes.Int32).Mode'
        expected = {"In": "0", "Out": "1", "InOut": "2"}[name]
    elif owner.endswith("RoutineMetadata"):
        source = ('new RoutineMetadata([Sql.In("a", SqlTypes.Int32).Metadata, Sql.InOut("b", SqlTypes.Text).Metadata, '
                  'Sql.Out("c", SqlTypes.Text).Metadata], [0, 1], [1], 2)')
        value, expected = {
            "get_Parameters": (source + ".Parameters.Length", "3"),
            "get_InParameters": (source + ".InParameters[1].Name!.Last()", '"b"'),
            "get_OutParameters": (source + ".OutParameters[0].Name!.Last()", '"b"'),
            "get_ReturnParameter": (source + ".ReturnParameter!.Name!.Last()", '"c"'),
        }[name]
    else:
        metadata = owner.endswith("RoutineParameterMetadata")
        source = ('new RoutineParameterMetadata(null, SqlTypes.Int32.Descriptor, RoutineParameterMode.Output, true, true)'
                  if metadata else 'Sql.InOut("b", SqlTypes.Text)')
        if name == "get_Mode":
            value, expected = "(int)" + source + ".Mode", "1" if metadata else "2"
        else:
            value, expected = source + "." + name.removeprefix("get_"), "true" if metadata else "false"
    return f'return Sql.Select(Sql.Literal({value})).Single(s) == {expected} ? 1 : throw new Exception("Routine metadata changed.");', "metadata"


def control(method, operation):
    member = method["MethodName"]
    name = 'Sql.Name("source_point")' if method["Parameters"] and method["Parameters"][0]["Type"] == "Korda.Orm.SqlName" else '"source_point"'
    application = 'Sql.Name("application_name")'
    savepoint = 'Sql.Savepoint("source_point")'
    release = 'Sql.ReleaseSavepoint("source_point")'
    setting = f'Sql.Set({application}, Sql.Literal("applied"))'
    local = f'Sql.SetLocal({application}, Sql.Literal("applied"))'
    if member in {"StartTransaction", "Commit", "Rollback"}:
        value = f"Sql.{member}()"
        scenario = "driver-only"
    elif member in {"Savepoint", "ReleaseSavepoint", "ToSavepoint"}:
        value = ("Sql.Rollback()." if member == "ToSavepoint" else "Sql.") + member + "(" + name + ")"
        scenario = {"Savepoint": "save", "ReleaseSavepoint": "release", "ToSavepoint": "undo"}[member]
    elif member in {"SetSchema", "SetCatalog"}:
        value = f'Sql.{member}(' + name.replace("source_point", "routine_scope") + ')'
        scenario = "scope"
    else:
        value, scenario = {
            "r02.model.releasesavepoint.name": (f'Sql.ReleaseSavepoint({release}.GetName())', "release"),
            "r02.model.releasesavepoint.name.replace": ('Sql.ReleaseSavepoint("discard").WithName(Sql.Name("source_point"))', "release"),
            "r02.model.rollback.tosavepoint": ('Sql.Rollback().WithToSavepoint(Sql.Rollback().ToSavepoint("source_point").GetToSavepoint())', "undo"),
            "r02.model.rollback.tosavepoint.replace": ('Sql.Rollback().WithToSavepoint(Sql.Name("source_point"))', "undo"),
            "r02.model.savepoint.name": (f'Sql.Savepoint({savepoint}.GetName())', "save"),
            "r02.model.savepoint.name.replace": ('Sql.Savepoint("discard").WithName(Sql.Name("source_point"))', "save"),
            "r02.model.setcatalog.catalog": ('Sql.SetCatalog(Sql.SetCatalog("routine_scope").GetCatalog())', "scope"),
            "r02.model.setcatalog.catalog.replace": ('Sql.SetCatalog("discard").WithCatalog(Sql.Name("routine_scope"))', "scope"),
            "r02.model.setschema.schema": ('Sql.SetSchema(Sql.SetSchema("routine_scope").GetSchema())', "scope"),
            "r02.model.setschema.schema.replace": ('Sql.SetSchema("discard").WithSchema(Sql.Name("routine_scope"))', "scope"),
            "r02.model.setcommand.local": (f'{setting}.WithLocal({local}.GetLocal())', "set-local"),
            "r02.model.setcommand.local.replace": (setting + '.WithLocal(true)', "set-local"),
            "r02.model.setcommand.name": (f'{setting}.WithName({local}.GetName())', "set"),
            "r02.model.setcommand.name.replace": (setting + f'.WithName({application})', "set"),
            "r02.model.setcommand.value": (f'Sql.Set({application}, Sql.Literal("discard")).WithValue({local}.GetValue().AsField(SqlTypes.Text))', "set"),
        }[operation]
    return value + '.Execute(s); return 1;', scenario


def block(method):
    child = 'Sql.Statement(Sql.InsertInto(table, id).FromSelect(Sql.Select(Sql.Literal(17))))'
    if method["MethodName"] == "get_Statements":
        expression = 'Sql.Begin(Sql.Begin(' + child + ').Statements)'
    elif method["Parameters"][0]["Type"].endswith("[]"):
        expression = 'Sql.Begin(' + child + ')'
    else:
        expression = 'Sql.Begin((IEnumerable<SqlStatement>)new SqlStatement[] { ' + child + ' })'
    return ('var table = Table.Define(Sql.Name("routine_block_rows")); var id = table.Column("id", SqlTypes.Int32); '
            + expression + '.Execute(s); return 1;'), "block"


def write(directory):
    root = Path(__file__).resolve().parents[4]
    directory.mkdir(parents=True, exist_ok=True)
    rows = []
    for family, generate in [("R01", routine), ("R02", control), ("R03", block)]:
        catalog = json.loads((root / "src/Orm/Language/Catalog/operations" / (family + ".json")).read_bytes())
        group = "RoutineControl" + family
        members = []
        checks = []
        for declaration in catalog["Signatures"]:
            if not declaration["CSharpMethods"]:
                continue
            if family == "R02" and any(
                    parameter["Type"].startswith("Korda.Orm.Param`1") for candidate in declaration["CSharpMethods"]
                    for parameter in candidate["Parameters"]):
                continue
            for method in declaration["CSharpMethods"]:
                expression, scenario = generate(method, declaration["OperationId"]) if family == "R02" else generate(method)
                name = f"Case{len(members):02}"
                symbol = documentation_id(method)
                members.append(f"    internal static int {name}(OrmSession s) {{ {expression} }}")
                checks.append(f'        check("{name}", "{scenario}", {group}.{name}, Ordinary{group}.{name});')
                rows.append(dict(group=group, method=name, source=declaration["Id"], symbol=symbol, scenario=scenario))
        body = "\n{\n" + "\n".join(members) + "\n}\n"
        (directory / (group + ".cs")).write_text(
            "using System;\nusing System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
            + "internal static class " + group + body +
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Verify ordinary routine declarations and block execution.")]\n'
            + "internal static class Ordinary" + group + body + "internal static class " + group + "Controls\n{\n"
            + "    internal static void Run(Action<string, string, Func<OrmSession,int>, Func<OrmSession,int>> check)\n    {\n"
            + "\n".join(checks) + "\n    }\n}\n")
    (directory / "routine-control-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
