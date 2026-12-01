using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal static class TemporalFieldRecipes
{
    internal static FunctionId? Function(MethodBinding binding)
    {
        var function = Lookup(binding.OperationId);
        if (function is null || binding.SemanticRecipeId != binding.ReplayRecipeId) return null;
        string recipe = "Korda.Orm.Sql." + function.Value;
        return binding.SemanticRecipeId == recipe || binding.SemanticRecipeId == recipe + "Nullable" ? function : null;
    }

    private static FunctionId? Lookup(string? operation) => operation switch
    {
        "duration.localDateTimeDiff" => FunctionId.LocalDateTimeDiff,
        "duration.timestampDiff" => FunctionId.TimestampDiff,
        "temporal.dateAdd" => FunctionId.DateAdd,
        "temporal.dateSub" => FunctionId.DateSub,
        "temporal.dateDiff" => FunctionId.DateDiff,
        "temporal.localDateAdd" => FunctionId.LocalDateAdd,
        "temporal.localDateSub" => FunctionId.LocalDateSub,
        "temporal.localDateDiff" => FunctionId.LocalDateDiff,
        "temporal.timestampAdd" => FunctionId.TimestampAdd,
        "temporal.timestampSub" => FunctionId.TimestampSub,
        "temporal.timestampDiff" => FunctionId.TimestampDiff,
        "temporal.localDateTimeAdd" => FunctionId.LocalDateTimeAdd,
        "temporal.localDateTimeSub" => FunctionId.LocalDateTimeSub,
        "temporal.localDateTimeDiff" => FunctionId.LocalDateTimeDiff,
        "temporal.extract" => FunctionId.Extract,
        "temporal.extractLarge" => FunctionId.ExtractLarge,
        "temporal.trunc" => FunctionId.Trunc,
        _ => null
    };
}
