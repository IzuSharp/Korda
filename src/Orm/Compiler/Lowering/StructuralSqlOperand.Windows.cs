using Korda.Orm.Generation.Compatibility;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadWindow(IOperation input, out object? value)
    {
        value = null;
        var method = input switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            IPropertyReferenceOperation property => property.Property.GetMethod,
            _ => null
        };
        if (input is IInvocationOperation window && method is not null && matcher.Match(method).Binding is { } captured &&
            TryCaptureWindow(window, captured, out value)) return true;
        if (method is null || matcher.Match(method).Binding is not { } binding ||
            !(binding.ResultRuleId == "window.closed" || windowHandles is not null && binding.ResultRuleId == "window.parameter" || windowInput is not null && binding.ResultRuleId == "window.mixed") ||
            binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}") return false;

        if (binding.OperationId == "model.e07.getAggregateFields" &&
            input is IInvocationOperation { Arguments: [{ Value: IInvocationOperation aggregate }] } &&
            matcher.Match(aggregate.TargetMethod).Binding is { ResultRuleId: "nested.collection" } bag &&
            bag.OperationId is "nested.multiset-agg" or "nested.multiset-agg-distinct" &&
            bag.SemanticRecipeId == bag.ReplayRecipeId && bag.ReplayRecipeId == $"Korda.Orm.Sql.{aggregate.TargetMethod.Name}")
        {
            var arguments = new object?[aggregate.Arguments.Length];
            foreach (var argument in aggregate.Arguments)
                arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            bool variable = ScalarFieldCompiler.VariableAggregate(aggregate.TargetMethod);
            IField[] fields = variable && arguments is [IEnumerable<IField> list] ? [.. list] :
                FixedRowComparison.PositionalAggregate(aggregate.TargetMethod) && arguments.All(item => item is IField)
                    ? [.. arguments.Cast<IField>()] : throw new Unproved(aggregate, "ORMPC004", "Multiset fields require an ordered, finite row.");
            var projection = variable ? Sql.SelectDynamic(fields).Projection : QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: true);
            var collection = (INamedTypeSymbol)((INamedTypeSymbol)aggregate.Type!).TypeArguments.Single();
            var descriptor = SqlTypeDescriptor.FromMetadata(new("nested.collection"), new(PortableTypeIdentity.FromSymbol(collection)), SqlNullability.NonNull, new());
            var node = SqlSemanticBuilder.CollectionAggregate(QueryProjection.Items(projection),
                PortableTypeIdentity.FromSymbol(collection.TypeArguments.Single()), null, descriptor, bag.OperationId == "nested.multiset-agg-distinct");
            value = AggregateModel.ReadFields(node, projection.Captured);
            recipes.Add(bag.ReplayRecipeId);
        }
        else if (input is IInvocationOperation call)
        {
            var receiver = call.Instance is null ? null : Read(call.Instance, call.Instance.Type!);
            var arguments = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            value = StructuralWindowOperations.Apply(method.ContainingType.Name, method.Name, receiver, arguments, call);
        }
        else
        {
            value = method.Name switch
            {
                "get_CurrentRow" => WindowBound.CurrentRow,
                "get_UnboundedPreceding" => WindowBound.UnboundedPreceding,
                "get_UnboundedFollowing" => WindowBound.UnboundedFollowing,
                _ => throw new Unproved(input, "ORMPC004", "The frame boundary requires a known window bound.")
            };
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
