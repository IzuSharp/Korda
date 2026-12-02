"""Exercise pinned value factories, cast operands and ordered result projection coercions."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

# A fixed witness on each overload lets Roslyn bind the original C# declaration independently.
VALUES = {
    "Boolean": ("bool", "true"), "Byte": ("byte", "(byte)17"), "SByte": ("sbyte", "(sbyte)-17"),
    "Int16": ("short", "(short)-127"), "Int32": ("int", "127"), "Int64": ("long", "127L"),
    "UInt16": ("ushort", "(ushort)127"), "UInt32": ("uint", "127U"), "UInt64": ("ulong", "127UL"),
    "Single": ("float", "3.25f"), "Double": ("double", "-3.25d"), "Decimal": ("decimal", "9.25m"),
    "BigInteger": ("System.Numerics.BigInteger", "new System.Numerics.BigInteger(31)"),
    "String": ("string", '"alpha"'), "Char": ("char", "'X'"), "Byte[]": ("byte[]", "new byte[]{0,31,255}"),
    "DateOnly": ("DateOnly", "new DateOnly(2024,3,17)"), "TimeOnly": ("TimeOnly", "new TimeOnly(13,27,5)"),
    "DateTime": ("DateTime", "new DateTime(2024,3,17,13,27,5,DateTimeKind.Unspecified)"),
    "DateTimeOffset": ("DateTimeOffset", "new DateTimeOffset(2024,3,17,13,27,5,TimeSpan.Zero)"),
    "SqlOffsetTime": ("SqlOffsetTime", "new SqlOffsetTime(54000000000000L,3600)"),
    "Guid": ("Guid", 'new Guid("2b77e000-bfc7-4a84-9ff0-1b66cec060ce")'),
    "JsonText": ("JsonText", 'JsonText.Parse("53")'), "JsonbText": ("JsonbText", 'JsonbText.Parse("53")'),
    "SqlXml": ("SqlXml", 'SqlXml.ValueOf("<r/>")'),
}
CONVERSION = 'StaticConversion<int,int>.Create("fixed",SqlTypes.Int32,SqlTypes.Int32,static n=>n-1,static n=>n+1)'


def compare(field, expected, *, tail=None):
    test = tail or f"got == {expected}"
    return f"{{ var got = Sql.Select({field}).Single(session); return {test} ? 1 : 0; }}", 1, "Scalar"


PROFILES = ("PostgreSql", "Sqlite", "MySql", "MariaDb")


def parameters(method, types):
    if method["ReturnType"].startswith("Korda.Orm.Field"):
        return [compare('Sql.Param<int>("source_value", 37)', "37")]
    args = []
    for parameter in types:
        if parameter == "System.String":
            args.append('"source_value"')
        elif parameter.startswith("Korda.Orm.SqlType"):
            args.append("SqlTypes.Int32")
        elif parameter.startswith("Korda.Orm.Field"):
            args.append("Sql.Literal(9)")
        else:
            raise ValueError(parameter)
    factory = f"Sql.Param<int>({', '.join(args)})"
    return [("{ var slot = " + factory + "; return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), " +
             profile + "Profile.Create(" + ("0" if profile in ("MySql", "MariaDb") else "") +
             ")).Bind(ParameterValues.Empty.With(slot, 37)).Single(session); }", 37, profile) for profile in PROFILES]


def typed_default(types):
    argument = "<int>()" if not types else "(score)" if types[0].startswith("Korda.Orm.Field") else "(SqlTypes.Int32)"
    setup = 'var data=Table.Define(Sql.Name("value_defaults")); var score=data.Column("score",SqlTypes.Int32);'
    return [("{ " + setup + " return Sql.InsertInto(data).Set(score,Sql.DefaultValue" + argument +
             ").AsInsert().Execute(session); }", 1, "Default")]


def atoms(row, method, types):
    name = method["MethodName"]
    if method["DeclaringType"].endswith(".ParameterOperations"):
        if name in ("WithValue", "WithConvertedValue"):
            return [compare("Sql.Value(2)." + name + ("(9)" if name == "WithValue" else f"(8,{CONVERSION})"), "9")]
        source = 'Sql.Param<int>("n")' if types[0].startswith("Korda.Orm.Param") else 'Sql.Literal(3)'
        expr = source + "." + name + "()"
        if name == "GetParamName":
            return [compare(f"Sql.Literal({expr},SqlTypes.NullableText)", '"n"' if "Param" in types[0] else "null")]
        if name == "GetParamMode":
            return [compare("Sql.Literal((int)" + expr + ")", "(int)RoutineParameterMode.Input")]
        if name == "GetParamType":
            return [compare("Sql.Literal((int)" + expr + ")", "(int)SqlParameterKind." + ("Named" if "Param" in types[0] else "Inlined"))]
        if name == "IsInline":
            return [compare("Sql.Literal(" + expr + ")", "true")]
    if name == "Param":
        return parameters(method, types)
    if name == "DefaultValue":
        return typed_default(types)
    if row["OperationId"] == "atom.a02.domainValue":
        value = "Sql.Value(SqlTypes.Int32)" if types else "Sql.Value<int>()"
        return [('{ return Sql.CreateDomain("value_source_domain").As(SqlTypes.Int32).Constraints(Sql.Check(' +
                 value + '.Gt(Sql.Literal(0)))).ToCommand().Execute(session); }', -1, "Domain")]
    if name in ("One","Two","Zero"):
        return [compare(f"Sql.{name}()", {"One":"1","Two":"2","Zero":"0"}[name])]
    if name == "CastNullReference":
        return [compare("Sql.CastNullReference<string>()","null")]
    if name == "CastNull":
        a = "<int>()" if not types else "(Sql.Literal((int?)3))" if types[0].startswith("Korda.Orm.Field") else "(SqlTypes.NullableInt32)"
        return [compare("Sql.CastNull" + a,"null")]
    if name in ("ValueAs","LiteralAs"):
        if types[0] == "System.Object":
            return [compare(f"Sql.{name}((object)37,SqlTypes.Int32)","37")]
        if name == "LiteralAs":
            identity = 'StaticConversion<int,int>.Create("identity",SqlTypes.Int32,SqlTypes.Int32,static n=>n,static n=>n)'
            return [compare(f"Sql.LiteralAs(8,{identity})","8")]
        return [compare(f"Sql.{name}(8,{CONVERSION})","9")]
    if name not in ("Literal", "Value") or not types:
        raise ValueError(f"No value fixture for {row['Id']} and {documentation_id(method)}")
    if method["GenericArity"]:
        witness = "" if len(types) == 1 else ",Sql.Literal(77)" if types[1].startswith("Korda.Orm.Field") else ",SqlTypes.Int32"
        return [compare(f"Sql.{name}<int>(31{witness})","31")]
    metadata = types[0].removeprefix("System.").removeprefix("Korda.Orm.")
    nullable = metadata.startswith("Nullable`1<")
    if nullable:
        metadata = metadata.removeprefix("Nullable`1<")[:-1].split(".")[-1]
    carrier, value = VALUES[metadata.split(".")[-1]]
    argument = f"({carrier}?)({value})" if nullable else value
    field = f"Sql.{name}({argument})"
    if carrier == "byte[]":
        controls = [compare(field, value, tail=f"got is not null && got.SequenceEqual({value})")]
    elif carrier in ("JsonText","JsonbText","SqlXml"):
        lexical = '"<r/>"' if carrier == "SqlXml" else '"53"'
        accessor = "got?.ToString()" if nullable or carrier == "SqlXml" else "got.ToString()"
        controls = [compare(field, value, tail=f"{accessor} == {lexical}")]
    elif carrier == "char":
        controls = [compare(field,'"X"')]
    else:
        controls = [compare(field, value, tail=f"EqualityComparer<{carrier}{'?' if nullable else ''}>.Default.Equals(got,{value})")]
    if not nullable and row["Signature"] in ("Param<Float> val(float value)", "Param<Double> val(double value)"):
        for boundary in ("MaxValue", "MinValue", "Epsilon"):
            edge = f"{carrier}.{boundary}"
            controls.append(compare(f"Sql.Value({edge})", edge))
        neighbour = f"{carrier}.BitIncrement(1)"
        controls.append(compare(f"Sql.Value({neighbour})", neighbour))
    if not nullable and row["Signature"] == "Param<OffsetDateTime> val(OffsetDateTime value)":
        offset = "new DateTimeOffset(2024,3,17,1,27,5,TimeSpan.FromHours(8))"
        controls.append(compare("Sql.Value(" + offset + ")", offset,
                                tail=f"got.Offset == TimeSpan.Zero && got.UtcDateTime == {offset}.UtcDateTime"))
    if nullable:
        controls.append(compare(f"Sql.{name}(({carrier}?)null)","null"))
    return controls


def coerced_result(types):
    last = types[-1]
    if last == "Korda.Orm.Table":
        return [('{ var target = Table.Define(Sql.Name("cast_target")); ' +
                 'return Sql.Select(Sql.One()).Where(Sql.Exists(ResultCoercions.Coerce(Sql.Select(Sql.Literal(7)),' +
                 ' target.WithColumns(target.Column("renamed", SqlTypes.Int32))))).Single(session); }', 1, False)]
    if last == "Korda.Orm.Projection`1<!!1>":
        raise ValueError("A typed Projection needs its own target witness")
    variable = "IField" in last
    width = 3 if variable else len(types) - 1
    values = ",".join(f"Sql.Literal({i+31})" for i in range(width))
    fields = ",".join(f'Sql.Literal(0).As("out{i}")' for i in range(width))
    if variable:
        fields = ("(IEnumerable<IField>)" if "IEnumerable" in last else "")+"new IField[]{"+fields+"}"
    names = ",".join(f'"out{i}"' for i in range(width))
    if variable:
        names = "new string[] {" + names + "}"
    setup = f'var named = Sql.Name("cast_cte").Fields({names}).As(Sql.Select({values}).Coerce({fields})); var r = named.As("r");'
    query = f'Sql.Select(r.Column("out{width-1}",SqlTypes.Int32)).From(r).With(named).Single(session)'
    return [("{ " + setup + " return " + query + "; }", width + 30, "Scalar")]


def casts(row, method, types):
    owner = method["DeclaringType"].split(".")[-1]
    name = method["MethodName"]
    if owner == "ResultCoercions":
        return coerced_result(types)
    if owner == "CastModel":
        kind = row["DeclaringType"].split(".")[-1]
        receiver = {"Cast":"Sql.Cast(Sql.Literal(7),SqlTypes.Int32)", "Coerce":"Sql.Coerce(Sql.Literal(7),SqlTypes.Int32)",
                    "TryCast":'Sql.TryCast(Sql.Literal("7"),SqlTypes.NullableInt32)' }[kind]
        if name == "GetCastType":
            return [compare("Sql.Cast(Sql.Literal(7)," + receiver + ".GetCastType())", "7")]
        if name == "GetCastField":
            source = "SqlTypes.Text" if kind == "TryCast" else "SqlTypes.Int32"
            return [compare(receiver + ".GetCastField().AsField(" + source + ")", '"7"' if kind == "TryCast" else "7")]
        if name == "WithCastField":
            replacement = 'Sql.Literal("9")' if kind == "TryCast" else "Sql.Literal(9)"
            return [compare(f"{receiver}.WithCastField({replacement})", "9")]
        target = "SqlTypes.NullableInt32" if kind == "TryCast" else "SqlTypes.Int32"
        return [compare(f"{receiver}.WithCastType({target})", "7")]
    if owner == "FieldOperations":
        return [compare("FieldOperations.Cast(Sql.Literal(7), SqlTypes.Int64)","7L")]
    if name == "TryCast":
        def operand(text):
            return (f'Sql.Literal("{text}"),SqlTypes.NullableInt32' if len(types) == 2 else
                    f'"{text}",SqlTypes.Text,SqlTypes.NullableInt32')
        return [compare(f"Sql.TryCast({operand('7')})", "7"),
                compare(f"Sql.TryCast({operand('NaN')})", "null")]
    if len(types) == 1:
        args = "<int>((IField)Sql.Literal(7))" if types[0].endswith("IField") else "<int,int>(7)"
    else:
        operand = "Sql.Literal(7)" if types[0].startswith("Korda.Orm.Field") else "7"
        target = "Sql.Literal(19)" if types[1].startswith("Korda.Orm.Field") else "SqlTypes.Int32"
        args = f"({operand},{target})"
    return [compare("Sql."+name+args,"7")]


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    root = Path(__file__).resolve().parents[4]
    groups = defaultdict(list)
    manifest = []
    included = set()
    for family, generator in [("A02", atoms), ("A03", casts)]:
        source = json.loads((root / f"src/Orm/Language/Catalog/operations/{family}.json").read_bytes())
        for row in source["Signatures"]:
            if row["Disposition"] in ("non-language", "unsupported-mode", "source-unavailable"):
                continue
            for method_index, method in enumerate(row["CSharpMethods"]):
                symbol = documentation_id(method)
                if only is not None and (symbol not in only or symbol in included):
                    continue
                included.add(symbol)
                types = [p["Type"] for p in method["Parameters"]]
                for index, (query, expected, hint) in enumerate(generator(row, method, types)):
                    group = f"ValueOrCast{len(manifest) // 22:02}"
                    name = "Verify" + family + row["DeclaringType"].split(".")[-1] + row["Id"].split(".")[-1] + f"x{method_index}c{index}"
                    groups[group].append((name, query, expected, False))
                    manifest.append(dict(group=group, method=name, source=row["Id"], symbol=symbol,
                                         scenario=hint if isinstance(hint, str) else "Scalar"))
    if only is not None and included != only:
        raise ValueError(f"Missing SDK control identities: {sorted(only - included)}")
    write_groups(directory, groups, "Compare exact CLR value and cast declarations with ordinary provider execution.")
    for group in groups:
        path = directory / (group + ".cs")
        path.write_text("using System;\nusing System.Linq;\nusing System.Collections.Generic;\n" + path.read_text())
    (directory / "value-cast-sources.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
