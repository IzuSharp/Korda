using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private sealed record ClosedArray(SqlTypeDescriptor Descriptor, SqlTypeDescriptor Element, SqlTypeDescriptor Base);

    internal static SqlTypeDescriptor? DerivedDescriptor(IOperation operand, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, out string? diagnostic)
    {
        diagnostic = null;
        try
        {
            if (operand is IPropertyReferenceOperation { Instance: { } receiver, Property.GetMethod: { } getter } &&
                getter.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.SqlComposite`1.get_Type" &&
                getter.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlComposite<>).Assembly.FullName)
                return Declaration(receiver, matcher, bindings) is SqlCompositeDeclaration composite
                    ? composite.Descriptor : throw new UnprovenOperand();
            return Declaration(operand, matcher, bindings) as SqlTypeDescriptor;
        }
        catch (UnprovenOperand) { diagnostic = "ORMPC004"; return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { diagnostic = "ORMPC008"; return null; }
    }

    private static SqlTypeDescriptor ClosedDescriptor(IOperation operand, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var descriptor = TypeInspectionLiteral.Descriptor(operand, matcher, bindings, out var diagnostic);
        if (diagnostic == "ORMPC008") throw new ArgumentException("Invalid closed SQL descriptor.");
        return descriptor ?? Declaration(operand, matcher, bindings) as SqlTypeDescriptor ?? throw new UnprovenOperand();
    }

    private static object InspectLogicalType(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object result;
        if (args.Length == 0)
        {
            result = method.TypeArguments is [var carrier] ? carrier.SpecialType switch
            {
                SpecialType.System_Int32 => Sql.GetDataType<int>().Descriptor,
                SpecialType.System_String => Sql.GetDataType<string>().Descriptor,
                SpecialType.System_Boolean => Sql.GetDataType<bool>().Descriptor,
                _ when binding.ReplayRecipeId == "Korda.Orm.Sql.GetDataType" && DocumentScalar.Find(carrier) is { } document => document.Descriptor,
                _ => throw new UnprovenOperand()
            } : throw new UnprovenOperand();
        }
        else if (method.Parameters[0].Type.Name == "Field")
        {
            var field = ClosedField(args[0], matcher, bindings);
            result = method.Name == nameof(DataTypeOperations.GetCarrierType) ? field.TypeDescriptor.ClrType : field.TypeDescriptor;
        }
        else if (method.Parameters[0].Type.Name == "SqlArrayType")
        {
            if (Declaration(args[0], matcher, bindings) is not ClosedArray array) throw new UnprovenOperand();
            result = method.Name switch
            {
                nameof(DataTypeOperations.GetArrayBaseType) => array.Base.ClrType,
                nameof(DataTypeOperations.GetArrayBaseDataType) => array.Base,
                nameof(DataTypeOperations.GetArrayComponentType) => array.Element.ClrType,
                nameof(DataTypeOperations.GetArrayComponentDataType) => array.Element,
                _ => throw new UnprovenOperand()
            };
        }
        else
        {
            var type = ClosedDescriptor(args[0], matcher, bindings);
            result = type.ClrType == typeof(int) ? Inspect(SqlTypes.Define(type, SqlTypes.Int32)) :
                type.ClrType == typeof(string) ? Inspect(SqlTypes.Define(type, SqlTypes.Text)) :
                type.ClrType == typeof(decimal) ? Inspect(SqlTypes.Define(type, SqlTypes.Decimal)) :
                type.ClrType == typeof(int?) ? Inspect(SqlTypes.Define(type, SqlTypes.NullableInt32)) :
                type.ClrType == typeof(bool) ? Inspect(SqlTypes.Define(type, SqlTypes.Boolean)) : throw new UnprovenOperand();
        }
        bindings.Add(binding);
        return result;

        object Inspect<T>(SqlType<T> type)
        {
            switch (method.Name)
            {
                case nameof(DataTypeOperations.Array):
                    var array = type.Array();
                    return new ClosedArray(array.Type.Descriptor, array.GetArrayComponentDataType().Descriptor, array.GetArrayBaseDataType());
                case nameof(DataTypeOperations.GetArrayType): return type.GetArrayType();
                case nameof(DataTypeOperations.GetArrayBaseType): return type.GetArrayBaseType();
                case nameof(DataTypeOperations.GetArrayBaseDataType): return type.GetArrayBaseDataType();
                case nameof(DataTypeOperations.GetCarrierType): return type.GetCarrierType();
                case nameof(DataTypeOperations.GetFromType): return type.GetFromType();
                case nameof(DataTypeOperations.GetToType): return type.GetToType();
                case nameof(LogicalDataTypes.GetRecordType): return (object?)type.GetRecordType() ?? MissingMetadataMember.Value;
                case nameof(LogicalDataTypes.GetSqlTypeCode) when args.Length == 1: return type.GetSqlTypeCode();
                case nameof(LogicalDataTypes.GetSqlTypeCode) when args[1] is IInvocationOperation direct && direct.SemanticModel is { } model:
                    var profile = SessionProfileFacts.ExactFactoryProfile(direct, model, default) ?? throw new UnprovenOperand();
                    return type.GetSqlTypeCode(profile);
                case nameof(LogicalDataTypes.AsNullable) when type is SqlType<int> required: return required.AsNullable().Descriptor;
                case nameof(LogicalDataTypes.AsNotNull) when type is SqlType<int?> optional: return optional.AsNotNull().Descriptor;
                case nameof(LogicalDataTypes.AsNullableReference) when type is SqlType<string> text: return text.AsNullableReference().Descriptor;
                case nameof(LogicalDataTypes.AsNotNullReference) when type is SqlType<string?> maybeText: return maybeText.AsNotNullReference().Descriptor;
                case nameof(LogicalDataTypes.WithNullable):
                case nameof(LogicalDataTypes.WithNullability):
                    var destination = ClosedDescriptor(args[2], matcher, bindings);
                    return destination.ClrType == typeof(int) ? Change(SqlTypes.Define(destination, SqlTypes.Int32)) :
                        destination.ClrType == typeof(int?) ? Change(SqlTypes.Define(destination, SqlTypes.NullableInt32)) :
                        destination.ClrType == typeof(string) ? Change(SqlTypes.Define(destination, SqlTypes.Text)) : throw new UnprovenOperand();
                default: throw new UnprovenOperand();
            }

            SqlTypeDescriptor Change<TResult>(SqlType<TResult> destination) => (method.Name, args[1].ConstantValue) switch
            {
                (nameof(LogicalDataTypes.WithNullable), { HasValue: true, Value: bool flag }) => type.WithNullable(flag, destination).Descriptor,
                (nameof(LogicalDataTypes.WithNullability), { HasValue: true, Value: int value }) => type.WithNullability((SqlNullability)value, destination).Descriptor,
                _ => throw new UnprovenOperand()
            };
        }
    }
}
