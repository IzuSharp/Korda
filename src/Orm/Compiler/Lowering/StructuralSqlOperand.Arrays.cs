using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private IField? ReadArrayColumn(Table table, string name, IOperation descriptor)
    {
        bool nullable = false;
        if (descriptor is IInvocationOperation lift &&
            lift.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ==
                "M:Korda.Orm.SqlTypes.Nullable``1(Korda.Orm.SqlType{``0})" &&
            lift.TargetMethod.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTypes).Assembly.FullName)
        {
            descriptor = lift.Arguments.Single().Value;
            nullable = true;
        }
        if (descriptor is not IPropertyReferenceOperation { Instance: { Type: { } declarationType } declaration } member ||
            member.Property.OriginalDefinition.GetDocumentationCommentId() != "P:Korda.Orm.SqlArrayType`2.Type" ||
            member.Property.ContainingAssembly.Identity.GetDisplayName() != typeof(SqlArrayType<,>).Assembly.FullName)
            return null;
        return Read(declaration, declarationType) is StructuralArrayType type ? type.Column(table, name, nullable) : null;
    }

    private sealed record SequencePosition(IField Array, Field<int> Index) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => SqlSemanticBuilder.SequenceElement(Array, Index, type);
    }

    private bool TryReadArray(IOperation input, out object? result)
    {
        if (TryReadArrayInputs(input, out result) || TryReadArrayLambda(input, out result)) return true;
        if (input is IPropertyReferenceOperation { Instance: { } owner, Property: var property } &&
            property.ContainingAssembly.Name == "Korda.Orm.Language" &&
            property.ContainingType.OriginalDefinition.ToDisplayString() == "Korda.Orm.SqlArrayType<TArray, T>" &&
            property.Name is "Type" or "Element" && Read(owner, owner.Type!) is StructuralArrayType array)
        {
            result = property.Name == "Type" ? array.Descriptor : array.Element;
            return true;
        }
        if (input is not IInvocationOperation call) return false;
        var method = call.TargetMethod;
        var binding = matcher.Match(method).Binding;
        if (method.ContainingAssembly.Name == "Korda.Orm.Language" && call.Arguments is [var type] &&
            (method.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.Sql.ArrayType``1(Korda.Orm.SqlType{``0})" ||
             binding?.ReplayRecipeId == "Korda.Orm.DataTypeOperations.Array") &&
            Read(type.Value, type.Parameter!.Type) is SqlTypeDescriptor element)
        {
            result = StructuralArrayType.Create(element, call);
            if (binding?.ReplayRecipeId is { } recipe) recipes.Add(recipe);
            return true;
        }
        if (binding?.ResultRuleId is "array.captured-value" or "array.parameter")
        {
            if (call.Instance is not { } declaration || call.Arguments is not [var inputValue] ||
                Read(declaration, declaration.Type!) is not StructuralArrayType shape) throw UnprovedInput(call);
            if (binding.ResultRuleId == "array.parameter")
            {
                if (windowHandles is null || Read(inputValue.Value, inputValue.Parameter!.Type) is not IField field ||
                    shape.Descriptor != field.TypeDescriptor) throw UnprovedInput(inputValue);
                result = field;
            }
            else
            {
                if (!ReferenceEquals(CapturedCall, call) || ArrayCaptureCarrier.Keyword(shape.Descriptor) is null ||
                    !IsWireElement(shape.Element)) throw UnprovedInput(inputValue);
                result = shape.Parameter(true, 0);
                CapturedSlots = [new(0, inputValue, shape.Descriptor, StructuralInputType.ArrayType)];
            }
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        if (binding?.ReplayRecipeId == "Korda.Orm.SqlFieldOperand.AsField" && call.Instance is { } receiver &&
            call.Arguments is [var requested] && Read(receiver, receiver.Type!) is SqlFieldOperand operand)
        {
            if (requested.Value is IPropertyReferenceOperation { Instance: { } arraySource, Property.Name: "Type" } get &&
                get.Property.ContainingAssembly.Name == "Korda.Orm.Language" &&
                get.Property.ContainingType.OriginalDefinition.ToDisplayString() == "Korda.Orm.SqlArrayType<TArray, T>" &&
                Read(arraySource, arraySource.Type!) is StructuralArrayType declared)
                result = declared.Recover(operand);
            else if (Read(requested.Value, requested.Parameter!.Type) is SqlTypeDescriptor descriptor)
                result = StructuralArrayModel.RecoverField(operand, descriptor, call);
            else throw new Unproved(input, "ORMPC004", "The field requires its original SQL type.");
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (binding?.ResultRuleId == "advanced.array-position")
        {
            if (!ReferenceEquals(CapturedCall, call) || method.ReturnType is not INamedTypeSymbol { TypeArguments: [var carrier] })
                throw UnprovedInput(call);
            IField? source = null;
            SqlTypeDescriptor? output = null;
            foreach (var argument in call.Arguments)
            {
                switch (argument.Parameter!.Ordinal)
                {
                    case 0:
                        source = Read(argument.Value, argument.Parameter.Type) as IField ?? throw UnprovedInput(argument);
                        break;
                    case 1:
                        CapturedSlots = [new(0, argument, SqlTypes.Int32.Descriptor, StructuralInputType.Int32)];
                        break;
                    case 2 when argument.Value.ConstantValue is not { HasValue: true, Value: null }:
                        output = Read(argument.Value, argument.Parameter.Type) as SqlTypeDescriptor ?? throw UnprovedInput(argument);
                        break;
                }
            }
            if (output is null && method.Arity == 2) throw UnprovedInput(call);
            output ??= ScalarValueType.Find(carrier)?.Descriptor;
            if (output is not null && method.Arity == 1 && carrier.IsReferenceType)
                output = output with { Nullability = SqlNullability.Nullable };
            if (source is null || output is null) throw UnprovedInput(call);
            if (!SqlSemanticBuilder.Effects(QueryProjection.Payload(source).Node).CanDuplicate)
                throw new Unproved(call, "ORMPC004", "A sequence-position template requires a repeatable SQL array operand.");
            result = StructuralDocumentConstructor.WithType(output, new SequencePosition(source, ParameterField(SqlTypes.Int32, 0)), call);
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        if (binding?.ResultRuleId == "advanced.array-membership")
        {
            var operands = new IField[2];
            foreach (var argument in call.Arguments)
                operands[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type) as IField
                    ?? throw UnprovedInput(argument);
            result = SqlSemanticBuilder.ScalarArrayMembership(operands[0], operands[1]);
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        if (binding?.ResultRuleId != "array.closed" || binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}")
            return false;

        var values = new object?[call.TargetMethod.Parameters.Length];
        foreach (var argument in call.Arguments)
            values[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        result = method.ContainingType.Name switch
        {
            nameof(Sql) when values is [StructuralArrayType declared, ..] => declared.Apply(call, values),
            nameof(ArrayModelOperations) => StructuralArrayModel.Apply(method.Name, values, call),
            _ => throw new Unproved(input, "ORMPC004", "The array expression requires a known constructor or model operation.")
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
