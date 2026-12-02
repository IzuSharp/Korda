using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private sealed record WindowParameter(int Ordinal) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => ParameterField(type, Ordinal);
    }

    private bool TryCaptureWindow(IInvocationOperation call, MethodBinding binding, out object? field)
    {
        field = null;
        if (!ReferenceEquals(call, CapturedCall) || binding.ResultRuleId != "window.captured" ||
            binding.EvaluationRecipeId != "capture-after-arguments" || call.TargetMethod.ContainingType.Name != nameof(Sql) ||
            binding.SemanticRecipeId != binding.ReplayRecipeId || binding.ReplayRecipeId != $"Korda.Orm.Sql.{call.TargetMethod.Name}")
            return false;
        var operands = new object?[call.Arguments.Length];
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
        {
            var parameter = argument.Parameter!;
            int ordinal = parameter.Ordinal;
            if (binding.ParameterRoles[ordinal].Role == ArgumentRole.SqlChild)
            {
                operands[ordinal] = Read(argument.Value, parameter.Type);
                continue;
            }
            var type = ScalarValueType.Find(parameter.Type);
            if (binding.ParameterRoles[ordinal].Role != ArgumentRole.RuntimeValue || type is null)
                throw new Unproved(argument, "ORMPC004", "The window input requires a registered scalar capture.");
            // LAG/LEAD freeze their raw fallback through the SQL type of the first field.
            bool fallback = ordinal == 2 && operands[0] is IField;
            var descriptor = fallback ? ((IField)operands[0]!).TypeDescriptor : type.Descriptor;
            int capture = slots.Count;
            slots.Add(new(capture, argument, descriptor, fallback ? StructuralInputType.ReceiverType : StructuralInputType.Numeric));
            operands[ordinal] = StructuralDocumentConstructor.WithType(descriptor, new WindowParameter(capture), argument);
        }
        field = StructuralWindowOperations.Apply(nameof(Sql), call.TargetMethod.Name, null, operands, call);
        CapturedSlots = slots.ToImmutable();
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
