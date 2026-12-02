"""Verify retained schema declarations, fixed projection metadata and scoped fields from the consumer."""
from text_patterns import FACTORIES
from registered_bindings import CASES as REGISTERED


TABLE = '''var table = Table.Define(Sql.Name("schema_member_rows"));
        var id = table.Column("id", SqlTypes.Int32);
        var tag = table.Column("tag", SqlTypes.NullableInt32);'''
INDEX = TABLE + '''
        var row = Sql.TableRow(table, Sql.Select(id, tag).Projection);
        var info = row.Describe(constraints: new[] { Sql.Check(Sql.True()), Sql.Check(Sql.False()) },
            indexes: new[] { Sql.CreateIndex(Sql.Name("tenant","ix")).On(table, new IField[] { id }),
                             Sql.CreateUniqueIndex("ix").On(table, new IField[] { tag }) });
        var schema = Sql.Schema("tenant").WithContents(tables: new[] { info },
            udts: new SqlCompositeDeclaration[] { Sql.Composite<int>(Sql.Name("tenant","item"), static n => n, Sql.CompositeAttribute("value", SqlTypes.Int32)) });'''
LABELS = '''var labels = Sql.EnumLabels(Sql.Name("status"), Sql.Schema("tenant"), (LocalStatus.Start,"low"), (LocalStatus.End,"HIGH"));'''
EMBEDDED = TABLE + '''
        var embedded = Sql.SelectDynamic(id, tag).Projection.AsEmbeddable();'''

# Setup stays in the caller, including physical table allocation and declaration validation.
CASES = {
    **REGISTERED,
    "SchemaIndexes": ("int", INDEX, 'Sql.Select(Sql.Literal(schema.GetIndexes("ix").Length))', "2"),
    "QualifiedIndex": ("int", INDEX, 'Sql.Select(Sql.Literal(schema.GetIndexes(Sql.Name("tenant","ix")).Length))', "1"),
    "MissingIndex": ("int", INDEX, 'Sql.Select(Sql.Literal(schema.GetIndexes("absent").Length))', "0"),
    "IndexStream": ("int", INDEX, 'Sql.Select(Sql.Literal(schema.IndexStream().Count()))', "2"),
    "Check": ("bool", INDEX, 'Sql.Select(Sql.Literal(info.GetChecks()[1].Condition() is not null))', "true"),
    "UdtStream": ("int", INDEX, 'Sql.Select(Sql.Literal(schema.UdtStream().Count()))', "1"),
    "DeclaredUdt": ("bool", INDEX, 'Sql.Select(Sql.Literal(schema.GetUdt(Sql.Name("tenant","item")) is not null))', "true"),
    "MissingUdt": ("bool", INDEX, 'Sql.Select(Sql.Literal(schema.GetUdt("absent") is null))', "true"),
    "EnumValue": ("bool", LABELS, 'Sql.Select(Sql.Literal(labels.LookupLiteral("HIGH")!.Value == LocalStatus.End))', "true"),
    "EnumMiss": ("bool", LABELS, 'Sql.Select(Sql.Literal(labels.LookupLiteral("high") is null))', "true"),
    "EnumName": ("string", LABELS, 'Sql.Select(Sql.Literal(labels.LookupLiteral("low")!.GetName()!, SqlTypes.Text))', '"status"'),
    "EnumSchema": ("string", LABELS, 'Sql.Select(Sql.Literal(labels.LookupLiteral("low")!.GetSchema()!.GetName(), SqlTypes.Text))', '"tenant"'),
    "IdentityType": ("string", TABLE, 'Sql.Select(Sql.Literal(table.Identity(tag).Field.TypeDescriptor.Id.Value, SqlTypes.Text))', '"int32"'),
    "EmbeddedShape": ("int", EMBEDDED, 'Sql.Select(Sql.Literal(embedded.Projection.Fields().Length))', "2"),
    "EmbeddedSelect": ("string", EMBEDDED, 'Sql.Select(Sql.Literal(embedded.Select().Projection.DataType(1).Id.Value, SqlTypes.Text))', '"int32"'),
    "ExpandedStar": ("int", TABLE, 'Sql.Select(Sql.Literal(Sql.Select(table.Asterisk(id,tag).Except("tag")).Projection.Fields().Length))', "1"),
    "MappedAlias": ("string", "", 'Sql.Select(Sql.Literal(Sql.Name("aliases").Fields((field, i) => i == 0 ? "a" : "b").As(Sql.Select(Sql.Literal(1), Sql.Literal(2))).GetDerivedColumnList().GetColumnNames()[1].Last(), SqlTypes.Text))', '"b"'),
    "NamedField": ("int", 'var table = Table.Define(Sql.Name("schema_member_rows"));', 'Sql.Select(Sql.Field(Sql.Name("id"), SqlTypes.Int32, Sql.Comment("storage"), new IField[] { table.Column("id", SqlTypes.Int32) })).From(table)', "27"),
    "FieldOperands": ("int", "", 'Sql.Select(Sql.Field(Sql.Two(), new Field<int>[] { Sql.One(), Sql.Two(), Sql.Two() }))', "2"),
    "ValueOperands": ("int", "", 'Sql.Select(Sql.Field(Sql.Two(), new int[] { 1, 2, 2 }))', "2"),
    "NoMatch": ("int", "", 'Sql.Select(Sql.Field(Sql.Two(), new int[] { 7 }))', "0"),
    "NamedWindow": ("long", "", 'Sql.Select(Sql.RowNumber().Over("w")).Window(Sql.Name("w").As(Sql.Window().OrderBy(Sql.One().Desc())))', "1L"),
}


