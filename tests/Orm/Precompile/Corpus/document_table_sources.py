"""Exercise each pinned document-table declaration on its JSON, JSONB or XML receiver."""
import argparse
import json
from pathlib import Path

from scalar_operators import documentation_id

CATALOG = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations"


def declarations(family):
    operations = json.loads((CATALOG / (family + ".json")).read_bytes())
    wanted = ("nested.json-table" if family == "N02" else "nested.xml-table")
    for row in operations["Signatures"]:
        if row["OperationId"] in (wanted, wanted + ".column-path", wanted + ".ordinality", wanted + ".column-declaration"):
            (method,) = row["CSharpMethods"]
            yield documentation_id(method), row["OperationId"]


def write(out):
    out.mkdir(exist_ok=True, parents=True)
    imports = ["using System;", "using System.Collections.Generic;", "using System.Linq;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
    checks = []
    methods = []
    inline = []
    document = 'Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"),Sql.Literal(29))),Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"),Sql.Literal(53))))'
    xpath = '"/root/r"'
    text = '"<root><r v=\\"29\\"/><r v=\\"53\\"/></root>"'
    xml = f'Sql.XmlParseDocument(Sql.Literal({text}),SqlXml.Type)'
    json_table = f'Sql.JsonTable({document},Sql.Literal("$[*]"))'
    xml_table = f'Sql.XmlTable(Sql.Literal({xpath})).Passing({xml})'

    def add(name, body, expect, parameters="", args="", engine="json", source=None):
        methods.append(f'    internal static List<{expect[0]}> {name}(OrmSession s{parameters}) {{ {body} }}')
        inline_body = f"return Sql.Select(Sql.One()).From({source}).ToList(s);" if source else body
        inline.append(f"    internal static List<int> {name}(OrmSession s{parameters}) {{ {inline_body} }}")
        for side in ("Compiled", "Original"):
            checks.append(f'        AssertRows(() => {side}DocumentSources.{name}(s{args}), new {expect[0]}[] {{ {expect[1]} }}, "{engine}", family, "{name}");')

    for prefix, root, path, engine in (("Json", json_table, "$.v", "json"), ("Xml", xml_table, "@v", "xml")):
        for spelling, columns in (
            ("String", 'Sql.DocumentColumn("v",SqlTypes.NullableInt32)'),
            ("Name", 'Sql.DocumentColumn(Sql.UnquotedName("v"),SqlTypes.NullableInt32)'),
            ("Field", 'Sql.DocumentColumn(Sql.Literal((int?)2).As("v"))'),
            ("FieldType", 'Sql.DocumentColumn((IField)Sql.Literal((int?)2).As("v"),SqlTypes.NullableInt32)'),
            ("OrdinalString", 'Sql.DocumentColumn("v")'),
            ("OrdinalName", 'Sql.DocumentColumn(Sql.UnquotedName("v"))'),
        ):
            ordinal = spelling.startswith("Ordinal")
            cell = "SqlTypes.Int64" if ordinal else "SqlTypes.NullableInt32"
            decl = columns + (".ForOrdinality()" if ordinal else f'.Path("{path}")')
            body = f'var rows = {root}.As("items",{decl}); return Sql.Select(rows.Column("v",{cell})).From(rows).ToList(s);'
            add(prefix + spelling, body, ("long", "1, 2") if ordinal else ("int?", "29, 53"), engine=engine, source=f'{root}.As("items",{decl})')

    inputs = [
        ("RawJson", 'Sql.JsonTable(input,"$[*]")', "json", "JsonText", 'JsonText.Parse("[1,2]")'),
        ("RawJsonb", 'Sql.JsonbTable(input,"$[*]")', "jsonb", "JsonbText", 'JsonbText.Parse("[1,2]")'),
        ("FieldJsonb", 'Sql.JsonbTable(Sql.JsonbArray(Sql.One(),Sql.Two()),Sql.Literal("$[*]"))', "jsonb", None, None),
    ]
    for mode in ("Passing", "PassingByRef", "PassingByValue"):
        inputs.append(("RawXml" + mode, f'Sql.XmlTable({xpath}).{mode}(input,SqlXml.Type)', "xml", "SqlXml", f'SqlXml.ValueOf({text})'))
        inputs.append(("FieldXml" + mode, f'Sql.XmlTable(Sql.Literal({xpath})).{mode}({xml})', "xml", None, None))
    for name, root, engine, carrier, value in inputs:
        body = f'return Sql.Select(Sql.One()).From({root}.As("items",Sql.DocumentColumn("ordinal").ForOrdinality())).ToList(s);'
        add(name, body, ("int", "1, 1"), ", " + carrier + " input" if carrier else "", ", " + value if carrier else "", engine)

    (out / "InlineDocumentSources.cs.txt").write_text("\n".join([*imports, "internal static class InlineDocumentSources {", *inline, "}"]) + "\n")
    for side in ("Compiled", "Original"):
        lines = [*imports]
        if side == "Original":
            lines += ['[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary document-table results.")]']
        lines += [f'internal static class {side}DocumentSources', '{', *methods, '}']
        (out / (side + "DocumentSources.cs")).write_text("\n".join(lines) + "\n")
    checks += ["    }", """
    private static void AssertRows<T>(Func<List<T>> query, T[] required, string engine, string family, string name)
    {
        bool supported = family == "PostgreSql" || engine == "json" && family != "Sqlite";
        try
        {
            var rows = query();
            if (!supported || !rows.Order().SequenceEqual(required)) throw new Exception($"{family}/{name}: [{string.Join(",",rows)}]");
        }
        catch (KordaOrmException error) when (!supported && error.Code == "KORM-DIALECT-001" &&
            (engine == "json" ? error.Operation == "json-table.sqlite" :
             engine == "xml" ? error.Operation == "xml-table.profile" :
             error.Operation == (family == "Sqlite" ? "Sqlite.Type" : "json-table.jsonb"))) { }
    }
}"""]
    (out / "DocumentSourceChecks.cs").write_text("\n".join([*imports, 'internal static class DocumentSourceChecks {',
        '    internal static void Run(OrmSession s,string family) {', *checks]) + "\n")
    for family in ("N02", "N03"):
        ids = sorted(set(declarations(family)))
        (out / (family + ".ids")).write_text("".join(f"{identifier}\t{operation}\n" for identifier, operation in ids))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
