using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object GuardedModel(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, Func<IOperation, object?>? resolve = null)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var state = resolve is null ? Declaration(args[0], matcher, bindings) : resolve(args[0]);
        string name = call.TargetMethod.Name;
        object? value = state switch
        {
            UpdateBuilder update => name switch
            {
                nameof(MutationModel.GetTable) => update.GetTable(),
                nameof(MutationModel.WithTable) => update.WithTable(Required<Table>()),
                nameof(MutationModel.GetFrom) => update.GetFrom(),
                nameof(MutationModel.WithFrom) => update.WithFrom(Sources()),
                nameof(DmlOperations.From) => update.From(Sources()),
                nameof(DmlOperations.AddFrom) => update.AddFrom(Sources()),
                nameof(MutationModel.GetSet) => update.GetSet(),
                nameof(MutationModel.WithSet) => update.WithSet(ModelItems<MutationAssignment>(args[1], matcher, bindings)),
                nameof(MutationModel.GetWhere) => update.GetWhere(),
                nameof(MutationModel.WithWhere) => update.WithWhere(Predicate()),
                nameof(MutationModel.GetOrderBy) => update.GetOrderBy(),
                nameof(MutationModel.WithOrderBy) => update.WithOrderBy(ModelItems<MutationSort>(args[1], matcher, bindings)),
                nameof(DmlOperations.OrderBy) => update.OrderBy(Sorts()),
                nameof(DmlOperations.AddOrderBy) => update.AddOrderBy(Sorts()),
                nameof(DmlOperations.OrderByOrdinal) => update.OrderByOrdinal(Ordinals()),
                nameof(MutationModel.GetLimit) => update.GetLimit(),
                nameof(MutationModel.WithLimit) => update.WithLimit(Optional<MutationField>()),
                nameof(DmlOperations.Limit) => ClosedField(args[1], matcher, bindings) switch
                {
                    Field<int> i => update.Limit(i), Field<long> l => update.Limit(l), _ => throw new UnprovenOperand()
                },
                _ => throw new UnprovenOperand()
            },
            DeleteBuilder delete => name switch
            {
                nameof(MutationModel.GetFrom) => delete.GetFrom(),
                nameof(MutationModel.WithFrom) => delete.WithFrom(Required<Table>()),
                nameof(MutationModel.GetUsing) => delete.GetUsing(),
                nameof(MutationModel.WithUsing) => delete.WithUsing(Sources()),
                nameof(DmlOperations.Using) => delete.Using(Sources()),
                nameof(DmlOperations.AddUsing) => delete.AddUsing(Sources()),
                nameof(MutationModel.GetWhere) => delete.GetWhere(),
                nameof(MutationModel.WithWhere) => delete.WithWhere(Predicate()),
                nameof(MutationModel.GetOrderBy) => delete.GetOrderBy(),
                nameof(MutationModel.WithOrderBy) => delete.WithOrderBy(ModelItems<MutationSort>(args[1], matcher, bindings)),
                nameof(DmlOperations.OrderBy) => delete.OrderBy(Sorts()),
                nameof(DmlOperations.AddOrderBy) => delete.AddOrderBy(Sorts()),
                nameof(DmlOperations.OrderByOrdinal) => delete.OrderByOrdinal(Ordinals()),
                nameof(MutationModel.GetLimit) => delete.GetLimit(),
                nameof(MutationModel.WithLimit) => delete.WithLimit(Optional<MutationField>()),
                nameof(DmlOperations.Limit) => ClosedField(args[1], matcher, bindings) switch
                {
                    Field<int> i => delete.Limit(i), Field<long> l => delete.Limit(l), _ => throw new UnprovenOperand()
                },
                _ => throw new UnprovenOperand()
            },
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return value ?? MissingMetadataMember.Value;

        T Required<T>() where T : class => Declaration(args[1], matcher, bindings) as T ?? throw new UnprovenOperand();
        T? Optional<T>() where T : class => args[1].ConstantValue is { HasValue: true, Value: null } ? null :
            Declaration(args[1], matcher, bindings) switch { T known => known, MissingMetadataMember => null, _ => throw new UnprovenOperand() };
        Condition? Predicate() => args[1].ConstantValue is { HasValue: true, Value: null } ? null :
            args[1] is IInvocationOperation read && matcher.Match(read.TargetMethod).Binding?.ResultRuleId == "mutation.write-model"
                ? Optional<Condition>() : ClosedCondition(args[1], matcher, bindings);
        TableLike[] Sources() => [.. ModelItems<TableLike>(args[1], matcher, bindings)];
        SortField[] Sorts() => [.. Elements(args[1], "Korda.Orm.SortField").Select(v => ClosedSort(v, matcher, bindings))];
        int[] Ordinals() => [.. Elements(args[1], "int").Select(v => v.ConstantValue is { HasValue: true, Value: int n } ? n : throw new UnprovenOperand())];
    }

    private static SortField ClosedSort(IOperation term, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (term is not IInvocationOperation key || matcher.Match(key.TargetMethod).Binding is not { OperationId: "order.key" } sortBinding)
            throw new UnprovenOperand();
        var parts = key.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var direction = key.TargetMethod.Name switch
        {
            nameof(FieldOperations.Asc) => SortDirection.Ascending,
            nameof(FieldOperations.Desc) => SortDirection.Descending,
            nameof(SortFieldModel.SortDefault) => SortDirection.Default,
            _ => throw new UnprovenOperand()
        };
        var nulls = parts.Length == 1 ? NullOrder.Unspecified : parts[1].ConstantValue is { HasValue: true, Value: int n } ? (NullOrder)n : throw new UnprovenOperand();
        var result = FieldOperations.Order(ClosedField(parts[0], matcher, bindings), direction, nulls);
        bindings.Add(sortBinding);
        return result;
    }
}
