using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record ConstantRank(int Key, object? Value);
internal sealed record ConstantPreference(ScalarValueType Rank, ImmutableArray<ConstantRank> Entries);

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? BuildPreference(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var method = call.TargetMethod;
        if (method.TypeArguments[0].SpecialType != SpecialType.System_Int32 || method.ContainingType.Name != nameof(PreferenceSort))
            return Reject(call, "ORMPC012", "The preference key needs a proved Int32 field.");
        var list = call.Arguments.Single(arg => arg.Parameter!.Ordinal == 1);
        var rank = ScalarValueType.Of(SqlTypes.Int32.Descriptor);
        var entries = ImmutableArray.CreateBuilder<ConstantRank>();
        if (method.TypeArguments.Length == 1)
        {
            if (FixedRowComparison.SequenceElements(list.Value) is not { } items ||
                items.Any(item => item.ConstantValue is not { HasValue: true, Value: int }))
                return Reject(list.Value, "ORMPC004", "The finite preference list needs constant keys to determine duplicate ranks.");
            var keys = items.Select(item => (int)item.ConstantValue.Value!).ToArray();
            entries.AddRange(PreferenceSort.RankedValues(keys, method.Name == nameof(PreferenceSort.SortDesc)).Select(pair => new ConstantRank(pair.Key, pair.Value)));
        }
        else
        {
            var witness = call.Arguments.Single(arg => arg.Parameter!.Ordinal == 2).Value;
            if (method.Parameters[2].Type is not INamedTypeSymbol { TypeArguments: [var carrier] } ||
                ScalarValueType.Find(carrier) is not { } result || !KnownDescriptor(model, witness, result.Member) ||
                result.Member is not (nameof(SqlTypes.Int32) or nameof(SqlTypes.NullableInt32) or nameof(SqlTypes.Text)))
                return Reject(witness, "ORMPC004", "The mapped preference requires a closed rank type.");
            rank = result;
            if (list.Value.ConstantValue is not { HasValue: true, Value: null })
            {
                if (FixedRowComparison.SequenceElements(list.Value) is not { } items)
                    return Reject(list.Value, "ORMPC004", "The mapped preferences require a fixed sequence of key/rank pairs.");
                foreach (var item in items)
                {
                    // Target-typed new has an implicit object-creation conversion even when the CLR types agree.
                    var pairValue = item is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion &&
                        SymbolEqualityComparer.Default.Equals(conversion.Type, conversion.Operand.Type) ? conversion.Operand : item;
                    if (pairValue is not IObjectCreationOperation { Type: INamedTypeSymbol pair, Arguments.Length: 2 } creation ||
                        !SymbolEqualityComparer.Default.Equals(pair.OriginalDefinition, model.Compilation.GetTypeByMetadataName("System.Collections.Generic.KeyValuePair`2")) ||
                        creation.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value.ConstantValue is not { HasValue: true, Value: int key })
                        return Reject(item, "ORMPC004", "The preference key and rank require a known standard key/value pair.");
                    var value = creation.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value;
                    while (value is IConversionOperation { OperatorMethod: null } rankConversion && !value.ConstantValue.HasValue) value = rankConversion.Operand;
                    if (!value.ConstantValue.HasValue || !(rank.Member switch
                    {
                        nameof(SqlTypes.Int32) => value.ConstantValue.Value is int,
                        nameof(SqlTypes.NullableInt32) => value.ConstantValue.Value is int or null,
                        _ => value.ConstantValue.Value is string
                    })) return Reject(value, "ORMPC004", "The preference rank must match its declared SQL descriptor.");
                    entries.Add(new(key, value.ConstantValue.Value));
                }
            }
        }
        int group = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        ScalarExpressionPlan? field = null;
        foreach (var arg in call.Arguments)
        {
            int start = Steps.Count;
            int nested = nextGroup;
            if (arg.Parameter!.Ordinal == 0 && (field = Build(arg.Value, group)) is null) return null;
            inputs.Add(Input(arg, operation, inputs.Count, arg.Parameter.Ordinal == 0 ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier,
                [.. Enumerable.Range(start, Steps.Count - start)], arg.Parameter.Ordinal == 0 ? nested : null));
        }
        var component = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
        if (component.Int32(field!).TypeDescriptor != SqlTypes.Int32.Descriptor)
            return Reject(call, "ORMPC012", "The preference key must use the registered portable SQL capture type.");
        var slots = ImmutableArray.CreateBuilder<GroupResultSlot>();
        var steps = ImmutableArray.CreateBuilder<int>();
        var raw = ImmutableArray.CreateBuilder<RawOperandCapture>();
        var snapshot = model.Compilation.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture").OfType<IMethodSymbol>().Single();
        foreach (var entry in entries)
        {
            Add(ScalarValueType.Of(SqlTypes.Int32.Descriptor));
            Add(rank);
        }
        groups.Add(new(group, operation, call.Syntax.Span, parentGroup, inputs.ToImmutable(), binding.EvaluationRecipeId,
            steps.ToImmutable(), new(group, GroupName(group), slots.ToImmutable())));
        return new(binding, call, new ConstantPreference(rank, entries.ToImmutable()), null, [field!], raw.ToImmutable());

        void Add(ScalarValueType type)
        {
            int ordinal = Captures.Count, step = Steps.Count;
            var carrier = type.Symbol(model.Compilation);
            Steps.Add(new(step, EvaluationStepKind.Capture, call.Syntax.Span, [.. inputs.Select(input => input.EvaluationStepOrdinal), .. steps], carrier));
            Captures.Add(new(ordinal, carrier, type.Descriptor, list.Value, operation, 1, snapshot.Construct(carrier), null, step, slots.Count));
            slots.Add(new(slots.Count, ordinal, carrier, type.Descriptor));
            steps.Add(step);
            raw.Add(new(1, ordinal));
        }
    }
}
