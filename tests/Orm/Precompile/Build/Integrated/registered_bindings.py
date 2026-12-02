"""Closed generator, conversion and named-type metadata consumed through ordinary SDK calls."""

TABLE = 'var table = Table.Define(Sql.Name("schema_member_rows")); var id = table.Column("id", SqlTypes.Int32);'
COLUMN = 'var col = Sql.Column(Sql.Name("id"),SqlTypes.Int32);'
CONTEXT = TABLE + '\nvar context = new SqlGeneratorContext<int>(DateTimeOffset.UnixEpoch,SqlGeneratorStatement.Insert,table,id);'
GENERATOR = CONTEXT + '\nvar generator = new SqlColumnGenerator<int>(ctx => ctx.Field!,SqlGeneratorStatement.Insert);'
CONVERSION = TABLE + '''
    var code = table.Column("flag",SqlTypes.Text,"yes-no");
    var conversion = StaticConversion<int,string>.Create("yes-no",SqlTypes.Int32,SqlTypes.Text,
        value => value == "yes" ? 1 : 0, number => number == 1 ? "yes" : "no");
    var binding = code.GetBinding(conversion);'''


def read(carrier, setup, expression, expected):
    descriptor = ',SqlTypes.Text' if carrier == 'string' else ''
    return carrier, setup, f'Sql.Select(Sql.Literal({expression}{descriptor}))', expected


CASES = {
    'GeneratorTime': read('int', CONTEXT, 'context.RenderTime.Year', '1970'),
    'GeneratorStatement': read('int', CONTEXT, '(int)context.Statement', '2'),
    'GeneratorTable': read('bool', CONTEXT, 'context.Table is not null', 'true'),
    'GeneratorField': read('string', CONTEXT, 'context.Field!.TypeDescriptor.Id.Value', '"int32"'),
    'GeneratorProfile': read('bool', CONTEXT, 'context.Profile is null', 'true'),
    'GeneratorFieldResult': read('string', GENERATOR, 'generator.Generate(context).TypeDescriptor.Id.Value', '"int32"'),
    'GeneratorSupports': read('bool', GENERATOR, 'generator.Supports(SqlGeneratorStatement.Update)', 'false'),
    'GeneratedBuilder': read('bool', GENERATOR + COLUMN + '\nvar gen = col.WithGeneratedAlwaysAs(generator,context);',
                             'gen.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32)!.Supports(SqlGeneratorStatement.Insert)', 'true'),
    'UncomputedColumn': read('bool', COLUMN, 'col.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32) is null', 'true'),
    'RawDefault': read('bool', COLUMN + '\nvar value=col.WithDefaultValue(13,SqlTypes.Int32);', 'value.Defaulted()', 'true'),
    'RawGenerated': read('bool', COLUMN + '\nvar value=col.WithGeneratedAlwaysAs(21,SqlTypes.Int32);', 'value.Computed()', 'true'),
    'NullablePolicy': read('int', TABLE + '\nvar tag=table.Column("tag",SqlTypes.NullableInt32);', '(int)tag.GetConverter().NullPolicy', '1'),
    'ReadIdentity': read('int', TABLE, 'id.GetBinding().Read(19)', '19'),
    'ConversionFrom': read('string', CONVERSION, 'code.GetConverter(conversion).GetFromType().Name','"Int32"'),
    'ConversionTo': read('string', CONVERSION, 'binding.Conversion.GetToType().Name','"String"'),
    'ConversionName': read('string', CONVERSION, 'binding.Conversion.Id', '"yes-no"'),
    'ReadConverted': read('string', CONVERSION, 'binding.Read(1)', '"yes"'),
    'ReadConvertedFallback': read('string', CONVERSION, 'binding.Read(0)', '"no"'),
    'BindPhysical': read('string', CONVERSION + '\nvar token=binding.Bind("yes");', 'token.TypeDescriptor.Id.Value', '"int32"'),
    'RegisteredEnumType': read('string', 'var declaration=Sql.PostgresType<LocalStatus>(PostgresTypeFamily.Enum,Sql.Name("tenant","status"),"enum.labels",static x=>x);',
                               'declaration.AsEnumDataType().Descriptor.Id.Value', '"pg.enum|6:tenant|6:status"'),
    'RetainedDomain': read('string', 'var declaration=Sql.Domain(Sql.Name("tenant","amount"),SqlTypes.Int32).AsDomainDataType("domain.base");',
                          'declaration.GetDomain()!.GetName()', '"amount"'),
    'RangeHasNoDomain': read('bool', '', 'AdvancedTypeCatalog.Int4Range.GetDomain() is null', 'true'),
}
