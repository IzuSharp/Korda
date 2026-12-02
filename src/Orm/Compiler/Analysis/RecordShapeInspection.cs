using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private sealed class MissingMetadataMember
    {
        internal static readonly MissingMetadataMember Value = new();
    }

    private static object? RecordResult(IOperation operand, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (operand is IBinaryOperation compare && EnumLabelComparison(compare, matcher, bindings) is { } matches) return matches;
        if (operand is IIsPatternOperation { Pattern: IConstantPatternOperation { Value.ConstantValue: { HasValue: true, Value: null } } or
                INegatedPatternOperation { Pattern: IConstantPatternOperation { Value.ConstantValue: { HasValue: true, Value: null } } } } pattern &&
            Declaration(pattern.Value, matcher, bindings) is { } member && member is WithClause or SqlProfile or SqlColumnGenerator<int> or TableLike or InsertBuilder or MutationSelect or MergeModelAction or MutationRow or MutationAssignment or MutationField or Condition or SqlName or SqlKeyColumn or SqlIdentity or SqlTableMetadata or SqlConstraint or SqlConstraintMetadata or Type or IField or SqlQueryOperand or Query<int> or string or MissingMetadataMember or SqlFieldOperand or SqlNamedDeclaration or SqlCompositeDeclaration or DeclaredLabel or Collation or Enum or SqlTypeDescriptor or SqlType<int> or ISqlSequenceDeclaration)
            return (member is MissingMetadataMember) == (pattern.Pattern is IConstantPatternOperation);
        if (operand is IPropertyReferenceOperation { Property.Name: "HasValue", Instance: { } nullable } &&
            nullable.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } &&
            Declaration(nullable, matcher, bindings) is { } optional && optional is MissingMetadataMember or Enum)
            return optional is Enum;
        if (operand is IPropertyReferenceOperation { Property.Name: "Value", Instance: { } optionalValue } &&
            optionalValue.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } &&
            Declaration(optionalValue, matcher, bindings) is Enum enumValue) return enumValue;
        if (operand is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32 } numeric &&
            Declaration(numeric.Operand, matcher, bindings) is Enum flag) return Convert.ToInt32(flag);
        if (operand is IArrayElementReferenceOperation { Indices: [{ ConstantValue: { HasValue: true, Value: int index } }] } access)
            return Declaration(access.ArrayReference, matcher, bindings) switch
            {
                Type[] types when (uint)index < (uint)types.Length => types[index],
                string[] names when (uint)index < (uint)names.Length => names[index],
                IField[] fields when (uint)index < (uint)fields.Length => fields[index],
                _ => throw new UnprovenOperand()
            };
        if (operand is not IPropertyReferenceOperation { Instance: { } owner } property) return null;
        if (property.Property.ContainingAssembly.Name == "Korda.Orm.Language" &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "Korda.Orm.SqlArrayType<TArray, T>" &&
            Declaration(owner, matcher, bindings) is ClosedArray array)
            return property.Property.Name switch { "Type" => array.Descriptor, "Element" => array.Element, _ => null };
        if (property.Property.Name == nameof(SqlType<int>.Descriptor) && property.Property.ContainingAssembly.Name == "Korda.Orm.Contracts" &&
            Declaration(owner, matcher, bindings) is SqlTypeDescriptor derived) return derived;
        if (property.Property is { Name: "Text", ContainingType.Name: nameof(SqlKeyword) } &&
            Declaration(owner, matcher, bindings) is SqlKeyword keyword)
        {
            if (owner is IInvocationOperation sort && matcher.Match(sort.TargetMethod).Binding?.OperationId == "order.key.to-keyword")
            {
                if (property.Property.GetMethod is not { } getter || matcher.Match(getter).Binding is not { OperationId: "model.a04.keyword.text" } text)
                    throw new UnprovenOperand();
                bindings.Add(text);
            }
            return keyword.Text;
        }
        if (property.Property.Name == nameof(Array.Length) && owner.Type is IArrayTypeSymbol &&
            Declaration(owner, matcher, bindings) is Array items) return items.Length;
        if (property.Property.Name is nameof(RowExpressionN.Degree) or nameof(RowExpressionN.Types) &&
            Declaration(owner, matcher, bindings) is RowExpressionN row)
            return property.Property.Name == nameof(RowExpressionN.Degree) ? row.Degree : row.Types;
        if (property.Property.Name == nameof(IField.TypeDescriptor) && Declaration(owner, matcher, bindings) is IField field)
            return field.TypeDescriptor;
        if (property.Property.Name == nameof(SqlTypeDescriptor.Id) && Declaration(owner, matcher, bindings) is SqlTypeDescriptor descriptor)
            return descriptor.Id;
        if (property.Property.Name == nameof(SqlTypeId.Value) && Declaration(owner, matcher, bindings) is SqlTypeId typeId)
            return typeId.Value;
        if (property.Property.ContainingType.Name == "StaticConversion" && property.Property.ContainingAssembly.Name == "Korda.Orm.Types" &&
            Declaration(owner, matcher, bindings) is IDeclaredConverter converter)
            return property.Property.Name switch { "Id" => converter.Id, "NullPolicy" => converter.NullPolicy, _ => null };
        if (property.Property.Name == nameof(DateTimeOffset.Year) && property.Property.ContainingType.ToDisplayString() == "System.DateTimeOffset" &&
            Declaration(owner, matcher, bindings) is DateTimeOffset time) return time.Year;
        if (property.Property.Name == nameof(Type.Name) && owner.Type?.ToDisplayString() == "System.Type" &&
            Declaration(owner, matcher, bindings) is Type type) return type.Name;
        return null;
    }

    private static object RecordShape(IOperation operand, MethodBinding binding, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        object result;
        if (operand is IInvocationOperation call && binding.OperationId == "metadata.dsl.recordtype")
        {
            var fields = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).SelectMany(a =>
                a.Parameter!.Type is IArrayTypeSymbol or INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }
                    ? Elements(a.Value, "Korda.Orm.IField") : [a.Value]);
            result = Sql.RecordType(fields.Select(Field).ToArray());
        }
        else
        {
            var receiver = (operand as IInvocationOperation)?.Instance ?? (operand as IPropertyReferenceOperation)?.Instance;
            if (receiver is null || Declaration(receiver, matcher, bindings) is not SqlRecordType<DynamicRecord> record)
                throw new UnprovenOperand();
            result = binding.OperationId switch
            {
                "metadata.record.ordered-fields" => record.Fields,
                "metadata.fields.fieldsincludinghidden" => record.FieldsIncludingHidden(),
                "metadata.fields.types" => record.Types(),
                "metadata.fields.type" when operand is IInvocationOperation lookup => Member(lookup, record),
                "metadata.fields.field" when operand is IInvocationOperation lookup => Member(lookup, record),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result;

        object Member(IInvocationOperation lookup, SqlRecordType<DynamicRecord> record)
        {
            var key = lookup.Arguments.Single().Value;
            if (binding.OperationId == "metadata.fields.type")
            {
                Type? value = key.ConstantValue switch
                {
                    { HasValue: true, Value: int index } => record.Type(index),
                    { HasValue: true, Value: string name } => record.Type(name),
                    _ => record.Type(Name(key, matcher, bindings) ?? throw new UnprovenOperand())
                };
                return (object?)value ?? MissingMetadataMember.Value;
            }
            IField? field = lookup.TargetMethod.TypeArguments.Single().SpecialType switch
            {
                SpecialType.System_Int32 => Find<int>(),
                SpecialType.System_Int64 => Find<long>(),
                SpecialType.System_Boolean => Find<bool>(),
                SpecialType.System_String => Find<string>(),
                _ => throw new UnprovenOperand()
            };
            return (object?)field ?? MissingMetadataMember.Value;

            Field<T>? Find<T>() => key.ConstantValue switch
            {
                { HasValue: true, Value: int index } => record.Field<T>(index),
                { HasValue: true, Value: string name } => record.Field<T>(name),
                _ => record.Field<T>(Name(key, matcher, bindings) ?? throw new UnprovenOperand())
            };
        }

        IField Field(IOperation source) => ClosedField(source, matcher, bindings);
    }
}
