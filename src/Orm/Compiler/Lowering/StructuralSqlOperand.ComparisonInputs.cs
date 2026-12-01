using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryCaptureComparison(IOperation source, out object? result)
    {
        result = null;
        if (source is not IInvocationOperation call || !ReferenceEquals(call, CapturedCall) ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "comparison.captured", ReplayRecipeId: { } recipe } binding)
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

    private sealed record ComparisonParameter(int Ordinal) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => ParameterField(field.Type, Ordinal);
    }
}
