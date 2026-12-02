"""Exercise source-declared tables, keys and schema metadata in a Native AOT consumer."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from field_metadata import boolean, integer, spelling, cases as earlier_case
from cte_degrees import write_groups
from scalar_operators import documentation_id
from schema_members import TABLE, INDEX, LABELS, EMBEDDED
from registered_bindings import CASES
from record_navigation import SETUP as NAVIGATION, CASES as NAVIGATION_QUERIES

KEYS = TABLE + """
var row = Sql.TableRow(table, Sql.Select(id, tag).Projection);
var pk = Sql.PrimaryKey(id).WithName(Sql.Name("pk"));
var uk = Sql.Unique((System.Collections.Generic.IEnumerable<IField>)new IField[] {tag}).WithName(Sql.Name("uk")).WithEnforced(false);
var info = row.Describe(constraints: new[] {pk,uk}, identity: id, recordVersion: tag, comment: "retained");
var schema = Sql.Schema("tenant").WithContents(tables: new[]{info});"""
FOREIGN = """
var parent = Table.Define(Sql.Name("parent")); var child = Table.Define(Sql.Name("child"));
var pk = parent.Column("id",SqlTypes.Int32); var fk = child.Column("link",SqlTypes.Int32);
var pr = Sql.TableRow(parent,Sql.SelectDynamic(pk).Projection);
var cr = Sql.TableRow(child,Sql.SelectDynamic(fk).Projection);
var key = Sql.Constraint(Sql.Name("fk"),Sql.ForeignKey((System.Collections.Generic.IEnumerable<IField>)new IField[]{fk})
    .References(parent, (System.Collections.Generic.IEnumerable<IField>)new IField[]{pk})).OnUpdateCascade().OnDeleteSetNull();