def prepare(app, families=("Sqlite",)):
    tests = dict(CASES)
    for family in families:
        query = ('SelectFilters.Where(Sql.Select(Sql.One()), Sql.Fragment(' + FACTORIES[family] +
                 ', "EXISTS (SELECT 1 AS {0} WHERE {1})", SqlTemplatePart.From(Sql.Name("ok")), SqlTemplatePart.From(Sql.Keyword("TRUE"))))')
        tests["Template" + family] = ("int", "", query, "1")
    source = ['using Korda.Orm; using Korda.Orm.Execution;', 'internal static class CompiledSchemaMembers {',
              'internal enum LocalStatus : long { Start = -3, End = long.MaxValue }']
    checks = []
    for name, (carrier, setup, expression, expected) in tests.items():
        source.append(f'internal static {carrier} {name}(OrmSession s) {{ {setup}\nreturn {expression}.First(s); }}')
        value = f'(compiled ? CompiledSchemaMembers.{name}(s) : OrdinarySchemaMembers.{name}(s))'
        check = f'if ({value} != {expected}) throw new Exception("{name}");'
        if name.startswith("Template"):
            provider = name.removeprefix("Template")
            check = f'''if (family == DatabaseFamily.{provider}) {{
                if (hit) {{ {check} }}
                else {{
                    try {{ _ = {value}; throw new Exception("{name} accepted a different profile."); }}
                    catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                        error.Operation == "Sql.Fragment" && error.Profile?.Family == family) {{ }}
                }}
            }}'''
        checks.append(check)
    source.append('''internal static DynamicRecord PhysicalStar(OrmSession s) {
        var table = Table.Define(Sql.Name("schema_member_rows"));
        return Sql.Select(table.Asterisk(table.Column("id", SqlTypes.Int32), table.Column("tag", SqlTypes.NullableInt32))).From(table).First(s);
    }''')
    checks.append('''var record = compiled ? CompiledSchemaMembers.PhysicalStar(s) : OrdinarySchemaMembers.PhysicalStar(s);
        if (record.Get(0, SqlTypes.Int32) != 27 || record.Get(1, SqlTypes.NullableInt32) is not null)
            throw new Exception("The fixed star changed column order, type or SQL NULL.");''')
    source = "\n".join(source + ["}"])
    (app / "CompiledSchemaMembers.cs").write_text(source)
    (app / "OrdinarySchemaMembers.cs").write_text(source.replace("internal static class CompiledSchemaMembers", '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary schema member control.")]\ninternal static class OrdinarySchemaMembers'))
    (app / "SchemaMemberConsumer.cs").write_text('''using System.Data.Common;
using Korda.Orm; using Korda.Orm.Execution;
internal static class SchemaMemberConsumer {
    internal static void Verify(DbConnection db, OrmSession s, DatabaseFamily family, bool hit) {
        foreach (var sql in new[] { "CREATE TEMPORARY TABLE IF NOT EXISTS schema_member_rows (id INTEGER NOT NULL, tag INTEGER)",
            "DELETE FROM schema_member_rows", "INSERT INTO schema_member_rows (id,tag) VALUES (27,NULL)" }) {
            using var command = db.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery();
        }
        foreach (bool compiled in new[] { false, true }) {
''' + "\n".join(checks) + "\n} } }")


def verify_manifest(app, manifest, families=("Sqlite",)):
    expected = set(CASES) | {"PhysicalStar"} | {"Template" + family for family in families}
    methods = {}
    for filename in ("CompiledSchemaMembers.cs", "OrdinarySchemaMembers.cs"):
        lines = (app / filename).read_text().splitlines()
        sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == filename]
        seen = set()
        for site in sites:
            header = next(line for line in reversed(lines[:site["source"]["startLine"]]) if line.startswith("internal static ") and "(OrmSession s)" in line)
            name = header.split("(")[0].split()[-1]
            assert name not in seen, (filename, name)
            seen.add(name)
            if filename.startswith("Compiled"):
                assert site["classification"] == "Compiled" and site["templates"], (name, site)
                methods[name] = site["bindingIds"]
            else:
                assert site["classification"] == "RuntimeExplicit", (name, site)
        assert seen == expected, (filename, seen ^ expected)
    return methods
