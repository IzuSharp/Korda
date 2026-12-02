using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object DeclaredMergeModel(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var receiver = Declaration(call.Instance ?? args[0], matcher, bindings);
        var method = call.TargetMethod.Name;
        if (!binding.ReceiverOperations.IsEmpty && receiver is MergeModelAction model)
        {
            string kind = model.Clause.Match switch
            {
                MergeMatchKind.Matched => "matched",
                MergeMatchKind.NotMatchedByTarget => "not-matched",
                MergeMatchKind.NotMatchedBySource => "not-matched-by-source",
                _ => throw new UnprovenOperand()
            };
            var selected = binding.ReceiverOperations.SingleOrDefault(route => route.ReceiverKind == kind) ?? throw new UnprovenOperand();
            binding = binding with { OperationId = selected.OperationId, AvailabilityId = selected.AvailabilityId };
        }
        object? result = receiver switch
        {
            MergeBuilder merge => method switch
            {
                nameof(MutationModel.GetInto) => merge.GetInto(),
                nameof(MutationModel.WithInto) => merge.WithInto(Known<Table>(args[1])),
                nameof(MutationModel.GetUsing) => merge.GetUsing(),
                nameof(MutationModel.WithUsing) => merge.WithUsing(Known<TableLike>(args[1])),
                nameof(MutationModel.GetOn) => merge.GetOn(),
                nameof(MutationModel.WithOn) => merge.WithOn(ClosedCondition(args[1], matcher, bindings)),
                nameof(MutationModel.GetWhenMatched) => merge.GetWhenMatched(),
                nameof(MutationModel.WithWhenMatched) => merge.WithWhenMatched(ModelItems<MergeModelAction>(args[1], matcher, bindings)),
                nameof(MutationModel.GetWhenNotMatched) => merge.GetWhenNotMatched(),
                nameof(MutationModel.WithWhenNotMatched) => merge.WithWhenNotMatched(ModelItems<MergeModelAction>(args[1], matcher, bindings)),
                nameof(MutationModel.GetWhenNotMatchedBySource) => merge.GetWhenNotMatchedBySource(),
                nameof(MutationModel.WithWhenNotMatchedBySource) => merge.WithWhenNotMatchedBySource(ModelItems<MergeModelAction>(args[1], matcher, bindings)),
                _ => throw new UnprovenOperand()
            },
            MergeModelAction action => method switch
            {
                nameof(MergeModelAction.GetWhere) => action.GetWhere(),
                nameof(MergeModelAction.WithWhere) => action.WithWhere(args[0].ConstantValue is { HasValue: true, Value: null }
                    ? null : ClosedCondition(args[0], matcher, bindings)),
                nameof(MergeModelAction.GetDelete) => action.GetDelete(),
                nameof(MergeModelAction.WithDelete) => action.WithDelete(args[0].ConstantValue is { HasValue: true, Value: bool b } ? b : throw new UnprovenOperand()),
                nameof(MergeModelAction.GetColumns) => action.GetColumns(),
                nameof(MergeModelAction.WithColumns) => action.WithColumns(ModelItems<MutationField>(args[0], matcher, bindings)),
                nameof(MergeModelAction.GetUpdateSet) => action.GetUpdateSet(),
                nameof(MergeModelAction.WithUpdateSet) => action.WithUpdateSet(ModelItems<MutationAssignment>(args[0], matcher, bindings)),
                nameof(MergeModelAction.GetValues) => action.GetValues(),
                nameof(MergeModelAction.WithValues) => action.WithValues(ModelItems<MutationRow>(args[0], matcher, bindings)),
                _ => throw new UnprovenOperand()
            },
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        T Known<T>(IOperation value) where T : class => Declaration(value, matcher, bindings) as T ?? throw new UnprovenOperand();
    }

    private static IEnumerable<T> ModelItems<T>(IOperation input, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
        where T : class
    {
        var source = input is IConversionOperation { OperatorMethod: null } conversion ? conversion.Operand : input;
        if (Declaration(source, matcher, bindings) is ImmutableArray<T> known) return known;
        return Elements(input, "Korda.Orm." + typeof(T).Name).Select(item => Declaration(item, matcher, bindings) as T ?? throw new UnprovenOperand());
    }
}
