using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record WindowValueCall(WindowSpec? Specification, string? SpecificationReplay);

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? BuildValueWindow(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        int group = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var method = call.TargetMethod;
        if (binding.SemanticRecipeId != binding.ReplayRecipeId || binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}")
            return Reject(call, "ORMPC012", "The window requires its original semantic and replay methods.");
        var children = new ScalarExpressionPlan?[method.Parameters.Length];
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        var types = new Dictionary<int, SqlTypeDescriptor>();
        var constants = ImmutableArray.CreateBuilder<MethodBinding>();
        WindowSpec? spec = null;
        string? regenerate = null;
        foreach (var argument in call.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal, start = Steps.Count, nested = nextGroup;
            var parameter = argument.Parameter;
            var kind = EvaluationInputKind.RawValue;
            if (method.Name == "Over" && ordinal == 1)
            {
                if (ReadSpec(argument.Value) is not { } recipe)
                    return Reject(argument.Value, "ORMPC004", "The captured window requires a known specification.");
                (spec, regenerate) = recipe;
                kind = EvaluationInputKind.Barrier;
            }
            else if (parameter.Type is INamedTypeSymbol { Name: nameof(Field<int>), TypeArguments: [var carrier] })
            {
                if (!SupportsWindowCarrier(ScalarValueType.Find(carrier)))
                    return Reject(argument.Value, "ORMPC012", "The input field requires a known portable window carrier.");
                if ((children[ordinal] = Build(argument.Value, group)) is null) return null;
                kind = EvaluationInputKind.NestedResult;
            }
            else if (ScalarValueType.Find(parameter.Type) is { } raw && SupportsWindowCarrier(raw))
                types.Add(ordinal, raw.Descriptor);
            else return Reject(argument.Value, "ORMPC012", "The window value requires its exact SQL capture type.");
            inputs.Add(Input(argument, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)],
                kind == EvaluationInputKind.NestedResult ? nested : null));
        }

        // A raw fallback is captured by the original method with the first field's SQL type,
        // including its reference nullability, after C# has evaluated every argument.
        if (method.Parameters.Length == 3 && types.ContainsKey(2))
        {
            var compiler = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            var source = children[0]!;
            var carrier = (INamedTypeSymbol)method.Parameters[0].Type;
            var inputType = compiler.ProjectedField(source, ScalarValueType.Find(carrier.TypeArguments[0])!, null).TypeDescriptor;
            if (inputType != types[2] && !(inputType == SqlTypes.NullableText.Descriptor && types[2] == SqlTypes.Text.Descriptor))
                return Reject(call, "ORMPC012", "The window fallback needs a registered capture with the source SQL type.");
            types[2] = inputType;
        }
        var captures = FinishGroup(call, binding, operation, inputs, group, parentGroup, rawTypes: types);
        return new ScalarExpressionPlan(binding, call, new WindowValueCall(spec, regenerate), null,
            [.. children.OfType<ScalarExpressionPlan>()], captures) { ConstantBindings = constants.ToImmutable() };

        (WindowSpec, string)? ReadSpec(IOperation value)
        {
            if (value is not IInvocationOperation build || matcher.Match(build.TargetMethod).Binding is not { } step) return null;
            if (build.Arguments.IsEmpty && step.ReplayRecipeId == "Korda.Orm.Sql.Window")
            {
                constants.Add(step);
                return (Sql.Window(), "global::Korda.Orm.Sql.Window()");
            }
            if (step.ReplayRecipeId != "Korda.Orm.RelationalOperations.OrderBy" || build.Arguments.Length != 2)
                return null;
            var source = build.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
            var sort = build.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value;
            if (ReadSpec(source) is not { } previous || FixedRowComparison.SequenceElements(sort) is not { } elements) return null;
            var fields = new List<SortField>();
            var replays = new List<string>();
            foreach (var element in elements)
            {
                if (element is not IInvocationOperation key || matcher.Match(key.TargetMethod).Binding is not { } direction ||
                    direction.ReplayRecipeId is not ("Korda.Orm.FieldOperations.Asc" or "Korda.Orm.FieldOperations.Desc") ||
                    key.Arguments is not [{ Value: IInvocationOperation field }, { Value.ConstantValue: { HasValue: true, Value: int nulls } }] ||
                    !Enum.IsDefined((NullOrder)nulls) || !field.Arguments.IsEmpty ||
                    matcher.Match(field.TargetMethod).Binding is not { } number || number.OperationId is not ("atom.a02.one" or "atom.a02.two" or "atom.a02.zero"))
                    return null;
                Field<int> literal = number.OperationId switch { "atom.a02.one" => Sql.One(), "atom.a02.two" => Sql.Two(), _ => Sql.Zero() };
                fields.Add(key.TargetMethod.Name == "Asc" ? literal.Asc((NullOrder)nulls) : literal.Desc((NullOrder)nulls));
                replays.Add($"global::{direction.ReplayRecipeId}(global::{number.ReplayRecipeId}(), global::Korda.Orm.NullOrder.{(NullOrder)nulls})");
                constants.Add(number);
                constants.Add(direction);
            }
            constants.Add(step);
            return (previous.Item1.OrderBy([.. fields]), $"global::{step.ReplayRecipeId}({previous.Item2}, new global::Korda.Orm.SortField[] {{ {string.Join(", ", replays)} }})");
        }
    }

    internal void FreezeWindowArgument(WindowRawInput raw)
    {
        var operation = RuntimeValuePlanner.Describe(raw.Call, raw.Method, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in raw.Call.Arguments)
            inputs.Add(Input(argument, operation, inputs.Count, argument.Parameter!.Ordinal == raw.Argument.Parameter!.Ordinal
                ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier, [], null));
        FinishGroup(raw.Call, raw.Method, operation, inputs, nextGroup++, null, scalarType: raw.Descriptor);
    }

    private static bool SupportsWindowCarrier(ScalarValueType? type) => type?.Carrier is
        SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Single or
        SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_String;
}
