using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Lowering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object StandardMerge(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, Func<IOperation, object?>? resolve = null)
    {
        resolve ??= value => Declaration(value, matcher, bindings);
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object? state = method.ContainingType.Name == nameof(Sql) && method.Name == nameof(Sql.Set)
            ? null : resolve(call.Instance ?? args[0]);
        int i = call.Instance is null ? 1 : 0;
        object result = (state, method.Name) switch
        {
            (_, nameof(Sql.Set)) when method.ContainingType.Name == nameof(Sql) => Assignment(args[0], args[1]),
            (MergeAssignmentStep step, nameof(MergeOperations.Set)) when method.IsGenericMethod => step.Set(Assignment(args[i], args[i + 1])),
            (MergeAssigned assigned, nameof(MergeOperations.Set)) when method.IsGenericMethod => assigned.Set(Assignment(args[i], args[i + 1])),
            (MergeAssignmentStep step, nameof(MergeOperations.Set)) => step.Set(Assignments(args[i])),
            (MergeAssigned assigned, nameof(MergeOperations.Set)) => assigned.Set(Assignments(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.WhenMatchedThenUpdate)) => builder.WhenMatchedThenUpdate(),
            (MergeBuilder builder, nameof(MergeOperations.WhenNotMatchedThenInsert)) when args.Length == i => builder.WhenNotMatchedThenInsert(),
            (MergeExistingRow row, nameof(MergeOperations.ThenUpdate)) when args.Length == i => row.ThenUpdate(),
            (MergeExistingRow row, nameof(MergeOperations.ThenUpdate)) => row.ThenUpdate(Assignments(args[i])),
            (MergeNewRow row, nameof(MergeOperations.ThenInsert)) when args.Length == i => row.ThenInsert(),
            (MergeNewRow row, nameof(MergeOperations.OverridingSystemValue) or nameof(MergeOperations.OverridingUserValue)) =>
                StructuralFieldDispatch.Visit(ClosedField(args[i], matcher, bindings), new MergeIdentityOverride(row, method.Name), call)!,
            (MergeTarget target, nameof(MergeOperations.UsingDual)) => target.UsingDual(),
            (MergeTarget target, nameof(MergeTarget.Using)) => target.Using(Relation(args[i])),
            (WithMergeTarget target, nameof(WithMergeTarget.Using)) => target.Using(Relation(args[i])),
            (MergeSource source, nameof(MergeSource.On)) when method.Parameters[i].Type is IArrayTypeSymbol =>
                source.On(Elements(args[i], "Korda.Orm.Condition").Select(Condition).ToArray()),
            (MergeSource source, nameof(MergeSource.On)) => source.On(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.And)) => builder.And(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.Or)) => builder.Or(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.AndNot)) => builder.AndNot(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.OrNot)) => builder.OrNot(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.Where)) => builder.Where(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.DeleteWhere)) => builder.DeleteWhere(Condition(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.WhenMatched)) => builder.WhenMatched(Optional(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.WhenNotMatchedBySource)) => builder.WhenNotMatchedBySource(Optional(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.WhenNotMatchedByTarget)) => builder.WhenNotMatchedByTarget(Optional(args[i])),
            (MergeBuilder builder, nameof(MergeOperations.WhenMatchedThenDelete)) => builder.WhenMatchedThenDelete(),
            (MergeBuilder builder, nameof(MergeOperations.WhenNotMatchedThenInsert)) when args.Length > i =>
                builder.WhenNotMatchedThenInsert(Fields()),
            (MergeNewRow row, nameof(MergeOperations.ThenInsert)) when args.Length > i => row.ThenInsert(Fields()),
            (MergeExistingRow row, nameof(MergeOperations.ThenDelete)) => row.ThenDelete(),
            (MergeExistingRow row, nameof(MergeOperations.ThenDoNothing)) => row.ThenDoNothing(),
            (MergeNewRow row, nameof(MergeOperations.ThenDoNothing)) => row.ThenDoNothing(),
            (MergeNewRow row, nameof(MergeOperations.ThenInsertDefaultValues)) => row.ThenInsertDefaultValues(),
            (MergeInsertValuesN row, nameof(MergeOperations.Values)) => row.Values(Fields()),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result;

        Assignment[] Assignments(IOperation value) => [.. Elements(value, "Korda.Orm.Assignment")
            .Select(v => resolve(v) as Assignment ?? throw new UnprovenOperand())];
        Assignment Assignment(IOperation left, IOperation right) =>
            Sql.AssignField(ClosedField(left, matcher, bindings), ClosedField(right, matcher, bindings));
        TableLike Relation(IOperation value) => Declaration(value, matcher, bindings) as TableLike ?? throw new UnprovenOperand();
        Condition? Optional(IOperation value) => value.ConstantValue is { HasValue: true, Value: null } ? null : Condition(value);
        Condition Condition(IOperation value) => ClosedCondition(value, matcher, bindings);
        IField[] Fields()
        {
            var type = method.Parameters[i].Type;
            if (type is IArrayTypeSymbol or INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
                return [.. Elements(args[i], "Korda.Orm.IField").Select(value => ClosedField(value, matcher, bindings))];
            return [.. args.Skip(i).Select(value => ClosedField(value, matcher, bindings))];
        }
    }

    private sealed record MergeIdentityOverride(MergeNewRow Row, string Method) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> column) => Method == nameof(MergeOperations.OverridingUserValue)
            ? Row.OverridingUserValue(column) : Row.OverridingSystemValue(column);
    }

    private static Condition ClosedCondition(IOperation value, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (value is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } upcast)
            value = upcast.Operand;
        if (value.Type is INamedTypeSymbol { Name: "Field", Arity: 1 })
        {
            var field = ClosedField(value, matcher, bindings);
            if (field.TypeDescriptor.Id.Value != "boolean") throw new UnprovenOperand();
            var predicate = QueryProjection.Payload(field);
            return new(predicate.Node, predicate.Captured);
        }
        if (value is not IInvocationOperation test || matcher.Match(test.TargetMethod).Binding is not { } recipe)
            throw new UnprovenOperand();
        if (recipe.OperationId == "metadata.check.condition" || recipe.ResultRuleId is "ddl.constraint-model" or "merge.action-model" or "insert.closed-model" or "mutation.write-model")
            return Declaration(test, matcher, bindings) as Condition ?? throw new UnprovenOperand();
        var children = test.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var result = recipe.OperationId switch
        {
            "atom.a04.true" => Sql.True(),
            "atom.a04.false" => Sql.False(),
            "atom.a04.unknown" => Sql.Unknown(),
            "atom.a04.and" => ClosedCondition(children[0], matcher, bindings).And(ClosedCondition(children[1], matcher, bindings)),
            "atom.a04.or" => ClosedCondition(children[0], matcher, bindings).Or(ClosedCondition(children[1], matcher, bindings)),
            "atom.a04.not" => ClosedCondition(children[0], matcher, bindings).Not(),
            var operation when ScalarComparisonRecipe.Matches(operation) && children.Length == 2 &&
                test.TargetMethod.Parameters[1].Type.Name == "Field" =>
                (ClosedField(children[0], matcher, bindings), ClosedField(children[1], matcher, bindings)) switch
                {
                    (Field<int> left, Field<int> right) => ScalarComparisonRecipe.Apply(operation, left, right),
                    (Field<bool> left, Field<bool> right) => ScalarComparisonRecipe.Apply(operation, left, right),
                    (Field<bool?> left, Field<bool?> right) => ScalarComparisonRecipe.Apply(operation, left, right),
                    (Field<long> left, Field<long> right) => ScalarComparisonRecipe.Apply(operation, left, right),
                    (Field<string> left, Field<string> right) => ScalarComparisonRecipe.Apply(operation, left, right),
                    _ => throw new UnprovenOperand()
                },
            _ => throw new UnprovenOperand()
        };
        bindings.Add(recipe);
        return result;
    }
}
