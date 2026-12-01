using System.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralDdlArgument
{
    private bool TryInspect(IOperation input, out object? result)
    {
        result = null;
        if (input is IInvocationOperation { Arguments: [{ Value: IInvocationOperation source }] } call &&
            matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "ddl.inspection", OperationId: { } operation } binding &&
            binding.SemanticRecipeId == binding.ReplayRecipeId && binding.ReplayRecipeId == "Korda.Orm.DdlModel." + call.TargetMethod.Name)
        {
            var builder = StaticDdlCompiler.Builder(source, matcher, recipes, this, out var failure);
            if (builder is null) throw new Unproved(source, failure?.Code ?? "ORMPC004", "The inspected DDL builder must be structural.");
            result = builder.Inspect(operation);
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (input is IIsPatternOperation pattern)
        {
            bool negate = pattern.Pattern is INegatedPatternOperation;
            var test = negate ? ((INegatedPatternOperation)pattern.Pattern).Pattern : pattern.Pattern;
            if (test is not IConstantPatternOperation { Value: { } expected } || pattern.Value.Type is not { } type) return false;
            var actual = Read(pattern.Value, type);
            if (expected.ConstantValue is { HasValue: true, Value: null }) result = actual is null;
            else if (actual is SqlDependencyMode mode && Read(expected, type) is SqlDependencyMode value) result = mode == value;
            else return false;
            if (negate) result = !(bool)result;
            return true;
        }
        if (input is IPropertyReferenceOperation { Instance: { } receiver, Property.Name: "IsEmpty" } property &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            property.Property.ContainingAssembly.Name == "System.Collections.Immutable" &&
            Read(receiver, receiver.Type!) is ICollection items)
        {
            result = items.Count == 0;
            return true;
        }
        return false;
    }
}
