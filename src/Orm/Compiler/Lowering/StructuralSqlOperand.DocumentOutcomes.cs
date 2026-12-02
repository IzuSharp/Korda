using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDocumentOutcome(IOperation input, out object? value)
    {
        value = null;
        if (input is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32,
                Operand.Type: { } sourceType, Operand: var source } && sourceType.ToDisplayString() == typeof(JsonPathOutcome).FullName &&
            sourceType.ContainingAssembly.Identity.GetDisplayName() == typeof(JsonPathOutcome).Assembly.FullName)
        {
            value = (int)(JsonPathOutcome)Read(source, sourceType)!;
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        var method = call.TargetMethod;
        bool closeStep = DocumentOption.DefaultStep(method);
        bool model = binding.ResultRuleId == "document.closed-outcome";
        bool fallbackOperand = DocumentScalar.OptionalDefault(binding.OperationId) ||
            binding.OperationId is "model.e13.jsonvalue.read-onemptydefault" or "model.e13.jsonvalue.read-onerrordefault";
        if (!model && !fallbackOperand && !DocumentOption.Matches(binding.OperationId) && !DocumentOption.StartsDefault(method)) return false;
        string owner = closeStep ? "JsonValueDefaultStep" : method.ContainingType.Name;
        if (binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{owner}.{method.Name}") return false;
        if (closeStep)
        {
            var step = call.Instance ?? throw new Unproved(input, "ORMPC004", "A JSON default requires a bound step.");
            if (Read(step, step.Type!) is not StructuralDocumentConstructor.IDefaultStep pending) throw new Unproved(step, "ORMPC004", "The JSON default step is not known.");
            value = pending.Complete(method.Name);
        }
        else
        {
            var args = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments) args[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            value = StructuralDocumentConstructor.Outcome(method.Name, args, input);
            if (model || binding.OperationId == "document.returning")
                RecordReceiverOperation(binding, input, StructuralDocumentConstructor.ReceiverKind(args[0], input));
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
