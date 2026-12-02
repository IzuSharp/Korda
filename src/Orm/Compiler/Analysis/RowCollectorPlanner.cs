using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed partial class ScalarExpressionPlanner
{
    private static bool ClosedItemType(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => ClosedItemType(array.ElementType),
        INamedTypeSymbol named => !named.IsAnonymousType && !named.IsRefLikeType && named.TypeArguments.All(ClosedItemType) &&
            (named.ContainingType is null || ClosedItemType(named.ContainingType)),
        _ => false
    };

    private ScalarExpressionPlan? Collector(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var method = call.TargetMethod;
        if (method.ContainingType.Name != nameof(SqlRows) || method.Name is not ("ToRowArray" or "ToRowList") ||
            method.Arity < 1 || method.Parameters.Length != (method.Arity == 1 ? 2 : method.Arity) ||
            !ClosedItemType(method.TypeArguments[0]))
            return Reject(call, "ORMPC004", "The collector needs a fixed tuple of typed field selectors.");
        var source = call.Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
        if (!model.Compilation.IsSymbolAccessibleWithin(method.TypeArguments[0], model.Compilation.Assembly))
            return Reject(source.Value, "ORMPC005", "The generated collector helper cannot name this source element type.");
        if (FixedRowComparison.SequenceElements(source.Value) is not { } elements)
            return Reject(source.Value, "ORMPC004", "The collector source must prove its enumeration length.");

        bool variable = method.Arity == 1;
        var fieldArguments = call.Arguments.OrderBy(argument => argument.Parameter!.Ordinal).Skip(1).ToArray();
        var inputsToSelect = variable ? FixedRowComparison.SequenceElements(fieldArguments.Single().Value)
            : fieldArguments.Select(argument => argument.Value).ToImmutableArray();
        if (inputsToSelect is null)
            return Reject(fieldArguments[0].Value, "ORMPC004", "The collector requires a finite array of field selectors.");
        if (inputsToSelect.Value.IsEmpty)
        {
            try { SqlRows.ToRowArray(Array.Empty<int>(), Array.Empty<Func<int, IField>>()); }
            catch (KordaOrmException error) { return Reject(fieldArguments[0].Value, "ORMPC008", error.Message); }
        }
        var selectors = ImmutableArray.CreateBuilder<CollectorSelector>();
        foreach (var selector in inputsToSelect.Value)
        {
            if (selector is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } ||
                lambda.Body.Operations is not [IReturnOperation { ReturnedValue: { } body }] ||
                FixedRowComparison.UnwrapField(body) is not IInvocationOperation value ||
                value.TargetMethod.ContainingType.Name != nameof(Sql) || value.TargetMethod.Name != nameof(Sql.Value) ||
                value.TargetMethod.ReturnType is not INamedTypeSymbol { Name: "Field", TypeArguments: [var result] } ||
                ScalarValueType.Find(result) is not { } scalar)
                return Reject(selector, "ORMPC004", "The collector selector must create a typed SQL value directly.");
            var (capture, error) = matcher.Match(value.TargetMethod);
            if (error is not null || capture?.OperationId != "atom.a02.value" || capture.ReplayRecipeId is null)
                return Reject(value, error ?? "ORMPC012", "The selector has no typed capture recipe.");
            if (value.Arguments.Length == 2 && !KnownDescriptor(model,
                    value.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value, scalar.Member))
                return Reject(value, "ORMPC004", "The selector's declared SQL type must be known.");
            var descriptor = ScalarValueType.UsesInferredText(capture, value.TargetMethod)
                ? SqlTypes.NullableText.Descriptor : scalar.Descriptor;
            selectors.Add(new(value, capture, scalar, Metadata(result, model.Compilation, descriptor)));
        }
        int group = nextGroup++;
        var bound = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in call.Arguments)
            inputs.Add(Input(argument, bound, inputs.Count, EvaluationInputKind.Barrier, [], null));
        var freeze = model.Compilation.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture")
            .OfType<IMethodSymbol>().Single();
        var slots = ImmutableArray.CreateBuilder<GroupResultSlot>();
        var captures = ImmutableArray.CreateBuilder<RawOperandCapture>();
        var steps = ImmutableArray.CreateBuilder<int>();
        for (int i = 0; i < elements.Length; i++)
            for (int column = 0; column < selectors.Count; column++)
            {
                var selector = selectors[column];
                var type = ((INamedTypeSymbol)selector.Value.Type!).TypeArguments.Single();
                int ordinal = Captures.Count, step = Steps.Count;
                var expression = selector.Value.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
                Steps.Add(new(step, EvaluationStepKind.Capture, expression.Syntax.Span,
                    [.. inputs.Select(input => input.EvaluationStepOrdinal), .. steps.TakeLast(1)], type));
                int parameter = variable ? 1 : column + 1;
                Captures.Add(new(ordinal, type, selector.Descriptor, expression, bound, parameter,
                    freeze.Construct(type), "row.selector", step, slots.Count));
                slots.Add(new(slots.Count, ordinal, type, selector.Descriptor));
                captures.Add(new(parameter, ordinal));
                steps.Add(step);
            }
        groups.Add(new(group, bound, call.Syntax.Span, parentGroup, inputs.ToImmutable(), binding.EvaluationRecipeId,
            steps.ToImmutable(), new(group, GroupName(group), slots.ToImmutable())));
        return new(binding, call, null, null, [], captures.ToImmutable())
            { Collector = new(elements.Length, selectors.ToImmutable()) };
    }
}