var parentInfo = pr.Describe(new[]{Sql.PrimaryKey(pk)});
var childInfo = cr.Describe(new[]{key,Sql.Unique(fk)});
var schema = Sql.Schema("s").WithContents(tables: new[]{childInfo,parentInfo});"""


def sample(setup, expr, expected):
    if isinstance(expected, bool):
        terminal, value = boolean(expr), int(expected)
    elif isinstance(expected, str):
        terminal, value = spelling(expr, expected), 1
    else:
        terminal, value = integer(expr), expected
    return [("{ " + setup + "\n return " + terminal + "; }", value, False)]


def lookup(types, name):
    if not types:
        return ""
    return f'Sql.Name("{name}")' if types[0] == "Korda.Orm.SqlName" else f'"{name}"'


def reused(fixture):
    carrier, setup, query, expected = CASES[fixture]
    comparison = "" if carrier == "bool" and expected == "true" else f" == {expected}"
    return [("{ " + setup + "\n return " + query + ".Single(session)" + comparison + " ? 1 : 0; }", 1, False)]


def types_cases(owner, name, types):
    profile = "SqliteProfile.Create()"
    if owner in ("DialectDataTypes", "DialectDataType`1"):
        if name == "GetDialect":
            if types:
                return sample("", "SqlTypes.Int32.GetDialect() is null", True)
            return sample("", "(int)SqlTypes.Int32.GetDataType(SqliteProfile.Create()).GetDialect()", 1)
        if name == "GetDataType":
            source = "Sql.Literal(19)" if types[0].startswith("Korda.Orm.Field") else "SqlTypes.Int32"
            return sample("", f"(int){source}.GetDataType({profile}).GetDialect()", 1)
        if name == "GetSqlDataType":
            head = "SqlTypes.Int32" if types else "SqlTypes.Int32.GetDataType(SqliteProfile.Create())"
            return sample("", head + ".GetSqlDataType()!.GetTypeName()", "INTEGER")
        if name in ("GetTypeName", "GetDdlTypeName", "GetCastTypeName"):
            if not types:
                head, args = f"SqlTypes.Int32.GetDataType({profile})", ""
            else:
                head, args = "SqlTypes.Int32", profile if len(types) == 2 else ""
            return sample("", f"{head}.{name}({args})", "INTEGER")
    if owner == "LogicalDataTypes":
        if name == "AsEnumDataType":
            return reused("RegisteredEnumType")
        if name == "GetDomain":
            return reused("RetainedDomain")
        calls = {"GetRecordType": ("SqlTypes.Int32.GetRecordType() is null", True),
                 "GetRow": ('Sql.RecordType(Sql.Literal(5),Sql.Literal(true)).GetRow().Degree', 2),
                 "AsNullable": ("SqlTypes.Int32.AsNullable().Nullable()", True),
                 "AsNotNull": ("SqlTypes.NullableInt32.AsNotNull().Nullable()", False),
                 "AsNullableReference": ("SqlTypes.Text.AsNullableReference().Nullable()", True),
                 "AsNotNullReference": ("SqlTypes.NullableText.AsNotNullReference().Nullable()", False),
                 "WithNullable": ("SqlTypes.Int32.WithNullable(true, SqlTypes.NullableInt32).Nullable()", True),
                 "WithNullability": ("SqlTypes.NullableInt32.WithNullability(SqlNullability.NonNull,SqlTypes.Int32).Nullable()", False),
                 "GetSqlTypeCode": ("SqlTypes.Int32.GetSqlTypeCode(" + (profile if len(types) == 2 else "") + ")", 4)}
        if name in calls:
            return sample("", *calls[name])
    if owner == "EmbeddableTypes" and name == "IsEmbeddable":
        return sample(EMBEDDED, "embedded.IsEmbeddable()", True) if "Embeddable" in types[0] else sample("", "SqlTypes.Int32.IsEmbeddable()", False)
    if owner == "Sql" and name == "GetDataType":
        if types:
            return sample("", "Sql.GetDataType(Sql.Literal(true)).IsBoolean()", True)
        return sample("", "Sql.GetDataType<int>().IsInteger()", True)
    if owner == "TypedBindings":
        compound = len(types) == 2
        if name == "GetBinding":
            return reused("ReadConverted" if compound else "ReadIdentity")
        if name == "GetConverter":
            return reused("ConversionFrom" if compound else "NullablePolicy")
    if owner == "DataTypeOperations":
        if name == "NullabilityOf":
            return sample("", "DataTypeOperations.NullabilityOf(true).Nullable()", True)
        if name in ("GetFromType", "GetToType") and types[0].startswith("Korda.Orm.StaticConversion"):
            return reused("ConversionFrom" if name == "GetFromType" else "ConversionTo")
        if name in ("GetArrayBaseDataType", "GetArrayBaseType"):
            head = "SqlTypes.Int32.Array()" if "SqlArrayType" in types[0] else "SqlTypes.Int32"
            suffix, expected = (".Id.Value","int32") if name.endswith("DataType") else (".Name","Int32")
            return sample("", f"{head}.{name}(){suffix}", expected)
        if name == "GetCarrierType":
            head = "Sql.Literal(true)" if types[0].startswith("Korda.Orm.Field") else "SqlTypes.Boolean"
            return sample("", head + ".GetCarrierType().Name", "Boolean")
        declared = {"HasFixedLength": [("char","string"),("nchar","string")],
                    "IsNString": [("nchar","string"),("nvarchar","string"),("longnvarchar","string"),("nclob","string")],
                    "IsLob": [("blob","byte[]"),("clob","string"),("nclob","string")],
                    "IsOther": [("other","object")], "IsSpatial": [("geometry","SqlGeometry"),("geography","SqlGeography")]}
        if name in declared:
            controls = []
            for sql, carrier in declared[name]:
                definition = f'SqlTypes.Define<{carrier}>(new(new("{sql}"),typeof({carrier}),SqlNullability.NonNull,new()))'
                controls += sample("", f"{definition}.{name}()", True)
            return controls + sample("", f"SqlTypes.Int32.{name}()", False)
        if name == "IsAssociativeArray":
            return sample("", "SqlTypes.Int32.IsAssociativeArray()", False) + sample("", "SqlTypes.Int32.Array().Type.IsAssociativeArray()", False)
        if name == "IsMultiset":
            return sample("", 'Sql.MultisetAgg(new IField[]{Sql.Literal(1).As("id")}).GetDataType().IsMultiset()', True) + sample("", "SqlTypes.Int32.IsMultiset()", False)
        if name == "IsEnum":
            return sample(CASES["RegisteredEnumType"][1], "declaration.AsEnumDataType().IsEnum()", True)
        if name in ("IsQualifiedRecord", "IsRecord", "IsUdt", "IsUdtRecord"):
            return sample('var composite = Sql.Composite<int>(Sql.Name("tenant","address"), static n => n, Sql.CompositeAttribute("id",SqlTypes.Int32));', "composite.Type." + name + "()", True)
        calls = {"GetDataType": ("Sql.Literal(true).GetDataType().IsBoolean()",True),
                 "Array": ("SqlTypes.Int32.Array().Element.IsInteger()", True),
                 "GetArrayComponentDataType": ("SqlTypes.Text.Length(7).Array().GetArrayComponentDataType().Length()",7),
                 "GetArrayComponentType": ("SqlTypes.Int32.Array().GetArrayComponentType().Name","Int32"),
                 "GetArrayType": ("SqlTypes.Int32.GetArrayType().Name","SqlArray`1"),
                 "GetFromType": ("SqlTypes.Int32.GetFromType().Name","Int32"),
                 "GetToType": ("SqlTypes.Text.GetToType().Name","String"),
                 "Nullability": ("SqlTypes.NullableInt32.Nullability().Nullable()", True),
                 "IsInterval": ("SqlTypes.DayToSecond.IsInterval()", True),
                 "HasPrecision": ("SqlTypes.Decimal.HasPrecision()", True),
                 "HasScale": ("SqlTypes.Decimal.HasScale()", True),
                 "IsArray": ("SqlTypes.Int32.Array().Type.IsArray()", True)}
        if name in calls:
            return sample("", *calls[name])
    return []


def cases(row, method):
    owner = method["DeclaringType"].split(".")[-1]
    java = row["DeclaringType"].split(".")[-1]
    name = method["MethodName"]
    types = [p["Type"] for p in method["Parameters"]]
    typed = types_cases(owner, name, types)
    if typed:
        return typed
    if java == "Name" and name in ("Equals", "CompareTo", "Quoted"):
        if name == "Quoted":
            return sample("", '(int)Sql.QuotedName("quoted").Quoted()', 1)
        if name == "Equals":
            return sample("", 'Sql.Name("a", "leaf").Equals(Sql.Name("a","leaf"))', True)
        if name == "CompareTo":
            return sample("", 'Sql.Name("a").CompareTo(Sql.Name("a"))', 0)
    if owner in ("ForeignKeyNavigation", "SqlRecordReference`2"):
        if owner == "ForeignKeyNavigation":
            scenario = "RecordSetChildren" if java == "Result" and name == "Children" else "Record" + name
        elif name == "Parent":
            scenario = "SingleParent"
        elif types[0].endswith("[]"):
            scenario = "Array" + name
        elif types[0].startswith("System.Collections.Generic.IEnumerable"):
            scenario = "Enumerable" + name
        else:
            scenario = "Single" + name
        table, _ = NAVIGATION_QUERIES[scenario]
        expected = {"SingleParent":1, "SingleChildren":2, "ArrayParents":2, "ArrayChildren":3,
                    "EnumerableParents":2, "EnumerableChildren":3, "RecordParent":1, "RecordParents":2,
                    "RecordChildren":2, "RecordSetChildren":3}[scenario]
        return [("{ var values = NavigationValues; " + NAVIGATION + "\n return checked((int)Sql.Select(Sql.Count()).From(" + table + ").Single(session)); }", expected, False)]
    if owner == "Sql" and name == "RowField" and not method["GenericArity"]:
        first = 'Sql.Literal(31).As("number")'
        last = 'Sql.Literal((string?)null, SqlTypes.NullableText).As("tag")'
        middle = 'Sql.Literal(true).As("flag")'
        def position(fields, check):
            row = "Sql.RowField(Sql.Row(new IField[] {" + ", ".join(fields) + '})).As("Item")'
            query = 'Sql.Select(Sql.Project<VariableFieldEnvelope>(Sql.Literal(81).As("Header"), ' + row + ',Sql.Literal(99).As("Trailer"))).Single(session)'
            return "{ var result = " + query + "; return result.Header == 81 && result.Trailer == 99 && " + check + " ? 1 : 0; }", 1, False
        return [position([first], 'result.Item.Cells.Length == 1 && result.Item.Get("number",SqlTypes.Int32) == 31'),
                position([first, middle, last], 'result.Item.Cells.Length == 3 && result.Item.Get(0,SqlTypes.Int32) == 31 && result.Item.Get("flag",SqlTypes.Boolean) && result.Item.Get("tag",SqlTypes.NullableText) is null')]
    if owner == "QueryFieldMetadata":
        field = 'Sql.Literal("value", SqlTypes.Text)' if name == "AsReferenceField" else "Sql.Literal((int?)3)" if "System.Nullable" in types[0] else "Sql.Literal(3)"
        tail = "" if len(types) == 1 else ', "alias"' if types[1] == "System.String" else ', static f => "alias"'
        selected = f"QueryFieldMetadata.{name}(Sql.Select({field}){tail})"
        return [(f"Sql.Select(Sql.One()).Where({selected}.IsNotNull()).Single(session)", 1, False)]
    if owner == "NameOperations" and name == "As" and java == "Name":
        term = 'Sql.Name("w").As(Sql.Window().OrderBy(Sql.One().Desc()))' if len(types) == 2 else 'Sql.Name("w").As()'
        return [(f'(int)Sql.Select(Sql.RowNumber().Over("w")).Window({term}).Single(session)', 1, False)]
    if owner == "Sql" and name in ("NoField", "NoFieldReference"):
        generic = ""
        if not types:
            generic = "<string>" if name == "NoFieldReference" else "<int>" if method["GenericArity"] else ""
            argument = ""
        elif types[0].startswith("Korda.Orm.Field"):
            argument = 'Sql.Literal("v",SqlTypes.Text)' if name == "NoFieldReference" else (
                "Sql.NoField<int>()" if "System.Nullable" in types[0] else "Sql.Literal(12)")
        else:
            argument = "SqlTypes.Text" if name == "NoFieldReference" else (
                "SqlTypes.NullableInt32" if "System.Nullable" in types[0] else "SqlTypes.Int32")
        return sample("", f"Sql.{name}{generic}({argument}).GetDataType().Nullable()", True)
    if owner == "Sql" and name == "NoPath":
        return [("Sql.Select(Sql.Literal(7)).From(Sql.NoPath()).Single(session)", 7, False)]
    if owner == "Sql" and name == "Field":
        if types[0] == "Korda.Orm.Condition":
            return [("Sql.Select(Sql.Field(Sql.True())).Single(session) == true ? 1 : 0", 1, False)]
        if types[0].startswith("Korda.Orm.Field"):
            if len(types) == 1:
                return [("Sql.Select(Sql.Field(Sql.Literal(7))).Single(session)", 7, False)]
            items = "new Field<int>[] {Sql.Literal(1),Sql.Literal(2)}" if "Korda.Orm.Field" in types[1] else "new int[]{1,2}"
            return [(f"Sql.Select(Sql.Field(Sql.Literal(2),{items})).Single(session)", 2, False)]
        if types[0] == "Korda.Orm.SqlName":
            scope = 'new IField[] {table.Column("id", SqlTypes.Int32), table.Column("tag", SqlTypes.NullableInt32)}'
            if len(types) == 2:
                field = f'Sql.Field<int>(Sql.Name("id"), {scope})' if method["GenericArity"] else (
                    f'Sql.Field<int>(Sql.Name("id"),new IField[] {{Sql.Field(Sql.Name("schema_member_rows","id"), {scope})}})')
            else:
                comment = ',Sql.Comment("stored")' if len(types) == 4 else ""
                field = f'Sql.Field(Sql.Name("id"),SqlTypes.Int32{comment},{scope})'
            return [('{ var table = Table.Define(Sql.Name("schema_member_rows")); ' + f"return Sql.Select({field}).From(table).Single(session); }}", 27, False)]
    if owner == "DdlModel" and java == "Index":
        index = 'Sql.CreateUniqueIndex("ix").On(table,new IField[]{id}).Where(Sql.True())'
        if row["OperationId"] == "metadata.index.model-table":
            index = 'Sql.CreateIndex("dst").On(table,new IField[]{id}).WithTable(new SqlInlineIndex(' + index + ').Index.GetTable()!)'
        else:
            index = 'new SqlInlineIndex(' + index + ').Index'
        suffix, expected = {"GetOn":(".GetOn().Length",1),"GetUnique":(".GetUnique()",True),
                            "GetWhere":(".GetWhere() is not null",True),"GetTable":(".GetTable() is not null",True)}[name]
        return sample(TABLE, index + suffix, expected)
    if owner == "SqlSchema":
        if name == "GetCatalog":
            return sample("", 'Sql.Schema(Sql.Name("catalog","schema")).GetCatalog()!.GetName()', "catalog")
        if name in ("GetUdt", "GetUdts", "GetIndexes", "UdtStream", "IndexStream"):
            key = lookup(types, "item" if name=="GetUdt" else "ix")
            if types and types[0] == "Korda.Orm.SqlName":
                key = 'Sql.Name("tenant","' + ("item" if name == "GetUdt" else "ix") + '")'
            expr = f"schema.{name}({key})"
            if name == "GetUdt":
                return sample(INDEX, expr + " is not null", True)
            length = 2 if name in ("GetIndexes", "IndexStream") and "Sql.Name" not in key else 1
            return sample(INDEX, expr + (".Count()" if name.endswith("Stream") else ".Length"), length)
        if name in ("GetTables", "TableStream", "GetTable", "GetPrimaryKeys", "GetUniqueKeys", "UniqueKeyStream", "PrimaryKeyStream"):
            key = lookup(types, "pk" if "Primary" in name else "uk" if "Unique" in name else "schema_member_rows")
            expr = f"schema.{name}({key})"
            if name == "GetTable":
                return sample(KEYS, expr + "!.GetComment()", "retained")
            length = 2 if name in ("GetUniqueKeys", "UniqueKeyStream") and not types else 1
            return sample(KEYS, expr + (".Count()" if name.endswith("Stream") else ".Length"), length)
        if name in ("GetForeignKeys", "ForeignKeyStream"):
            key = lookup(types, "fk")
            return sample(FOREIGN, f"schema.{name}({key})" + (".Count()" if "Stream" in name else ".Length"), 1)
    if owner == "SqlTableMetadata":
        items = {"get_Identity": ("info.Identity is not null", True),
                 "get_RecordVersion": ("info.RecordVersion!.TypeDescriptor.Id.Value", "int32"),
                 "get_RecordTimestamp": ("info.RecordTimestamp is null", True), "get_RecordType": ("info.RecordType.Fields.Length", 2),
                 "GetPrimaryKey": ("info.GetPrimaryKey()!.IsPrimary()", True), "GetKeys": ("info.GetKeys().Length", 2),
                 "GetUniqueKeys": ("info.GetUniqueKeys().Length", 1), "get_Options": ("info.Options.Select is null", True),
                 "GetTableType": ("(int)info.GetTableType()", 0)}
        if name in items:
            return sample(KEYS, *items[name])
        if name in ("GetChecks", "GetIndexes"):
            return sample(INDEX, f"info.{name}().Length", 2)
        if name in ("GetReferences", "GetReferencesFrom", "GetReferencesTo"):
            table, arg = ("parentInfo", "childInfo") if name == "GetReferencesFrom" else ("childInfo", "parent" if name == "GetReferencesTo" else "")
            return sample(FOREIGN, f"{table}.{name}({arg}).Length", 1)
    if owner == "SqlConstraintMetadata":
        if java == "Check":
            member = {"get_Constraint":".Constraint is not null", "Enforced":".Enforced()", "Condition":".Condition() is not null", "GetTable":".GetTable() is not null"}[name]
            return sample(INDEX, "info.GetChecks()[1]" + member, True)
        if java in ("Key", "UniqueKey") and name != "GetReferences":
            member, expected = {"get_Constraint":(".Constraint is not null", True), "Enforced":(".Enforced()", False),
                "GetFields":(".GetFields().Length", 1), "GetFieldsArray":(".GetFieldsArray().Length", 1),
                "GetTable":(".GetTable() is not null", True), "Nullable":(".Nullable()", True), "IsPrimary":(".IsPrimary()", False)}[name]
            return sample(KEYS, "info.GetUniqueKeys()[0]" + member, expected)
        if name == "GetReferences":
            return sample(FOREIGN, "parentInfo.GetPrimaryKey()!.GetReferences(schema).Length", 1)
        fk = "childInfo.GetReferences()[0]"
        members = {"GetDeleteRule":(".GetDeleteRule()!.Value",3),
                   "GetUpdateRule":(".GetUpdateRule()!.Value",2),
                   "GetInverseKey":(".GetInverseKey().GetForeignKeyFields().Length",1),
                   "GetKey":(".GetKey(parentInfo).IsPrimary()",True),
                   "GetKeyFields":(".GetKeyFields(parentInfo).Length",1), "GetKeyFieldsArray":(".GetKeyFieldsArray(parentInfo).Length",1),
                   "Unique":(".Unique()",True)}
        if name in members:
            member, expected = members[name]
            return sample(FOREIGN, ("(int)" if name in ("GetDeleteRule", "GetUpdateRule") else "") + fk + member, expected)
    if owner == "JoinOperations" and name == "Inverse":
        return sample(FOREIGN, "key.Inverse().GetForeignKeyFieldsArray().Length", 1)
    if owner in ("SqlIdentity", "TableIdentity`1"):
        value = "info.Identity!" if owner == "SqlIdentity" else "table.Identity(id)"
        return sample(KEYS, value + (".Field.TypeDescriptor.Id.Value" if name == "get_Field" else ".Table is not null"), "int32" if name == "get_Field" else True)
    if owner in ("SqlEnumLabel`1", "SqlEnumLabels`1"):
        expr, expected = {"get_Literal":('.Literal', "HIGH"), "GetName":(".GetName()!", "status"),
                          "GetCatalog":(".GetCatalog() is null", True), "GetSchema":(".GetSchema()!.GetName()", "tenant"),
                          "LookupLiteral":(".Value == LocalStatus.End", True)}[name]
        return sample(LABELS, 'labels.LookupLiteral("HIGH")!' + expr, expected)
    if owner == "SchemaMetadata" and name in ("GetSchema", "GetCatalog"):
        return sample("", 'Sql.Domain(Sql.Name("cat","schema","item")).' + name + "()!.GetName()", "cat" if name == "GetCatalog" else "schema")
    if owner == "SchemaMetadata" and name == "GetTable":
        return sample(TABLE, "id.GetTable() is not null", True)
    if owner == "SqlDomain" and name == "GetChecks":
        return sample("", 'Sql.Domain("amount", SqlTypes.Int32).GetChecks().Length', 0)
    if java in ("Asterisk", "QualifiedAsterisk") or owner == "AsteriskOperations":
        star = "table.Asterisk(id, tag)" if java in ("QualifiedAsterisk","Table") else "Sql.Asterisk(id,tag)"
        if name == "get_Qualifier":
            return sample(TABLE, star + ".Qualifier is not null", True)
        choices = {"System.String[]": '"tag"', "Korda.Orm.SqlName[]": 'Sql.Name("tag")', "Korda.Orm.IField[]":"new IField[]{tag}"}
        arg = choices.get(types[0] if types else "", "(System.Collections.Generic.IEnumerable<IField>)new IField[]{tag}")
        if name == "get_ExcludedFields":
            return sample(TABLE, star + '.Except("tag").ExcludedFields.Length', 1)
        if name == "Except":
            return sample(TABLE, f"{star}.Except({arg}).Fields.Length", 1)
        if name == "Asterisk":
            return sample(TABLE, star + ".HasKnownShape", True)
    if owner == "Sql" and name == "Asterisk":
        return sample(TABLE, ("Sql.Asterisk(id,tag)" if types else "Sql.Asterisk()") + ".HasKnownShape", bool(types))
    return []


def requires_receiver_operation(row, method):
    return (row["DeclaringType"] == "org.jooq.Index" or
            method["DeclaringType"] == "Korda.Orm.SqlConstraintMetadata" and
            method["MethodName"] in ("get_Constraint", "Enforced", "GetTable"))


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    root = Path(__file__).resolve().parents[4]
    family = json.loads((root / "src/Orm/Language/Catalog/operations/A01.json").read_bytes())
    manifest, groups = [], defaultdict(list)
    for row in family["Signatures"]:
        if not row["CSharpMethods"] or any(earlier_case(row, method) for method in row["CSharpMethods"]):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            for control, (query, expected, hint) in enumerate(cases(row, method)):
                group = f"RelationalMetadata{len(manifest)//20:02}"
                identifier = "Verify" + row["DeclaringType"].split(".")[-1] + row["Id"].rsplit(".",1)[-1] + f"{index}x{control}"
                groups[group].append((identifier, query, expected, hint))
                entry = dict(group=group, method=identifier, source=row["Id"], symbol=documentation_id(method))
                if requires_receiver_operation(row, method):
                    entry["selectedOperation"] = row["OperationId"]
                manifest.append(entry)
    represented = {(entry["source"], entry["symbol"]) for entry in manifest}
    expected = {(row["Id"], documentation_id(method)) for row in family["Signatures"] for method in row["CSharpMethods"]
                if row["Disposition"] != "non-language" and not any(earlier_case(row, mapped) for mapped in row["CSharpMethods"])}
    if represented != expected or len({source for source, _ in represented}) != 176:
        raise ValueError("Every mapped CLR signature for the remaining 176 A01 declarations requires an executable control.")
    write_groups(directory, groups, "Compare ordinary and static table metadata on the same provider.")
    for group in groups:
        path = directory / (group + ".cs")
        text = "using System; using System.Linq; using System.Collections.Generic;\n" + path.read_text().replace("LocalStatus", group + "Status")
        if "VariableFieldEnvelope" in text:
            name = group + "VariableFieldEnvelope"
            text = text.replace("VariableFieldEnvelope", name)
            text += f"public sealed record {name}(int Header, [property: DbNested(ResultMemberKind.RequiredRow)] DynamicRecord Item, int Trailer);\n"
        if "NavigationValues" in text:
            text = text.replace("var values = NavigationValues;", f"var values = {group}Controls.NavigationValues;")
            anchor = f"internal static class {group}Controls\n{{"
            text = text.replace(anchor, anchor + "\n    internal static DynamicRecord[] NavigationValues { get; set; } = [];")
        if group + "Status" in text:
            text += "internal enum " + group + "Status : long { Start = -3, End = long.MaxValue }\n"
        path.write_text(text)
    (directory / "relational-metadata.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
