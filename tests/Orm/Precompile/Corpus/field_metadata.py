"""Generate executable declaration, name and metadata controls for the A01 source catalogue."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Build/Integrated"))
from registered_bindings import CASES as RETAINED_CASES


def integer(expression):
    return f"Sql.Select(Sql.Literal({expression})).Single(session)"


def boolean(expression):
    return integer(expression) + " ? 1 : 0"


def spelling(expression, expected):
    return f'Sql.Select(Sql.Literal({expression}, SqlTypes.Text)).Single(session) == "{expected}" ? 1 : 0'


def fields(binding):
    parameters = binding["Parameters"][1:]
    last = parameters[-1]["Type"]
    width = len(parameters)
    if last.startswith("System.Func"):
        width = 1 if "Func`2" in last else 2
        arguments = 'static field => "c1"' if width == 1 else 'static (field, index) => index == 0 ? "c1" : "c2"'
    else:
        sequence = last.endswith("[]") or "IEnumerable" in last
        width = 2 if sequence else width
        typed = "Korda.Orm.SqlName" in last
        names = [f'Sql.Name("c{i}")' if typed else f'"c{i}"' for i in range(1, width + 1)]
        arguments = ", ".join(names)
        if sequence:
            element = "SqlName" if typed else "string"
            arguments = f"new {element}[] {{ {arguments} }}"
            if "IEnumerable" in last:
                arguments = f"(System.Collections.Generic.IEnumerable<{element}>){arguments}"
    values = ", ".join(f'Sql.Literal({10+i}).As("v{i}")' for i in range(1, width + 1))
    prefix = f'Sql.Name("source_cte").Fields({arguments}).As(Sql.Select({values}))'
    terminal = f'Sql.With(new Cte[] {{ {prefix} }}).SelectFrom(Sql.Name("source_cte"), Sql.Select(Sql.One().As("c{width}")).Projection).Single(session)'
    return [(terminal, 10 + width, False)]


NAME = 'Sql.Name("outer", "middle", "leaf")'
PREDICATE_TYPES = {
    "IsInteger": "SqlTypes.Int32", "IsFloat": "SqlTypes.Float64", "IsNumeric": "SqlTypes.Decimal", "IsDecimal": "SqlTypes.Decimal",
    "IsBoolean": "SqlTypes.Boolean", "IsBinary": "SqlTypes.Binary", "IsString": "SqlTypes.Text", "IsDate": "SqlTypes.Date",
    "IsTime": "SqlTypes.Time", "IsTimestamp": "SqlTypes.Timestamp", "IsTimestampWithTimeZone": "SqlTypes.TimestampTz",
    "IsTimeWithTimeZone": "SqlTypes.OffsetTime", "IsTemporal": "SqlTypes.Date", "IsDateTime": "SqlTypes.Timestamp",
    "IsUuid": "SqlTypes.Uuid", "IsRowId": "SqlTypes.TupleId", "IsJson": "AdvancedTypeCatalog.Json", "IsXml": "SqlXml.Type",
    "HasLength": "SqlTypes.Text", "Nullable": "SqlTypes.NullableInt32",
}


def column_metadata(name, types):
    column = 'Sql.Column(Sql.Name("id"), SqlTypes.Int32)'
    text = 'Sql.Column(Sql.Name("v"), SqlTypes.Text)'
    generated = column + ".WithGeneratedAlwaysAs(Sql.Literal(9))"
    client = generated + ".WithGenerationLocation(SqlGenerationLocation.Client)"
    profiled = types[-1] == "Korda.Orm.SqlProfile"
    profile = "SqliteProfile.Create()" if profiled else ""
    if (len(types) == 3 and name in ("WithDefaultValue", "WithGeneratedAlwaysAs")) or name == "GetGeneratedAlwaysAsGenerator":
        if name == "WithDefaultValue":
            fixture = "RawDefault"
        elif name == "GetGeneratedAlwaysAsGenerator" or "SqlColumnGenerator" in types[1]:
            fixture = "GeneratedBuilder"
        else:
            fixture = "RawGenerated"
        _, setup, query, _ = RETAINED_CASES[fixture]
        return [("{ " + setup + " return " + query + ".Single(session) ? 1 : 0; }", 1, False)]
    if name in ("WithDefaultValue", "GetDefaultValue", "Defaulted"):
        argument = "3, SqlTypes.Int32" if len(types) == 3 else "Sql.Literal(3)"
        base = f"{column}.WithDefaultValue({argument})"
        value = base + (".GetDefaultValue() is not null" if name == "GetDefaultValue" else ".Defaulted()")
    elif name in ("WithGeneratedAlwaysAs", "GetGeneratedAlwaysAs", "Computed"):
        base = column + ".WithGeneratedAlwaysAs(9, SqlTypes.Int32)" if len(types) == 3 else generated
        value = base + (".GetGeneratedAlwaysAs() is not null" if name == "GetGeneratedAlwaysAs" else ".Computed()")
    elif name == "ComputedOnServer":
        value = f"{generated}.{name}({profile})"
    elif name.startswith("ComputedOnClient"):
        base = client + (".Stored()" if "Stored" in name else ".Virtual()" if "Virtual" in name else "")
        args = ["SqlGeneratorStatement.Insert"] if name.endswith("On") else []
        if profiled:
            args.append(profile)
        value = f"{base}.{name}({', '.join(args)})"
    elif name in ("WithGenerationLocation", "GetGenerationLocation"):
        value = f"{client}.GetGenerationLocation().HasValue"
    elif name in ("WithGenerationOption", "GetGenerationOption", "Stored", "Virtual"):
        position = name + "()" if name in ("Stored", "Virtual") else "WithGenerationOption(SqlGenerationOption.Stored)"
        value = f"{generated}.{position}.GetGenerationOption().HasValue"
    elif name in ("WithCharacterSet", "GetCharacterSet"):
        value = f'{text}.WithCharacterSet(Sql.CharacterSet("utf8")).GetCharacterSet() is not null'
    elif name in ("WithCollation", "GetCollation"):
        value = f'{text}.WithCollation(Sql.Collation("binary")).GetCollation() is not null'
    elif name in ("WithIdentityMode", "GetIdentityMode", "AutoIncrement", "GeneratedAlwaysAsIdentity", "GeneratedByDefaultAsIdentity", "Identity"):
        setter = name + "()" if name in ("AutoIncrement", "GeneratedAlwaysAsIdentity", "GeneratedByDefaultAsIdentity") else (
            "Identity(true)" if name == "Identity" else "WithIdentityMode(SqlIdentityMode.Always)")
        value = f"{column}.{setter}." + ("GetIdentityMode().HasValue" if name == "GetIdentityMode" else "Identity()")
    elif name in ("Hidden", "ReadOnly", "Redacted"):
        value = f"{column}.{name}(true).{name}()"
    elif name == "ReadOnlyInternal":
        value = f"{generated}.Stored().ReadOnlyInternal({profile})"
    else:
        return []
    return [(boolean(value), 1, False)]


def cases(row, binding):
    owner, name = binding["DeclaringType"].rsplit(".", 1)[-1], binding["MethodName"]
    p = binding["Parameters"]
    types = [parameter["Type"] for parameter in p]
    source = row["Signature"]
    if row["DeclaringType"] == "org.jooq.Name" and name == "Fields":
        return fields(binding)
    if owner in ("ColumnGeneration", "ColumnDataTypeModel", "DdlOperations") and types and types[0] == "Korda.Orm.SqlColumnDefinition":
        return column_metadata(name, types)
    if owner in ("ProjectionMetadata", "SqlRecordType`1"):
        items = 'Sql.Literal(19).As("a"), Sql.Literal(true).As("b")'
        record = f"Sql.RecordType({items})"
        query = f"Sql.Select({items}).Projection"
        arguments = types[1:] if owner == "ProjectionMetadata" else types
        argument = arguments[0] if arguments else None
        pick = {"System.String": '"b"', "System.Int32": "1", "Korda.Orm.SqlName": 'Sql.Name("b")',
                "Korda.Orm.IField": 'Sql.Literal(true).As("b")', "Korda.Orm.Field`1<!!1>": 'Sql.Literal(true).As("b")'}.get(argument)
        if owner == "SqlRecordType`1":
            if name == "Type":
                return [(spelling(f"{record}.Type({pick})!.Name", "Boolean"), 1, False)]
            if name == "Field":
                return [(boolean(f"{record}.Field<bool>({pick}) is not null"), 1, False)]
            if name == "Types":
                return [(spelling(record + ".Types()[1].Name", "Boolean"), 1, False)]
            if name in ("get_Fields", "FieldsIncludingHidden"):
                member = "Fields" if name == "get_Fields" else "FieldsIncludingHidden().Fields"
                return [(integer(f"{record}.{member}.Length"), 2, False)]
        if name in ("DataType", "Field"):
            if len(types) == 3:
                pick += ", SqlTypes.Boolean"
            member = ".Id.Value" if name == "DataType" else ".TypeDescriptor.Id.Value"
            return [(spelling(f"{query}.{name}({pick}){member}", "boolean"), 1, False)]
        if name == "IndexOf":
            return [(integer(f"{query}.IndexOf({pick})"), 1, False)]
        if name == "DataTypes":
            return [(spelling(query + ".DataTypes()[1].Id.Value", "boolean"), 1, False)]
        if name in ("FieldsRow", "FieldStream"):
            member = "FieldsRow().Degree" if name == "FieldsRow" else "FieldStream().Count()"
            return [(integer(query + "." + member), 2, False)]
        if name == "Fields":
            selected = {None: "", "System.Int32[]": "1, 0, 1", "System.String[]": '"b", "a", "b"',
                        "Korda.Orm.SqlName[]": 'Sql.Name("b"), Sql.Name("a"), Sql.Name("b")',
                        "Korda.Orm.IField[]": 'new IField[] { Sql.Literal(true).As("b"), Sql.Literal(19).As("a"), Sql.Literal(true).As("b") }'}[argument]
            selection = f"{query}.Fields({selected})"
            first, second = ("boolean", "int32") if selected else ("int32", "boolean")
            return [(integer(selection + ".Length"), 3 if selected else 2, False),
                    (spelling(selection + "[0].TypeDescriptor.Id.Value", first), 1, False),
                    (spelling(selection + "[1].TypeDescriptor.Id.Value", second), 1, False)]
    if name == "RecordType" and owner == "Sql":
        width = binding["GenericArity"] or 3
        values = ", ".join(f'Sql.Literal({i}).As("c{i}")' for i in range(width))
        if not binding["GenericArity"]:
            values = f"new IField[] {{ {values} }}"
            if "IEnumerable" in types[0]: values = "(System.Collections.Generic.IEnumerable<IField>)" + values
        return [(integer(f"Sql.RecordType({values}).FieldsIncludingHidden().Fields.Length"), width, False)]
    if name == "RowField" and owner == "Sql" and binding["GenericArity"]:
        width = binding["GenericArity"]
        values = ", ".join(f"Sql.Literal({10+i})" for i in range(1, width + 1))
        query = f'Sql.Select(Sql.Project<MetadataRow{width}>(Sql.RowField(Sql.Row({values})).As("Item"))).Single(session).Item.Value{width}'
        return [(query, 10+width, False)]
    if name == "Nullable" and types == ["Korda.Orm.SqlNullability"]:
        return [(boolean("SqlNullability.Nullable.Nullable()"), 1, False), (boolean("SqlNullability.NonNull.Nullable()"), 0, False)]
    if name in PREDICATE_TYPES and owner == "DataTypeOperations" and len(p) == 1:
        good = PREDICATE_TYPES[name]
        other = "SqlTypes.Text" if good != "SqlTypes.Text" else "SqlTypes.Int32"
        return [(boolean(good + "." + name + "()"), 1, False), (boolean(other + "." + name + "()"), 0, False)]
    if owner == "DataTypeOperations":
        if name in ("Length", "Precision", "Scale", "LengthDefined", "PrecisionDefined", "ScaleDefined"):
            column = "SqlTypes.Text.Length(17)" if name.startswith("Length") else "SqlTypes.Decimal.Precision(13, 4)"
            if len(p) > 1:
                column = {"Length":"SqlTypes.Text.Length(17)", "Precision":"SqlTypes.Decimal.Precision(13, 4)" if len(p)==3 else "SqlTypes.Decimal.Precision(13)",
                          "Scale":"SqlTypes.Decimal.Precision(13).Scale(4)"}[name]
            if name.endswith("Defined"):
                return [(boolean(column + "." + name + "()"), 1, False)]
            return [(integer(column + "." + name + "()"), {"Length":17,"Precision":13,"Scale":4}[name], False)]
    if row["DeclaringType"] == "org.jooq.Name":
        result = {
            "First": ("First()", "outer"), "Last": ("Last()", "leaf"), "Qualifier": ("Qualifier()!.Last()", "middle"),
            "UnqualifiedName": ("UnqualifiedName().First()", "leaf"), "QuotedName": ("QuotedName().Last()", "leaf"),
            "UnquotedName": ("UnquotedName().Last()", "leaf"), "GetName": ('GetName()[1]', "middle"), "Parts": ("Parts()[1].First()", "middle"),
        }
        if name in result:
            tail, expected = result[name]
            return [(spelling(NAME+"."+tail, expected),1,False)]
        if name in ("Qualified","QualifierQualified","Empty"):
            return [(boolean(NAME+"."+name+"()"), 0 if name=="Empty" else 1, False)]
        if name=="PartsCount": return [(integer(NAME+".PartsCount()"),3,False)]
        if name=="Append":
            arg = 'Sql.Name("part", "tail")' if types[-1].endswith("SqlName") else '"a.b"'
            return [(integer(f"{NAME}.Append({arg}).PartsCount()"), 5 if "Sql.Name" in arg else 4,False)]
        if name=="EqualsIgnoreCase":
            return [(boolean(f'{NAME}.EqualsIgnoreCase(Sql.Name("OUTER","MIDDLE","LEAF"))'),1,False),
                    (boolean(f'{NAME}.EqualsIgnoreCase(Sql.Name("outer.middle.leaf"))'),0,False)]
    if owner == "Sql" and name in ("Name","QuotedName","SystemName","UnquotedName"):
        if "nameParts" in source:
            args = 'Sql.Name("outer"), Sql.Name("inner")'
        elif "unqualifiedName" in source:
            args = '"solo"'
        elif "Collection" in source:
            args = '(System.Collections.Generic.IEnumerable<string>)new string[] {"outer","inner"}'
        else: args = '"outer","inner"'
        return [(integer(f"Sql.{name}({args}).PartsCount()"), 1 if "unqualifiedName" in source else 2, False)]
    qname = 'Sql.Name("space","chosen")'
    literal_name = '"chosen"' if types and types[0] == "System.String" else qname
    if owner == "Sql" and name in ("Catalog", "Schema", "CharacterSet", "Collation"):
        return [(spelling(f"Sql.{name}({literal_name}).GetName()", "chosen"), 1, False)]
    if owner == "Sql" and name in ("Domain", "Type", "Sequence"):
        generic = "<int>" if binding["GenericArity"] and len(p) == 1 else ""
        args = literal_name + (", SqlTypes.Int32" if len(p) == 2 else "")
        if name == "Domain": value = f"Sql.{name}{generic}({args}).GetName()"
        elif name == "Type": value = f"Sql.{name}{generic}({args}).Name.Last()"
        else:
            schema = f'Sql.Schema("s").WithContents(sequences: new ISqlSequenceDeclaration[] {{ Sql.Sequence{generic}({args}) }})'
            return [(boolean(schema + '.GetSequence("chosen") is not null'), 1, False)]
        return [(spelling(value, "chosen"), 1, False)]
    if owner == "Sql" and name == "Keyword": return [(spelling('Sql.Keyword("ORDER BY").Text', "ORDER BY"), 1, False)]
    if owner == "SqlNamedDeclaration":
        named = 'Sql.Named(Sql.Name("parent","child"),Sql.Comment("details"))'
        if row["DeclaringType"] == "org.jooq.CharacterSet": named = 'Sql.CharacterSet(Sql.Name("parent","child"))'
        parts = {"GetName": ("GetName()","child"), "GetQualifiedName": ("GetQualifiedName().First()","parent"),
                 "GetUnqualifiedName": ("GetUnqualifiedName().First()","child"), "GetComment": ("GetComment()","details"),
                 "GetCommentPart": ("GetCommentPart().Text","details"), "get_Comment": ("Comment.Text","details"),
                 "get_Name": ("Name.First()","parent")}
        if name in parts:
            part, expected = parts[name]
            return [(spelling(named + "." + part, expected), 1, False)]
    if owner == "SchemaMetadata" and name == "GetName":
        return [(spelling('Sql.Collation(Sql.Name("parent","child")).GetName()', "child"), 1, False)]
    if owner == "SqlCatalog":
        catalog = 'Sql.Catalog("c").WithSchemas(Sql.Schema("one"),Sql.Schema("two"))'
        if name == "SchemaStream": return [(integer(catalog+".SchemaStream().Count()"),2,False)]
        if name == "GetSchemas": return [(spelling(catalog+'.GetSchemas()[1].GetName()', "two"),1,False)]
        if name == "GetSchema":
            key = '"two"' if types == ["System.String"] else 'Sql.Name("two")'
            return [(spelling(catalog+f".GetSchema({key})!.GetName()", "two"),1,False)]
    if owner == "SqlSchema":
        schema = ('Sql.Schema("s").WithContents(domains: new SqlDomain[] {Sql.Domain("one"), Sql.Domain(Sql.Name("s","two"),SqlTypes.Int32)}, '
                  'sequences: new ISqlSequenceDeclaration[] {Sql.Sequence(Sql.Name("one")),Sql.Sequence<int>(Sql.Name("two"))})')
        if name in ("GetDomain", "GetSequence"):
            key = '"two"' if types == ["System.String"] else ('Sql.Name("s","two")' if name == "GetDomain" else 'Sql.Name("two")')
            if name == "GetDomain":
                return [(spelling(schema+f".GetDomain({key})!.GetName()", "two"),1,False)]
            return [(boolean(schema+f".GetSequence({key}) is not null"),1,False)]
        if name in ("DomainStream", "SequenceStream"): return [(integer(schema+"."+name+"().Count()"),2,False)]
        if name in ("GetDomains", "GetSequences"): return [(integer(schema+"."+name+"().Length"),2,False)]
    if name == "As" and owner in ("FieldOperations", "NamedFieldOperations"):
        other = types[-1]
        tail = { "System.String": '"target"', "Korda.Orm.SqlName": 'Sql.Name("target")',
                 "Korda.Orm.Field`1<!!1>": 'Sql.Literal(2).As("target")',
                 "System.Func`2<Korda.Orm.Field`1<!!0>,System.String>": 'static field => "target"' }.get(other)
        if tail is not None: return [(spelling(f"Sql.Literal(1).As({tail}).GetName()", "target"),1,False)]
    if name == "Collate" and owner == "FieldOperations":
        tail = {'System.String':'"chosen"', 'Korda.Orm.SqlName':'Sql.Name("chosen")', 'Korda.Orm.Collation':'Sql.Collation("chosen")'}[types[-1]]
        return [(spelling(f'Sql.Literal("value", SqlTypes.Text).Collate({tail}).GetCollation().GetName()', "chosen"),1,False)]
    if owner == "TableAliases" and name in ("GetAlias", "GetAliased"):
        body = 'Sql.Select(Sql.Literal(29).As("v")).AsTable("physical")'
        alias = f'TableAliases.As({body}, "label")'
        source = f'TableAliases.GetAliased({alias})' if name == "GetAliased" else f'TableAliases.As({body}, TableAliases.GetAlias({alias}))'
        return [(f'Sql.Select(Sql.Literal(11)).From({source}).Single(session)', 11, False)]
    if owner == "NamedFieldOperations":
        if name == "Comment":
            arg = '"text"' if types[-1] == "System.String" else 'Sql.Comment("text")'
            return [(spelling(f'Sql.Literal(1).Comment({arg}).GetComment()', "text"),1,False)]
        expressions = {
            "GetAlias": ('Sql.Literal(1).As("child").GetAlias().Last()', "child"),
            "GetAliased": ('Sql.Literal(1).As("first").As("child").GetAliased().GetName()', "first"),
            "GetName": ('Sql.Literal(1).As("field_name").GetName()', "field_name"),
            "GetComment": ('Sql.Literal(1).Comment("text").GetComment()', "text"),
            "GetCollation": ('Sql.Literal("value",SqlTypes.Text).Collate(Sql.Name("collation")).GetCollation().GetName()', "collation"),
            "GetCollatedField": ('Sql.Literal("value",SqlTypes.Text).As("source").Collate(Sql.Name("collation")).GetCollatedField().GetAlias().Last()', "source"),
            "Field": ('Sql.Literal(17).As("value").Field(Sql.Select(Sql.Literal(17).As("value")).Projection).GetName()', "value"),
        }
        if name in expressions: return [(spelling(*expressions[name]),1,False)]
    if owner == "NameOperations" and name in ("As", "AsMaterialized", "AsNotMaterialized") and types[-1].startswith("Korda.Orm.Query"):
        clause = f'Sql.Name("declared").{name}(Sql.Select(Sql.Literal(37).As("v")))'
        return [(f'Sql.With(new Cte[] {{ {clause} }}).SelectFrom(Sql.Name("declared"),Sql.Select(Sql.One().As("v")).Projection).Single(session)',37,name!="As")]
    return []


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/A01.json").read_bytes())
    manifest, groups, dtos = [], defaultdict(list), defaultdict(set)
    for row in catalog["Signatures"]:
        for index, binding in enumerate(row["CSharpMethods"]):
            for control, (query, expected, hint) in enumerate(cases(row, binding)):
                group = "FieldMetadata" + f"{len(manifest) // 30:02}"
                method = "Verify" + row["DeclaringType"].split(".")[-1] + row["Id"].rsplit(".", 1)[-1] + f"{index}x{control}"
                groups[group].append((method, query, expected, hint))
                manifest.append(dict(group=group, method=method, source=row["Id"], symbol=documentation_id(binding)))
                if binding["MethodName"] == "RowField": dtos[group].add(binding["GenericArity"])
    covered = {(entry["source"], entry["symbol"]) for entry in manifest}
    sources = {source for source, _ in covered}
    expected = {(row["Id"], documentation_id(binding)) for row in catalog["Signatures"] if row["Id"] in sources for binding in row["CSharpMethods"]}
    if covered != expected or len(sources) != 297:
        raise ValueError("Each of the 297 pinned A01 declarations requires every registered CLR overload.")
    write_groups(directory, groups, "Compare the ordinary metadata result on the same provider.")
    for group in groups:
        path = directory / (group + ".cs")
        path.write_text("using System; using System.Linq;\n" + path.read_text())
    for group, degrees in dtos.items():
        with (directory / (group + ".cs")).open("a") as f:
            for width in sorted(degrees):
                fields = ",".join(["int"] * width)
                print(f"public sealed record MetadataRow{width}([property: DbNested(ResultMemberKind.RequiredRow)] Row<{fields}> Item);", file=f)
    (directory / "field-metadata.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
