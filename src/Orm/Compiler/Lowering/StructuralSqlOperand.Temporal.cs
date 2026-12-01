using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadTemporal(IOperation input, out object? value)
    {
        value = null;
        if (input is IPropertyReferenceOperation { Property.ContainingType: { } type, Instance: { } optional } property &&
            type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            type.TypeArguments is [var underlying] && SameDatePart(underlying, input) &&
            property.Property.Name is nameof(Nullable<int>.HasValue) or nameof(Nullable<int>.Value))
        {
            object? part = Read(optional, optional.Type!);
            value = property.Property.Name == nameof(Nullable<int>.HasValue) ? part is not null :
                part ?? throw new Unproved(input, "ORMPC008", "The optional SQL date part has no value.");
            return true;
        }
        var symbol = input switch
        {
            IInvocationOperation call => call.TargetMethod,
            IPropertyReferenceOperation member => member.Property.GetMethod,
            _ => null
        };
        if (symbol is null || matcher.Match(symbol).Binding is not { } binding ||
            binding.SemanticRecipeId != binding.ReplayRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{symbol.ContainingType.MetadataName}.{symbol.Name}") return false;

        if (binding.ResultRuleId == "temporal.captured" && input is IInvocationOperation { Arguments: [var raw] } captured)
        {
            if (!ReferenceEquals(captured, CapturedCall) || captured.Type is not INamedTypeSymbol { TypeArguments: [var carrier] })
                throw new Unproved(input, "ORMPC004", "A converted temporal input needs its original capture boundary.");
            bool clock = raw.Parameter!.Type.SpecialType == SpecialType.System_Int32;
            var slotCarrier = clock ? raw.Parameter.Type : carrier;
            var result = CapturedTemporal(symbol.Name, input);
            CapturedSlots = [new(0, raw, result.Type, Model.StructuralInputType.Temporal) { ConvertedCarrier = slotCarrier }];
            value = result.Field;
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        bool metadata = binding.ResultRuleId is "temporal.closed-unit" or "temporal.closed-model" or "temporal.closed-clock";
        bool compact = ScalarFunctionRecipes.TryGet(binding, out var function) && ScalarModel.CompactPart(function) is not null;
        if (!metadata && !compact && binding.OperationId is not ("scalar.currentDate" or "scalar.currentLocalDate" or "scalar.currentTime" or
            "scalar.currentTimestamp" or "scalar.currentLocalDateTime" or "scalar.currentInstant" or "scalar.currentOffsetTime" or
            "scalar.now" or "temporal.extract" or "temporal.extractLarge" or "temporal.dateAdd" or "scalar.dateAdd" or
            "scalar.localDateAdd" or "temporal.localDateAdd" or "temporal.timestampAdd" or "temporal.localDateTimeAdd")) return false;

        object? owner = input is IPropertyReferenceOperation { Instance: { } receiver } ? Read(receiver, receiver.Type!) : null;
        var arguments = new object?[symbol.Parameters.Length];
        if (input is IInvocationOperation invocation)
            foreach (var argument in invocation.Arguments)
                arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        value = (binding.OperationId, arguments, owner) switch
        {
            ("scalar.currentDate", [], _) => Sql.CurrentDate(),
            ("scalar.currentLocalDate", [], _) => Sql.CurrentLocalDate(),
            ("scalar.currentTime", [], _) => Sql.CurrentTime(),
            ("scalar.currentTimestamp", [], _) => Sql.CurrentTimestamp(),
            ("scalar.currentLocalDateTime", [], _) => Sql.CurrentLocalDateTime(),
            ("scalar.currentInstant", [], _) => Sql.CurrentInstant(),
            ("scalar.currentOffsetTime", [], _) => Sql.CurrentOffsetTime(),
            ("scalar.now", [], _) => Sql.Now(),
            ("clock.currentTimestamp", [Field<int> p], _) => Sql.CurrentTimestamp(p),
            ("clock.currentLocalDateTime", [Field<int> p], _) => Sql.CurrentLocalDateTime(p),
            ("clock.now", [Field<int> p], _) => Sql.Now(p),
            ("scalar.dateAdd", [Field<DateOnly> date, Field<int> amount], _) => Sql.DateAdd(date, amount),
            ("scalar.dateAdd", [Field<DateOnly?> date, Field<int?> amount], _) => Sql.DateAddNullable(date, amount),
            ("temporal.dateAdd", [Field<DateOnly> date, Field<int> amount, SqlDatePart part], _) => Sql.DateAdd(date, amount, part),
            ("temporal.dateAdd", [Field<DateOnly?> date, Field<int?> amount, SqlDatePart part], _) => Sql.DateAddNullable(date, amount, part),
            ("scalar.localDateAdd", [Field<DateOnly> date, Field<int> amount], _) => Sql.LocalDateAdd(date, amount),
            ("scalar.localDateAdd", [Field<DateOnly?> date, Field<int?> amount], _) => Sql.LocalDateAddNullable(date, amount),
            ("temporal.localDateAdd", [Field<DateOnly> date, Field<int> amount, SqlDatePart part], _) => Sql.LocalDateAdd(date, amount, part),
            ("temporal.localDateAdd", [Field<DateOnly?> date, Field<int?> amount, SqlDatePart part], _) => Sql.LocalDateAddNullable(date, amount, part),
            ("temporal.timestampAdd", [Field<DateTime> stamp, Field<int> amount], _) => Sql.TimestampAdd(stamp, amount),
            ("temporal.timestampAdd", [Field<DateTime?> stamp, Field<int?> amount], _) => Sql.TimestampAddNullable(stamp, amount),
            ("temporal.timestampAdd", [Field<DateTime> stamp, Field<int> amount, SqlDatePart part], _) => Sql.TimestampAdd(stamp, amount, part),
            ("temporal.timestampAdd", [Field<DateTime?> stamp, Field<int?> amount, SqlDatePart part], _) => Sql.TimestampAddNullable(stamp, amount, part),
            ("temporal.localDateTimeAdd", [Field<DateTime> stamp, Field<int> amount], _) => Sql.LocalDateTimeAdd(stamp, amount),
            ("temporal.localDateTimeAdd", [Field<DateTime?> stamp, Field<int?> amount], _) => Sql.LocalDateTimeAddNullable(stamp, amount),
            ("temporal.localDateTimeAdd", [Field<DateTime> stamp, Field<int> amount, SqlDatePart part], _) => Sql.LocalDateTimeAdd(stamp, amount, part),
            ("temporal.localDateTimeAdd", [Field<DateTime?> stamp, Field<int?> amount, SqlDatePart part], _) => Sql.LocalDateTimeAddNullable(stamp, amount, part),
            ("temporal.extract" or "temporal.extractLarge", [IField source, SqlDatePart part], _) =>
                ExtractField(source, part, ResultType(), binding.OperationId == "temporal.extractLarge", input),
            ("temporal.extract", [IField source, SqlDatePart part, SqlTypeDescriptor descriptor], _) =>
                ExtractField(source, part, descriptor, large: false, input),
            (_, [IField source], _) when compact =>
                BuildTemporalField(source, ResultType(), (payload, result) =>
                    SqlSemanticBuilder.ScalarFunction(function, [payload.Node], [source.TypeDescriptor], result), input),
            ("model.scalar.getDateAddDatePart", [IField field], _) => ScalarModel.DatePart(field, FunctionId.DateAdd),
            ("model.scalar.withDateAddDatePart", [Field<DateOnly?> date, var part], _) => date.WithDateAddDatePart((SqlDatePart?)part),
            ("model.scalar.withDateAddDatePart", [Field<DateTime?> stamp, var part], _) => stamp.WithDateAddDatePart((SqlDatePart?)part),
            ("model.scalar.getExtractDatePart", [IField field], _) => ScalarModel.DatePart(field, FunctionId.Extract)!.Value,
            (_, [SqlDatePart part], _) when symbol.Name == nameof(DatePartNames.ToSql) => part.ToSql(),
            (_, [SqlDatePart part], _) when symbol.Name == nameof(DatePartNames.ToKeyword) => part.ToKeyword(),
            (_, [SqlDatePart part], _) when symbol.Name == nameof(DatePartNames.ToName) => part.ToName(),
            (_, [], SqlDatePartKeyword keyword) when symbol.Name == "get_Part" => keyword.Part,
            (_, [], SqlDatePartKeyword keyword) when symbol.Name == "get_Text" => keyword.Text,
            (_, [], SqlDatePartName name) when symbol.Name == "get_Part" => name.Part,
            (_, [], SqlDatePartName name) when symbol.Name == "get_Segment" => name.Segment,
            _ => throw new Unproved(input, "ORMPC004", "The temporal operation needs a closed unit and typed field operands.")
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;

        SqlTypeDescriptor ResultType() => symbol.ReturnType is INamedTypeSymbol { TypeArguments: [var carrier] } &&
            Model.ScalarValueType.Find(carrier) is { } found ? found.Descriptor :
            throw new Unproved(input, "ORMPC004", "The temporal model requires a declared result type.");
    }

    private static IField ExtractField(IField source, SqlDatePart part, SqlTypeDescriptor type, bool large, IOperation at) =>
        BuildTemporalField(source, type, (payload, result) => SqlSemanticBuilder.TemporalExtract(
            large ? FunctionId.ExtractLarge : FunctionId.Extract, payload.Node, source.TypeDescriptor, part, result), at);

    private static IField BuildTemporalField(IField source, SqlTypeDescriptor result, Func<IFieldPayload, SqlTypeDescriptor, SqlNode> build, IOperation at)
    {
        var payload = QueryProjection.Payload(source);
        var operand = new SqlFieldOperand(build(payload, result), payload.Captured, result);
        return StructuralArrayModel.RecoverField(operand, result, at);
    }

    private static (SqlTypeDescriptor Type, IField Field) CapturedTemporal(string name, IOperation at) => name switch
    {
        nameof(Sql.Date) => (SqlTypes.NullableDate.Descriptor, Sql.DateNullable(ParameterField(SqlTypes.NullableDate, 0))),
        nameof(Sql.LocalDate) => (SqlTypes.NullableDate.Descriptor, Sql.LocalDateNullable(ParameterField(SqlTypes.NullableDate, 0))),
        nameof(Sql.Time) => (SqlTypes.NullableTime.Descriptor, Sql.TimeNullable(ParameterField(SqlTypes.NullableTime, 0))),
        nameof(Sql.LocalTime) => (SqlTypes.NullableTime.Descriptor, Sql.LocalTimeNullable(ParameterField(SqlTypes.NullableTime, 0))),
        nameof(Sql.Timestamp) => (SqlTypes.NullableTimestamp.Descriptor, Sql.TimestampNullable(ParameterField(SqlTypes.NullableTimestamp, 0))),
        nameof(Sql.LocalDateTime) => (SqlTypes.NullableTimestamp.Descriptor, Sql.LocalDateTimeNullable(ParameterField(SqlTypes.NullableTimestamp, 0))),
        nameof(Sql.Instant) => (SqlTypes.NullableTimestampTz.Descriptor, Sql.InstantNullable(ParameterField(SqlTypes.NullableTimestampTz, 0))),
        nameof(Sql.OffsetDateTime) => (SqlTypes.NullableTimestampTz.Descriptor, Sql.OffsetDateTimeNullable(ParameterField(SqlTypes.NullableTimestampTz, 0))),
        nameof(Sql.OffsetTime) => (SqlTypes.OffsetTime.Descriptor, Sql.OffsetTime(ParameterField(SqlTypes.OffsetTime, 0))),
        nameof(Sql.OffsetTimeNullable) => (SqlTypes.NullableOffsetTime.Descriptor, Sql.OffsetTimeNullable(ParameterField(SqlTypes.NullableOffsetTime, 0))),
        nameof(Sql.CurrentTimestamp) => (SqlTypes.Int32.Descriptor, Sql.CurrentTimestamp(ParameterField(SqlTypes.Int32, 0))),
        nameof(Sql.CurrentLocalDateTime) => (SqlTypes.Int32.Descriptor, Sql.CurrentLocalDateTime(ParameterField(SqlTypes.Int32, 0))),
        _ => throw new Unproved(at, "ORMPC004", "The temporal input has no exact field replay.")
    };

    private static bool SameDatePart(ITypeSymbol type, IOperation input) =>
        SymbolEqualityComparer.Default.Equals(type, input.SemanticModel?.Compilation.GetTypeByMetadataName(typeof(SqlDatePart).FullName!));
}
