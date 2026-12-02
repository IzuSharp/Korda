"""Observe the original values of the pinned order-key and SELECT tail accessors."""
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q09.json").read_bytes())
    selection = "Sql.Select(Sql.Literal(1))"
    named = 'Sql.Literal(3).As("ordered")'
    field = 'Sql.RecordType(' + named + '.Desc().GetField()).Field<int>("ordered") is not null'
    variants = {
        "GetField": [(field, "bool", "true"), (field.replace('Field<int>("ordered")', 'Field<int>("missing")'), "bool", "false")],
        "GetName": [(named + ".Desc().GetName()", "string", '"ordered"')],
        "GetNullOrdering": [("Sql.Literal(3).Asc().NullsLast().GetNullOrdering()", "NullOrder", "Last"),
                            ("Sql.Literal(3).Desc().GetNullOrdering()", "NullOrder", "Unspecified")],
        "GetSortOrder": [("Sql.Literal(3).Desc().GetSortOrder()", "SortDirection", "Descending"),
                         ("Sql.Literal(3).SortDefault().GetSortOrder()", "SortDirection", "Default")],
        "ToKeyword": [("SortDirection.Ascending.ToKeyword().Text", "string", '"asc"'),
                      ("SortDirection.Default.ToKeyword().Text", "string", '""')],
        "ToSql": [("SortDirection.Descending.ToSql()", "string", '"desc"'), ("SortDirection.Default.ToSql()", "string", '""')],
        "GetLimit": [(selection + ".GetLimit() is null", "bool", "true"),
                     (selection + ".WithLimit(Sql.Literal(2L)).GetLimit() is null", "bool", "false")],
        "GetOffset": [(selection + ".WithOffset(Sql.Literal(2L)).GetOffset() is not null", "bool", "true"),
                      (selection + ".GetOffset() is not null", "bool", "false")],
        "GetOrderBy": [(selection + ".OrderBy(Sql.One().Asc(), Sql.Two().Desc()).GetOrderBy().Length", "int", "2"),
                       (selection + ".GetOrderBy().Length", "int", "0")],
        "GetLimitPercent": [(selection + ".LimitLiteral(25).Percent().GetLimitPercent()", "bool", "true"),
                            (selection + ".LimitLiteral(25).GetLimitPercent()", "bool", "false")],
        "GetLimitWithTies": [(selection + ".OrderBy(1).LimitLiteral(2).WithTies().GetLimitWithTies()", "bool", "true"),
                             (selection + ".OrderBy(1).LimitLiteral(2).GetLimitWithTies()", "bool", "false")],
    }
    cases, members, controls = [], [], []
    for row in catalog["Signatures"]:
        model, = row["CSharpMethods"][:1]
        if model["MethodName"] not in variants:
            continue
        assert len(row["CSharpMethods"]) == 1
        for number, (expression, kind, expected) in enumerate(variants[model["MethodName"]]):
            name = "Metadata" + sha256((row["Id"] + str(number)).encode()).hexdigest()[:24]
            if kind in {"NullOrder", "SortDirection"}:
                expression = "(int)" + expression
                expected = "(int)" + kind + "." + expected
                kind = "int"
            descriptor = ", SqlTypes.Text" if kind == "string" else ""
            members.append(f"    internal static {kind} {name}(OrmSession session) => Sql.Select(Sql.Literal({expression}{descriptor})).Single(session);")
            controls.append(f'        Check("{name}", {expected}, OrderMetadata.{name}(session), OrdinaryOrderMetadata.{name}(session));')
            cases.append(dict(method=name, group="OrderMetadata", source=row["Id"], symbol=documentation_id(model)))
    assert len({c["source"] for c in cases}) == 12
    directory.mkdir(parents=True, exist_ok=True)
    methods = "\n".join(members)
    test = ("using System.Collections.Generic;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
            f"internal static class OrderMetadata\n{{\n{methods}\n}}\n"
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Observe unchanged order metadata values.")]\n'
            f"internal static class OrdinaryOrderMetadata\n{{\n{methods}\n}}\n"
            "internal static class OrderMetadataControls\n{\n    internal static void Run(OrmSession session)\n    {\n"
            + "\n".join(controls) + "\n    }\n"
            "    private static void Check<T>(string name, T expected, T compiled, T original)\n    {\n"
            "        if (!EqualityComparer<T>.Default.Equals(expected, compiled) || !EqualityComparer<T>.Default.Equals(expected, original))\n"
            '            throw new System.InvalidOperationException($"{name}: expected {expected}, compiled {compiled}, original {original}.");\n    }\n}\n')
    (directory / "OrderMetadata.cs").write_text(test)
    (directory / "order-metadata.json").write_text(json.dumps(cases, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
