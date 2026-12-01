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
        if (operand is IIsPatternOperation { Pattern: IConstantPatternOperation { Value.ConstantValue: { HasValue: true, Value: null } } or
                INegatedPatternOperation { Pattern: IConstantPatternOperation { Value.ConstantValue: { HasValue: true, Value: null } } } } pattern &&
            Declaration(pattern.Value, matcher, bindings) is { } member && member is Type or IField or MissingMetadataMember or SqlFieldOperand or SqlNamedDeclaration or Collation or Enum or SqlTypeDescriptor or SqlType<int> or ISqlSequenceDeclaration)
            return (member is MissingMetadataMember) == (pattern.Pattern is IConstantPatternOperation);
        if (operand is IPropertyReferenceOperation { Property.Name: "HasValue", Instance: { } nullable } &&
            nullable.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } &&
            Declaration(nullable, matcher, bindings) is { } optional && optional is MissingMetadataMember or Enum)
            return optional is Enum;
        if (operand is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32 } numeric &&
            Declaration(numeric.Operand, matcher, bindings) is Enum flag) return Convert.ToInt32(flag);
        if (operand is IArrayElementReferenceOperation { Indices: [{ ConstantValue: { HasValue: true, Value: int ordinal } }] } read &&
            Declaration(read.ArrayReference, matcher, bindings) is Type[] types)
            return (uint)ordinal < (uint)types.Length ? types[ordinal] : throw new UnprovenOperand();
        if (operand is not IPropertyReferenceOperation { Instance: { } owner } property) return null;
        if (property.Property.ContainingAssembly.Name == "Korda.Orm.Language" &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "Korda.Orm.SqlArrayType<TArray, T>" &&
            Declaration(owner, matcher, bindings) is ClosedArray array)
            return property.Property.Name switch { "Type" => array.Descriptor, "Element" => array.Element, _ => null };
        if (property.Property.Name == nameof(SqlType<int>.Descriptor) && property.Property.ContainingAssembly.Name == "Korda.Orm.Types" &&
            Declaration(owner, matcher, bindings) is SqlTypeDescriptor derived) return derived;
        if (property.Property.Name == nameof(Array.Length) && owner.Type is IArrayTypeSymbol &&
            Declaration(owner, matcher, bindings) is Type[] elements) return elements.Length;
        if (property.Property.Name is nameof(RowExpressionN.Degree) or nameof(RowExpressionN.Types) &&
            Declaration(owner, matcher, bindings) is RowExpressionN row)
            return property.Property.Name == nameof(RowExpressionN.Degree) ? row.Degree : row.Types;
        if (property.Property.Name == nameof(IField.TypeDescriptor) && Declaration(owner, matcher, bindings) is IField field)
            return field.TypeDescriptor;
        if (property.Property.Name == nameof(SqlTypeDescriptor.Id) && Declaration(owner, matcher, bindings) is SqlTypeDescriptor descriptor)
            return descriptor.Id;
        if (property.Property.Name == nameof(SqlTypeId.Value) && Declaration(owner, matcher, bindings) is SqlTypeId typeId)
            return typeId.Value;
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

        IField Field(IOperation source)
        {
            if (source is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } reference)
                source = reference.Operand;
            if (source is not IInvocationOperation atom || matcher.Match(atom.TargetMethod).Binding is not { } method)
                throw new UnprovenOperand();
            var args = atom.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            IField field;
            if (method.OperationId == "atom.a02.literal" && args is [var raw] && raw.Value.ConstantValue is { HasValue: true } value)
                field = value.Value switch
                {
                    int i => Sql.Literal(i),
                    long n => Sql.Literal(n),
                    bool b => Sql.Literal(b),
                    string s => Sql.Literal(s),
                    _ => throw new UnprovenOperand()
                };
            else if (method.ResultRuleId == "field.alias" && args is [var original, var name] && name.Value.ConstantValue is { HasValue: true, Value: string alias })
                field = Field(original.Value) switch
                {
                    Field<int> i => i.As(alias),
                    Field<long> n => n.As(alias),
                    Field<bool> b => b.As(alias),
                    Field<string> s => s.As(alias),
                    _ => throw new UnprovenOperand()
                };
            else throw new UnprovenOperand();
            bindings.Add(method);
            return field;
        }
    }
}
