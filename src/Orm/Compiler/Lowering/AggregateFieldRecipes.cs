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
}
