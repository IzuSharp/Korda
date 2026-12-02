using System.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryInspect(IOperation input, out object? result)
    {
        if (TryReadJsonQuery(input, out result)) return true;
        if (TryReadIndexInspection(input, out result)) return true;
        if (input is IPropertyReferenceOperation { Property.Name: nameof(SqlTypeId.Value), Instance: IPropertyReferenceOperation
              { Property.Name: nameof(SqlTypeDescriptor.Id), Instance: { } typeSource } id } descriptorValue &&
            descriptorValue.Property.ContainingType.ToDisplayString() == typeof(SqlTypeId).FullName &&
            id.Property.ContainingType.ToDisplayString() == typeof(SqlTypeDescriptor).FullName &&
            descriptorValue.Property.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTypeId).Assembly.FullName &&
            id.Property.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTypeDescriptor).Assembly.FullName &&
            Read(typeSource, typeSource.Type!) is SqlTypeDescriptor descriptor)
        {
            result = descriptor.Id.Value;
            return true;
        }
        if (input is IInvocationOperation call &&
            matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "ddl.inspection" } binding &&
            binding.SemanticRecipeId == binding.ReplayRecipeId && binding.ReplayRecipeId == "Korda.Orm.DdlModel." + call.TargetMethod.Name)
        {
            StructuralDdlBuilder? builder = null;
            var values = new object?[call.Arguments.Length - 1];
            foreach (var argument in call.Arguments)
            {
                int ordinal = argument.Parameter!.Ordinal;
                if (ordinal != 0) values[ordinal - 1] = Read(argument.Value, argument.Parameter.Type);
                else if (argument.Value is IInvocationOperation source)
                {
                    builder = StaticDdlCompiler.Builder(source, matcher, recipes, this, out var failure);
                    if (builder is null) throw new Unproved(source, failure?.Code ?? "ORMPC004", "The inspected DDL builder must be structural.");
                }
            }
            if (builder is null) throw new Unproved(call, "ORMPC004", "The inspected DDL builder must be structural.");
            if (binding.OperationId is { } operation)
                result = builder.Inspect(operation);
            else
            {
                RecordReceiverOperation(binding, call, builder.ModelKind);
                result = builder.InvokeModelMember(call.TargetMethod.Name, values);
            }
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (input is IPropertyReferenceOperation { Property.GetMethod: { } getter, Instance: { } owner } read &&
            matcher.Match(getter).Binding is { } member)
        {
            if (member.ReplayRecipeId == "Korda.Orm.JoinPath.get_Endpoint" &&
                member.ResultRuleId == "relation.closed-join" && Read(owner, owner.Type!) is JoinPath path)
            {
                IncludesStructuralQuery = true;
                result = path.Endpoint;
            }
            else if (member.ReplayRecipeId == "Korda.Orm.SqlKeyword.get_Text" &&
                Read(owner, owner.Type!) is SqlKeyword keyword)
                result = keyword.Text;
            if (result is not null)
            {
                recipes.Add(member.ReplayRecipeId!);
                return true;
            }
        }
        if (input is IIsPatternOperation pattern)
        {
            bool negate = pattern.Pattern is INegatedPatternOperation;
            var test = negate ? ((INegatedPatternOperation)pattern.Pattern).Pattern : pattern.Pattern;
            if (test is not IConstantPatternOperation { Value: { } expected } || pattern.Value.Type is not { } type) return false;
            var actual = Read(pattern.Value, type);
            if (expected.ConstantValue is { HasValue: true, Value: null }) result = actual is null;
            else if (actual is char c && expected.ConstantValue is { HasValue: true, Value: char testChar }) result = c == testChar;
            else if (actual is SqlDependencyMode mode && Read(expected, type) is SqlDependencyMode value) result = mode == value;
            else return false;
            if (negate) result = !(bool)result;
            return true;
        }
        if (input is IPropertyReferenceOperation { Instance: { } receiver, Property.Name: "IsEmpty" or "Length" } property &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            property.Property.ContainingAssembly.Name == "System.Collections.Immutable" &&
            Read(receiver, receiver.Type!) is ICollection items)
        {
            result = property.Property.Name == "IsEmpty" ? (object)(items.Count == 0) : items.Count;
            return true;
        }
        return false;
    }
}
