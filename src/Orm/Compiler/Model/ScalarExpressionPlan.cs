using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ConditionalProjection(IConditionalOperation Source, ScalarExpressionPlan WhenTrue,
    ScalarExpressionPlan WhenFalse, int SelectorStep);

internal sealed record CollectorSelector(IInvocationOperation Value, MethodBinding Binding, ScalarValueType Carrier,
    SqlTypeDescriptor Descriptor);
internal sealed record FiniteRowCollector(int Count, ImmutableArray<CollectorSelector> Selectors);

internal sealed record RawOperandCapture(int ParameterOrdinal, int CaptureOrdinal);

// Operands follow parameter order. The evaluation groups retain source order independently.
internal sealed record ScalarExpressionPlan(MethodBinding Binding, IInvocationOperation Invocation,
    object? ConstantValue, int? CaptureOrdinal, ImmutableArray<ScalarExpressionPlan> Operands, ImmutableArray<RawOperandCapture> RawOperands)
{
    internal FiniteRowCollector? Collector { get; init; }
    internal MethodBinding? ReceiverProperty { get; init; }
    internal MethodBinding? RecordRowProperty { get; init; }
    internal ImmutableArray<string?> RecordConversions { get; init; }

    internal static bool IsQueryLayer(string? operation) => operation is "query.order" or "query.seek" or "query.limit" or "query.offset" or "query.fetch-percent" or "query.fetch-ties" or
        "set.union" or "set.unionall" or "set.except" or "set.exceptall" or "set.intersect" or "set.intersectall";

    internal bool IsQuery => IsQueryLayer(Binding.OperationId) || Binding.OperationId is "select.projection" or "select.distinct-projection" or "select.where" or "model.n01.multisetsource.read-query";

    internal IEnumerable<string> ReplayRecipes()
    {
        foreach (var operand in Operands)
            foreach (var recipe in operand.ReplayRecipes())
                yield return recipe;
        if (Collector is { } collector)
            foreach (var selector in collector.Selectors) yield return selector.Binding.ReplayRecipeId!;
        if (ReceiverProperty is { } property) yield return property.ReplayRecipeId!;
        yield return Binding.ReplayRecipeId!;
        if (RecordRowProperty is { } recordProperty) yield return recordProperty.ReplayRecipeId!;
    }
}
