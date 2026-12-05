using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record TypeInspectionLiteral(object Value, ImmutableArray<MethodBinding> Bindings)
{
    internal static TypeInspectionLiteral? Read(IOperation value, KnownMethodMatcher matcher, out string? diagnostic)
    {
        diagnostic = null;
        if (value is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "metadata.type-inspection" } inspection)
            return null;
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        var receiver = call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
        if (call.TargetMethod.Parameters[0].Type.Name == nameof(SqlNullability) && call.TargetMethod.Name == nameof(DataTypeOperations.Nullable))
        {
            var nullable = Nullability(receiver, matcher, bindings, out diagnostic);
            if (nullable is null) { diagnostic ??= "ORMPC004"; return null; }
            bindings.Add(inspection);
            return new(nullable.Value.Nullable(), bindings.ToImmutable());
        }
        var input = Descriptor(receiver, matcher, bindings, out diagnostic);
        if (input is null) { diagnostic ??= "ORMPC004"; return null; }
        object? result = inspection.OperationId switch
        {
            "atom.a01.isInteger.descriptor" => SqlTypeInspection.IsInteger(input),
            "atom.a01.isFloat.descriptor" => SqlTypeInspection.IsFloat(input),
            "atom.a01.isDecimal.descriptor" => SqlTypeInspection.IsDecimal(input),
            "atom.a01.isNumeric.descriptor" => SqlTypeInspection.IsNumeric(input),
            "atom.a01.isBoolean.descriptor" => SqlTypeInspection.IsBoolean(input),
            "atom.a01.isString.descriptor" => SqlTypeInspection.IsString(input),
            "atom.a01.isBinary.descriptor" => SqlTypeInspection.IsBinary(input),
            "atom.a01.isDate.descriptor" => SqlTypeInspection.IsDate(input),
            "atom.a01.isTime.descriptor" => SqlTypeInspection.IsTime(input),
            "atom.a01.isTimestamp.descriptor" => SqlTypeInspection.IsTimestamp(input),
            "atom.a01.isTimeWithTimeZone.descriptor" => SqlTypeInspection.IsTimeWithTimeZone(input),
            "atom.a01.isTimestampWithTimeZone.descriptor" => SqlTypeInspection.IsTimestampWithTimeZone(input),
            "atom.a01.isInterval.descriptor" => SqlTypeInspection.IsInterval(input),
            "atom.a01.isUuid.descriptor" => SqlTypeInspection.IsUuid(input),
            "atom.a01.isDateTime.descriptor" => SqlTypeInspection.IsDateTime(input),
            "atom.a01.isTemporal.descriptor" => SqlTypeInspection.IsTemporal(input),
            "atom.a01.hasLength.descriptor" => SqlTypeInspection.HasLength(input),
            "atom.a01.hasPrecision.descriptor" => SqlTypeInspection.HasPrecision(input),
            "atom.a01.hasScale.descriptor" => SqlTypeInspection.HasScale(input),
            "atom.a01.length.descriptor" => SqlTypeInspection.Length(input),
            "atom.a01.lengthDefined.descriptor" => SqlTypeInspection.LengthDefined(input),
            "atom.a01.precision.descriptor" => SqlTypeInspection.Precision(input),
            "atom.a01.precisionDefined.descriptor" => SqlTypeInspection.PrecisionDefined(input),
            "atom.a01.scale.descriptor" => SqlTypeInspection.Scale(input),
            "atom.a01.scaleDefined.descriptor" => SqlTypeInspection.ScaleDefined(input),
            "atom.a01.nullable.descriptor" => SqlTypeInspection.Nullable(input),
            "atom.a01.isArray.descriptor" => SqlTypeInspection.IsArray(input),
            "atom.a01.isJson.descriptor" => SqlTypeInspection.IsJson(input),
            "atom.a01.isXml.descriptor" => SqlTypeInspection.IsXml(input),
            "metadata.a01.datatype.hasfixedlength" => SqlTypeInspection.HasFixedLength(input),
            "metadata.a01.datatype.isassociativearray" => SqlTypeInspection.IsAssociativeArray(input),
            "metadata.a01.datatype.isenum" => SqlTypeInspection.IsEnum(input),
            "metadata.a01.datatype.islob" => SqlTypeInspection.IsLob(input),
            "metadata.a01.datatype.ismultiset" => SqlTypeInspection.IsMultiset(input),
            "metadata.a01.datatype.isnstring" => SqlTypeInspection.IsNString(input),
            "metadata.a01.datatype.isother" => SqlTypeInspection.IsOther(input),
            "metadata.a01.datatype.isqualifiedrecord" => SqlTypeInspection.IsQualifiedRecord(input),
            "metadata.a01.datatype.isrecord" => SqlTypeInspection.IsRecord(input),
            "metadata.a01.datatype.isrowid" => SqlTypeInspection.IsRowId(input),
            "metadata.a01.datatype.isspatial" => SqlTypeInspection.IsSpatial(input),
            "metadata.a01.datatype.isudt" => SqlTypeInspection.IsUdt(input),
            "metadata.a01.datatype.isudtrecord" => SqlTypeInspection.IsUdtRecord(input),
            _ => null
        };
        if (result is null) return null;
        bindings.Add(inspection);
        return new(result, bindings.ToImmutable());
    }

    private static SqlNullability? Nullability(IOperation input, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings, out string? diagnostic)
    {
        diagnostic = null;
        if (input.ConstantValue is { HasValue: true, Value: int declared }) return (SqlNullability)declared;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "metadata.type-inspection" } operation)
            return null;
        var operand = call.Arguments.Single().Value;
        SqlNullability? result = null;
        if (call.TargetMethod.Name == nameof(DataTypeOperations.Nullability))
            result = Descriptor(operand, matcher, bindings, out diagnostic)?.Nullability;
        if (call.TargetMethod.Name == nameof(DataTypeOperations.NullabilityOf) && operand.ConstantValue is { HasValue: true, Value: bool nullable })
            result = DataTypeOperations.NullabilityOf(nullable);
        if (result is not null) bindings.Add(operation);
        return result;
    }

    internal static SqlTypeDescriptor? Descriptor(IOperation input, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, out string? diagnostic)
    {
        diagnostic = null;
        if (input is IPropertyReferenceOperation { Property.GetMethod: { } getter } routineMember &&
            matcher.Match(getter).Binding is { ResultRuleId: "metadata.routine" } binding &&
            routineMember.Property.Name == nameof(RoutineParameterMetadata.Type))
            return NameInspectionLiteral.RoutineDescriptor(routineMember, binding, matcher, bindings, out diagnostic);
        if (input is IPropertyReferenceOperation { Instance: { }, Property.GetMethod: { } composite } &&
            composite.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.SqlComposite`1.get_Type" &&
            composite.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlComposite<>).Assembly.FullName)
            return NameInspectionLiteral.DerivedDescriptor(input, matcher, bindings, out diagnostic);
        var lift = input as IInvocationOperation;
        bool nullableDeclaration = lift?.TargetMethod.OriginalDefinition.GetDocumentationCommentId() is
                "M:Korda.Orm.LogicalDataTypes.AsNullable``1(Korda.Orm.SqlType{``0})" or
                "M:Korda.Orm.LogicalDataTypes.AsNullableReference``1(Korda.Orm.SqlType{``0})" &&
            lift.TargetMethod.ContainingAssembly.Identity.GetDisplayName() == typeof(LogicalDataTypes).Assembly.FullName &&
            lift.Arguments.Length == 1;
        var declarationType = nullableDeclaration ? lift!.Arguments[0].Value : input;
        if (declarationType is IPropertyReferenceOperation { Instance: IInvocationOperation declared, Property.GetMethod: { } enumGetter } &&
            enumGetter.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.PostgresTypeDeclaration`1.get_Type" &&
            enumGetter.ContainingAssembly.Identity.GetDisplayName() == typeof(PostgresTypeDeclaration<>).Assembly.FullName &&
            declared.Arguments.FirstOrDefault(arg => arg.Parameter?.Name == "snapshot")?.Value is
                IDelegateCreationOperation { Target: IAnonymousFunctionOperation { Symbol.IsStatic: true } } &&
            input.SemanticModel is { } declarationModel &&
            PostgresDeclarationFactory.Resolve(declared, matcher, declarationModel.Compilation, out var enumProof) is
                { EnumName: not null, CodecId: "postgresql.enum.text-labels.v1" } label)
        {
            bindings.AddRange(enumProof);
            if (!nullableDeclaration) return label.ValueType.Descriptor;
            if (matcher.Match(lift!.TargetMethod).Binding is not { } lifting) return null;
            bindings.Add(lifting);
            return label.ValueType.Descriptor with { Nullability = SqlNullability.Nullable };
        }
        if (declarationType is IPropertyReferenceOperation { Instance: { } owner, Property.GetMethod: { } typeGetter } &&
            typeGetter.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.PostgresTypeDeclaration`1.get_Type" &&
            typeGetter.ContainingAssembly.Identity.GetDisplayName() == typeof(PostgresTypeDeclaration<>).Assembly.FullName &&
            input.SemanticModel is { } model && PostgresDeclarationRecipe.FromReceiver(owner, model.Compilation) is { } resultDeclaration &&
            PostgresDeclarationRecipe.NullableResult(resultDeclaration.Member) is { } optional)
        {
            if (!nullableDeclaration) return resultDeclaration.ValueType.Descriptor;
            if (matcher.Match(lift!.TargetMethod).Binding is not { } lifting) return null;
            bindings.Add(lifting);
            return optional;
        }
        if (input is IPropertyReferenceOperation { Instance: null } property)
        {
            var member = property.Property;
            SqlTypeDescriptor? known = (member.ContainingAssembly.Name, member.ContainingType.ToDisplayString(), member.Name) switch
            {
                ("Korda.Orm.Types", "Korda.Orm.SqlTypes", var name) => BuiltIn(name),
                ("Korda.Orm.Language", "Korda.Orm.SqlXml", nameof(SqlXml.Type)) => SqlXml.Type.Descriptor,
                ("Korda.Orm.AdvancedTypes", "Korda.Orm.AdvancedTypeCatalog", nameof(AdvancedTypeCatalog.Json)) => AdvancedTypeCatalog.Json.Descriptor,
                ("Korda.Orm.AdvancedTypes", "Korda.Orm.AdvancedTypeCatalog", nameof(AdvancedTypeCatalog.Jsonb)) => AdvancedTypeCatalog.Jsonb.Descriptor,
                _ => null
            };
            if (known is not null) return known;
        }
        if (input is IInvocationOperation declarationFactory &&
            declarationFactory.TargetMethod.ContainingType.Name == nameof(SqlTypes) &&
            declarationFactory.TargetMethod.Name == nameof(SqlTypes.Define))
            return DeclaredTypeTraits.Read(declarationFactory, out diagnostic);
        if (input is IInvocationOperation derived &&
            matcher.Match(derived.TargetMethod).Binding is { } declaration &&
            (declaration.ResultRuleId is "metadata.logical-type" or "metadata.dialect-type" ||
                declaration.ResultRuleId == "metadata.named-type-member" && derived.TargetMethod.Name == nameof(LogicalDataTypes.AsEnumDataType)) ||
            input is IPropertyReferenceOperation { Instance: not null, Property.ContainingType.Name: "SqlArrayType" })
            return NameInspectionLiteral.DerivedDescriptor(input, matcher, bindings, out diagnostic);
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "metadata.type-inspection" } facet ||
            call.Arguments.Length is < 2 or > 3) return null;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (args.Skip(1).Any(a => a.Value.ConstantValue is not { HasValue: true, Value: int })) return null;
        var type = Descriptor(args[0].Value, matcher, bindings, out diagnostic);
        if (type is null) return null;
        int first = (int)args[1].Value.ConstantValue.Value!;
        try
        {
            var result = call.TargetMethod.Name switch
            {
                nameof(DataTypeOperations.Length) => SqlTypeInspection.SetLength(type, first),
                nameof(DataTypeOperations.Precision) when args.Length == 3 => SqlTypeInspection.SetPrecisionScale(type, first, (int)args[2].Value.ConstantValue.Value!),
                nameof(DataTypeOperations.Precision) => SqlTypeInspection.SetPrecision(type, first),
                nameof(DataTypeOperations.Scale) => SqlTypeInspection.SetScale(type, first),
                _ => null
            };
            if (result is null) return null;
            bindings.Add(facet);
            return SqlTypeRules.ValidateFacets(result);
        }
        catch (Exception e) when (e is KordaOrmException or ArgumentException) { diagnostic = "ORMPC008"; return null; }
    }

    private static SqlTypeDescriptor? BuiltIn(string member) => member switch
    {
        nameof(SqlTypes.Int8) => SqlTypes.Int8.Descriptor,
        nameof(SqlTypes.NullableInt8) => SqlTypes.NullableInt8.Descriptor,
        nameof(SqlTypes.UInt8) => SqlTypes.UInt8.Descriptor,
        nameof(SqlTypes.NullableUInt8) => SqlTypes.NullableUInt8.Descriptor,
        nameof(SqlTypes.UInt16) => SqlTypes.UInt16.Descriptor,
        nameof(SqlTypes.NullableUInt16) => SqlTypes.NullableUInt16.Descriptor,
        nameof(SqlTypes.UInt32) => SqlTypes.UInt32.Descriptor,
        nameof(SqlTypes.NullableUInt32) => SqlTypes.NullableUInt32.Descriptor,
        nameof(SqlTypes.DecimalInteger) => SqlTypes.DecimalInteger.Descriptor,
        nameof(SqlTypes.NullableDecimalInteger) => SqlTypes.NullableDecimalInteger.Descriptor,
        nameof(SqlTypes.Int16) => SqlTypes.Int16.Descriptor,
        nameof(SqlTypes.NullableInt16) => SqlTypes.NullableInt16.Descriptor,
        nameof(SqlTypes.Int32) => SqlTypes.Int32.Descriptor,
        nameof(SqlTypes.NullableInt32) => SqlTypes.NullableInt32.Descriptor,
        nameof(SqlTypes.Int64) => SqlTypes.Int64.Descriptor,
        nameof(SqlTypes.NullableInt64) => SqlTypes.NullableInt64.Descriptor,
        nameof(SqlTypes.UInt64) => SqlTypes.UInt64.Descriptor,
        nameof(SqlTypes.NullableUInt64) => SqlTypes.NullableUInt64.Descriptor,
        nameof(SqlTypes.Boolean) => SqlTypes.Boolean.Descriptor,
        nameof(SqlTypes.NullableBoolean) => SqlTypes.NullableBoolean.Descriptor,
        nameof(SqlTypes.Float32) => SqlTypes.Float32.Descriptor,
        nameof(SqlTypes.NullableFloat32) => SqlTypes.NullableFloat32.Descriptor,
        nameof(SqlTypes.Float64) => SqlTypes.Float64.Descriptor,
        nameof(SqlTypes.NullableFloat64) => SqlTypes.NullableFloat64.Descriptor,
        nameof(SqlTypes.Decimal) => SqlTypes.Decimal.Descriptor,
        nameof(SqlTypes.NullableDecimal) => SqlTypes.NullableDecimal.Descriptor,
        nameof(SqlTypes.Text) => SqlTypes.Text.Descriptor,
        nameof(SqlTypes.NullableText) => SqlTypes.NullableText.Descriptor,
        nameof(SqlTypes.Binary) => SqlTypes.Binary.Descriptor,
        nameof(SqlTypes.NullableBinary) => SqlTypes.NullableBinary.Descriptor,
        nameof(SqlTypes.TupleId) => SqlTypes.TupleId.Descriptor,
        nameof(SqlTypes.NullableTupleId) => SqlTypes.NullableTupleId.Descriptor,
        nameof(SqlTypes.Uuid) => SqlTypes.Uuid.Descriptor,
        nameof(SqlTypes.NullableUuid) => SqlTypes.NullableUuid.Descriptor,
        nameof(SqlTypes.Date) => SqlTypes.Date.Descriptor,
        nameof(SqlTypes.NullableDate) => SqlTypes.NullableDate.Descriptor,
        nameof(SqlTypes.Time) => SqlTypes.Time.Descriptor,
        nameof(SqlTypes.NullableTime) => SqlTypes.NullableTime.Descriptor,
        nameof(SqlTypes.OffsetTime) => SqlTypes.OffsetTime.Descriptor,
        nameof(SqlTypes.NullableOffsetTime) => SqlTypes.NullableOffsetTime.Descriptor,
        nameof(SqlTypes.DayToSecond) => SqlTypes.DayToSecond.Descriptor,
        nameof(SqlTypes.NullableDayToSecond) => SqlTypes.NullableDayToSecond.Descriptor,
        nameof(SqlTypes.Timestamp) => SqlTypes.Timestamp.Descriptor,
        nameof(SqlTypes.NullableTimestamp) => SqlTypes.NullableTimestamp.Descriptor,
        nameof(SqlTypes.TimestampTz) => SqlTypes.TimestampTz.Descriptor,
        nameof(SqlTypes.NullableTimestampTz) => SqlTypes.NullableTimestampTz.Descriptor,
        _ => null
    };
}
