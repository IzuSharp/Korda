using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object OrderMetadata(IOperation operand, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var call = operand as IInvocationOperation;
        var source = call?.Arguments.Single().Value ?? (operand as IPropertyReferenceOperation)?.Instance
            ?? throw new UnprovenOperand();
        object result;
        if (binding.OperationId is "order.key.to-sql" or "order.key.to-keyword")
        {
            var direction = source.ConstantValue is { HasValue: true, Value: int raw } ? (SortDirection)raw :
                Declaration(source, matcher, bindings) is SortDirection known ? known : throw new UnprovenOperand();
            result = binding.OperationId == "order.key.to-sql" ? direction.ToSql() : direction.ToKeyword();
        }
        else
        {
            var term = ClosedOrderTerm(source, matcher, bindings);
            result = binding.OperationId switch
            {
                "order.key.get-field" or "order.directed.field" => term.GetField(),
                "order.key.get-name" => term.GetName(),
                "order.key.get-sort-order" => term.GetSortOrder(),
                "order.key.get-null-ordering" => term.GetNullOrdering(),
                "order.directed.term" => term,
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result;
    }

    private static SortField ClosedOrderTerm(IOperation operand, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if ((operand is IPropertyReferenceOperation || operand is IInvocationOperation recovered &&
            matcher.Match(recovered.TargetMethod).Binding?.OperationId == "order.model-operand") &&
            Declaration(operand, matcher, bindings) is SortField directed)
            return directed;
        if (operand is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { OperationId: "order.key" } binding)
            throw new UnprovenOperand();
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var key = call.TargetMethod.Parameters[0].Type.Name == nameof(SortField)
            ? ClosedOrderTerm(args[0], matcher, bindings)
            : new SortField(ClosedField(args[0], matcher, bindings), SortDirection.Default, NullOrder.Unspecified);
        var result = ApplyOrderTerm(call, key, i => ClosedField(args[i], matcher, bindings));
        bindings.Add(binding);
        return result;
    }

    private static SortField ApplyOrderTerm(IInvocationOperation call, SortField key, Func<int, IField> field)
    {
        int Number(int index) => call.Arguments.Single(a => a.Parameter?.Ordinal == index).Value.ConstantValue is { HasValue: true, Value: int number } ? number : throw new UnprovenOperand();
        return call.TargetMethod.Name switch
        {
            nameof(FieldOperations.Asc) => FieldOperations.Order(key.Field, SortDirection.Ascending, (NullOrder)Number(1)),
            nameof(FieldOperations.Desc) => FieldOperations.Order(key.Field, SortDirection.Descending, (NullOrder)Number(1)),
            nameof(OrderFields.Order) => key.WithSortOrder((SortDirection)Number(1)).WithNullOrdering((NullOrder)Number(2)),
            nameof(SortFieldModel.Sort) or nameof(SortFieldModel.WithSortOrder) => key.WithSortOrder((SortDirection)Number(1)),
            nameof(SortFieldModel.SortDefault) => key,
            nameof(SortFieldModel.NullsFirst) => key.NullsFirst(),
            nameof(SortFieldModel.NullsLast) => key.NullsLast(),
            nameof(SortFieldModel.WithNullOrdering) => key.WithNullOrdering((NullOrder)Number(1)),
            nameof(SortFieldModel.WithField) => key with { Field = field(1) },
            _ => throw new UnprovenOperand()
        };
    }
}
