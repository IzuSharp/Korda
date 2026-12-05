using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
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
            bool hasDefault = DocumentOption.StartsDefault(method) ||
                binding.OperationId is "document.default-on-empty" or "document.default-on-error";
            foreach (var argument in call.Arguments)
            {
                var parameter = argument.Parameter!;
                args[parameter.Ordinal] = hasDefault && parameter.Ordinal == 1
                    ? ReadDocumentDefault(argument.Value, parameter.Type)
                    : Read(argument.Value, parameter.Type);
            }
            value = StructuralDocumentConstructor.Outcome(method.Name, args, input);
            if (model || binding.OperationId == "document.returning")
                RecordReceiverOperation(binding, input, StructuralDocumentConstructor.ReceiverKind(args[0], input));
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private object? ReadDocumentDefault(IOperation input, ITypeSymbol type)
    {
        if (input is ILocalReferenceOperation column)
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            if (NameInspectionLiteral.ReadRetainedPhysicalColumn(column, matcher, bindings) is { } field)
            {
                recipes.AddRange(bindings.Select(binding => binding.ReplayRecipeId!));
                TableReads.Add(column);
                return field;
            }
        }
        return ReadOperatorOperand(input, type);
    }
}
