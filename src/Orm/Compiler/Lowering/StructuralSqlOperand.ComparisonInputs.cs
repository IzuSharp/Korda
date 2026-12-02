using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryCaptureComparison(IOperation source, out object? result)
    {
        if (TryReadMembership(source, out result)) return true;
        if (source is IInvocationOperation { Instance: { } instance, Arguments: [var upper] } finish && ReferenceEquals(finish, CapturedCall) &&
            matcher.Match(finish.TargetMethod).Binding is { ResultRuleId: "comparison.staged-upper", OperationId: "atom.a05.and.upper",
                SemanticRecipeId: "Korda.Orm.BetweenAndStep.And", ReplayRecipeId: "Korda.Orm.BetweenAndStep.And" } stageBinding)
        {
            if (ScalarValueType.Find(upper.Parameter!.Type) is not { } scalar ||
                Read(instance, instance.Type!) is not { } stage) throw ComparisonFailure(finish);
            var (predicate, descriptor) = ((Condition, SqlTypeDescriptor))StructuralDocumentConstructor.WithType(scalar.Descriptor,
                new CompleteRange(stage, scalar.Descriptor, finish), finish);
            CapturedSlots = [new(0, upper, descriptor, StructuralInputType.StagedUpper)];
            recipes.Add(stageBinding.ReplayRecipeId);
            IncludesStructuralQuery = true;
            result = predicate;
            return true;
        }
        if (source is IInvocationOperation quantified && ReferenceEquals(quantified, CapturedCall) &&
            matcher.Match(quantified.TargetMethod).Binding is { ResultRuleId: "comparison.captured-array" } arrayBinding)
        {
            var quantifiedMethod = quantified.TargetMethod;
            var declaration = quantified.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var values = quantified.Arguments.Single(a => a.Parameter!.Ordinal == 1);
            if (arrayBinding.ReplayRecipeId != arrayBinding.SemanticRecipeId ||
                arrayBinding.ReplayRecipeId != $"Korda.Orm.Sql.{quantifiedMethod.Name}" ||
                quantifiedMethod.Name is not (nameof(Sql.Any) or nameof(Sql.All)) ||
                Read(declaration.Value, declaration.Parameter!.Type) is not SqlTypeDescriptor element ||
                !IsWireElement(element) || values.Parameter!.Type is not IArrayTypeSymbol { Rank: 1 } array ||
                declaration.Parameter.Type.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.SqlArray`1") is not { } carrier)
                throw ComparisonFailure(quantified);
            var type = StructuralArrayType.Create(element, quantified);
            var arrayField = type.Parameter(true, 0);
            CapturedSlots = [new(0, values, arrayField.TypeDescriptor, StructuralInputType.QuantifiedArray)
                { ConvertedCarrier = carrier.Construct(array.ElementType) }];
            IncludesStructuralQuery = true;
            recipes.Add(arrayBinding.ReplayRecipeId);
            result = type.Quantify(quantified, arrayField);
            return true;
        }
        if (source is not IInvocationOperation call || !ReferenceEquals(call, CapturedCall) ||
            StructuralQueryCompiler.InputBinding(call, matcher) is not { ResultRuleId: "comparison.captured", ReplayRecipeId: { } recipe } binding)
            return false;
        var method = call.TargetMethod;
        if (recipe != binding.SemanticRecipeId || recipe != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}")
            throw ComparisonFailure(call);
        var arguments = new object?[method.Parameters.Length];
        var subject = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        if (Read(subject.Value, subject.Parameter!.Type) is not IField field) throw ComparisonFailure(subject);
        arguments[0] = field;
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        foreach (var operand in call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Skip(1))
        {
            int index = operand.Parameter!.Ordinal;
            if (binding.ParameterRoles[index].Role != ArgumentRole.RuntimeValue)
            {
                arguments[index] = Read(operand.Value, operand.Parameter.Type);
                continue;
            }
            var parameter = StructuralFieldDispatch.Visit(field, new ComparisonParameter(slots.Count), call);
            if (parameter is not IField typed) throw ComparisonFailure(operand);
            arguments[index] = typed;
            slots.Add(new(slots.Count, operand, typed.TypeDescriptor, StructuralInputType.FieldType));
        }
        result = StructuralFieldDispatch.Visit(field, new ClosedComparison(method.Name, arguments, null, call), call);
        IncludesStructuralQuery = true;
        recipes.Add(recipe);
        CapturedSlots = slots.ToImmutable();
        return true;
    }

    private sealed record CompleteRange(object Stage, SqlTypeDescriptor Canonical, IOperation At) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type)
        {
            if (Stage is not BetweenAndStep<T> range ||
                range.OperandType.Descriptor != Canonical && !(Canonical == SqlTypes.Text.Descriptor && range.OperandType.Descriptor == SqlTypes.NullableText.Descriptor))
                throw ComparisonFailure(At);
            return (range.And(ParameterField(range.OperandType, 0)), range.OperandType.Descriptor);
        }
    }

    private sealed record ComparisonParameter(int Ordinal) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => ParameterField(field.Type, Ordinal);
    }
}
