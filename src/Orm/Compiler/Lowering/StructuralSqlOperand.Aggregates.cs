using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadAggregate(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        var method = call.TargetMethod;
        if (binding.ResultRuleId == "metadata.star" && method.Name == nameof(Sql.Asterisk) &&
            binding.ReplayRecipeId == binding.SemanticRecipeId &&
            binding.ReplayRecipeId == $"Korda.Orm.{method.ContainingType.Name}.{method.Name}")
        {
            var args = Arguments();
            result = args switch
            {
                [] => Sql.Asterisk(),
                [IField[] fields] => Sql.Asterisk(fields),
                [TableLike table, IField[] fields] => table.Asterisk(fields),
                _ => throw StructuralSetAggregate.Unknown(call)
            };
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }
        if (binding.ResultRuleId == binding.OperationId + ".result" && method.Arity == 2 && call.Arguments.Length == 2 &&
            AggregateFieldRecipes.Function(binding) is { } statistic &&
            statistic is AggregateId.Corr or AggregateId.CovarPop or AggregateId.CovarSamp or AggregateId.RegrAvgX or
                AggregateId.RegrAvgY or AggregateId.RegrCount or AggregateId.RegrIntercept or AggregateId.RegrR2 or
                AggregateId.RegrSlope or AggregateId.RegrSXX or AggregateId.RegrSXY or AggregateId.RegrSYY)
        {
            if (Arguments() is not [IField y, IField x]) throw StructuralSetAggregate.Unknown(call);
            result = statistic == AggregateId.RegrCount
                ? Sql.NumericSetAggregate(statistic, SqlTypes.Int64, false, y, x)
                : Sql.NumericSetAggregate(statistic, SqlTypes.NullableFloat64, false, y, x);
            recipes.Add(binding.ReplayRecipeId!);
            IncludesStructuralQuery = true;
            return true;
        }
        if (binding.ResultRuleId is "aggregate.filter" or "aggregate.deferred-mode" &&
            binding.ReplayRecipeId == binding.SemanticRecipeId && binding.ReplayRecipeId == $"Korda.Orm.{method.ContainingType.Name}.{method.Name}")
        {
            if (binding.ResultRuleId == "aggregate.filter")
            {
                var filterOperands = Arguments();
                result = StructuralFieldDispatch.Visit(filterOperands[0], new StructuralSetAggregate.Filter(filterOperands, call), call);
            }
            else if (method.ContainingType.Name == nameof(Sql) && method.Name == nameof(Sql.Mode) && call.Arguments.IsEmpty)
                result = Sql.Mode();
            else if (call.Instance is { } receiver && Read(receiver, receiver.Type!) is OrderedAggregateFunctionOfDeferredType &&
                Arguments() is [IField key, SortDirection direction, NullOrder nulls])
            {
                object mode = StructuralSetAggregate.Scalar(nameof(Sql.Mode), [key], call);
                result = StructuralFieldDispatch.Visit(mode, new StructuralSetAggregate.OrderMode(key, direction, nulls), call);
            }
            else throw StructuralSetAggregate.Unknown(call);
            recipes.Add(binding.ReplayRecipeId);
            IncludesStructuralQuery = true;
            return true;
        }
        if (binding.ResultRuleId is not ("aggregate.row-count" or "aggregate.stored-value" or "aggregate.boolean-value" or "aggregate.text-value" or "aggregate.table-count" or "aggregate.closed-model") ||
            binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}") return false;
        var operands = Arguments();
        result = binding.ResultRuleId switch
        {
            "aggregate.row-count" when operands is [RowExpressionN row] => method.Name == nameof(Sql.CountDistinct)
                ? Sql.CountDistinct(row) : Sql.CountLargeDistinct(row),
            "aggregate.closed-model" => StructuralFieldDispatch.Visit(operands[0], new StructuralAggregateModel(method.Name, operands, call), call),
            "aggregate.table-count" => StructuralSetAggregate.Count(method.Name, operands[0], call),
            "aggregate.boolean-value" => StructuralSetAggregate.Boolean(method.Name, operands[0], call),
            "aggregate.stored-value" => StructuralSetAggregate.Scalar(method.Name, operands, call),
            "aggregate.text-value" => StructuralFieldDispatch.Visit(operands[0], new StructuralSetAggregate.Text(method.Name, operands, call), call),
            _ => throw StructuralSetAggregate.Unknown(call)
        };
        if (!binding.ReceiverOperations.IsEmpty)
            RecordReceiverOperation(binding, input, StructuralAggregateModel.Receiver(method.Name, operands[0], call));
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;

        object?[] Arguments()
        {
            var values = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                values[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            return values;
        }
    }
}
