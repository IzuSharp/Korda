using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal static class AggregateFieldRecipes
{
    internal static AggregateId? Function(MethodBinding binding)
    {
        AggregateId? aggregate = binding.OperationId switch
        {
            "aggregate.approxCountDistinct" => AggregateId.ApproxCountDistinct,
            "aggregate.approxCountLargeDistinct" => AggregateId.ApproxCountLargeDistinct,
            "aggregate.avg" => AggregateId.Avg,
            "aggregate.avgDistinct" => AggregateId.Avg,
            "aggregate.corr" => AggregateId.Corr,
            "aggregate.count" => AggregateId.Count,
            "aggregate.countDistinct" => AggregateId.Count,
            "aggregate.countLarge" => AggregateId.Count,
            "aggregate.countLargeDistinct" => AggregateId.Count,
            "aggregate.covarPop" => AggregateId.CovarPop,
            "aggregate.covarSamp" => AggregateId.CovarSamp,
            "aggregate.median" => AggregateId.Median,
            "aggregate.product" => AggregateId.Product,
            "aggregate.productDistinct" => AggregateId.Product,
            "aggregate.regrAvgX" => AggregateId.RegrAvgX,
            "aggregate.regrAvgY" => AggregateId.RegrAvgY,
            "aggregate.regrCount" => AggregateId.RegrCount,
            "aggregate.regrIntercept" => AggregateId.RegrIntercept,
            "aggregate.regrR2" => AggregateId.RegrR2,
            "aggregate.regrSXX" => AggregateId.RegrSXX,
            "aggregate.regrSXY" => AggregateId.RegrSXY,
            "aggregate.regrSYY" => AggregateId.RegrSYY,
            "aggregate.regrSlope" => AggregateId.RegrSlope,
            "aggregate.stddevPop" => AggregateId.StddevPop,
            "aggregate.stddevSamp" => AggregateId.StddevSamp,
            "aggregate.sum" => AggregateId.Sum,
            "aggregate.sumDistinct" => AggregateId.Sum,
            "aggregate.varPop" => AggregateId.VarPop,
            "aggregate.varSamp" => AggregateId.VarSamp,
            _ => null
        };
        if (aggregate is null || binding.SemanticRecipeId != binding.ReplayRecipeId) return null;
        string name = binding.OperationId!["aggregate.".Length..];
        string expected = "Korda.Orm.Sql." + char.ToUpperInvariant(name[0]) + name[1..];
        return binding.SemanticRecipeId == expected ? aggregate : null;
    }

    internal static Field<T> Build<T>(IMethodSymbol method, string? operation, AggregateId id, SqlType<T> result, IField[] arguments)
    {
        if (id is AggregateId.Sum or AggregateId.Avg)
        {
            var parameter = (INamedTypeSymbol)method.Parameters[0].Type;
            string inputId = ScalarValueType.Find(parameter.TypeArguments[0])!.Descriptor.Id.Value;
            var field = Sql.NumericAggregate(arguments[0], result, id == AggregateId.Sum ? FunctionId.Sum : FunctionId.Avg, inputId);
            return operation is "aggregate.sumDistinct" or "aggregate.avgDistinct" ? Sql.DistinctAggregate(field) : field;
        }
        if (id == AggregateId.Count && (arguments.Length == 0 || operation is "aggregate.count" or "aggregate.countDistinct"))
        {
            var nodes = arguments.Select(field => QueryProjection.Payload(field).Node).ToImmutableArray();
            return new(result, SqlSemanticBuilder.Function(FunctionId.Count, nodes, result.Descriptor, null,
                operation == "aggregate.countDistinct"), arguments.Aggregate(ParameterValues.Empty, (captured, field) =>
                    ParameterValues.MergeCaptured(captured, QueryProjection.Payload(field).Captured)));
        }
        if (id is AggregateId.Count or AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct)
            return Sql.AggregateField(id, result, operation == "aggregate.countLargeDistinct", null, arguments);
        return Sql.NumericSetAggregate(id, result, operation == "aggregate.productDistinct", arguments);
    }
}
