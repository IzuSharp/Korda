using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? CaseStage(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        var children = new ScalarExpressionPlan?[call.Arguments.Length];
        var operands = ImmutableArray.CreateBuilder<ScalarExpressionPlan>();
        ScalarCaseStage? previous = null;
        if (call.Instance is { Syntax: ExpressionSyntax source } instance)
        {
            int start = Steps.Count, nested = nextGroup;
            var prior = Build(instance, id);
            if (prior is null) return null;
            if (prior.ConstantValue is not ScalarCaseStage stage)
                return Reject(instance, "ORMPC004", "The CASE receiver requires a proved construction.");
            previous = stage;
            operands.Add(prior);
            int step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Value, source.Span, [.. Enumerable.Range(start, step - start)], instance.Type));
            inputs.Add(new(0, step, nested != nextGroup ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier, instance.Type!,
                instance, source.Span, model.GetConversion(source, token), -1, null, nested != nextGroup ? nested : null, null));
        }
        string? declaredMember = null;
        SqlTypeDescriptor? declared = null;
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            int ordinal = parameter.Ordinal, start = Steps.Count, nested = nextGroup;
            var kind = EvaluationInputKind.Barrier;
            switch (binding.ParameterRoles[ordinal].Role)
            {
                case ArgumentRole.RuntimeValue:
                    if (ScalarValueType.Find(parameter.Type) is null)
                        return Reject(argument.Value, "ORMPC012", "The CASE value requires a closed scalar carrier.");
                    kind = EvaluationInputKind.RawValue;
                    break;
                case ArgumentRole.SqlTypeReference:
                    if (parameter.Type is not INamedTypeSymbol { TypeArguments: [var type] } || ScalarValueType.Find(type) is not { } scalar)
                        return Reject(argument.Value, "ORMPC012", "The CASE type has no proved scalar carrier.");
                    if (KnownDescriptor(model, argument.Value, scalar.Member)) (declared, declaredMember) = (scalar.Descriptor, scalar.Member);
                    else if (scalar.Carrier == SpecialType.System_String && KnownDescriptor(model, argument.Value, nameof(SqlTypes.NullableText)))
                        (declared, declaredMember) = (SqlTypes.NullableText.Descriptor, nameof(SqlTypes.NullableText));
                    else return Reject(argument.Value, "ORMPC004", "The CASE descriptor must be known.");
                    break;
                default:
                    var child = Build(argument.Value, id);
                    if (child is null) return null;
                    children[ordinal] = child;
                    if (child.ConstantValue is ScalarCaseStage prior && parameter.Type.Name is "CaseBuilder" or "SimpleCaseBuilder")
                        previous = prior;
                    if (nextGroup != nested) kind = EvaluationInputKind.NestedResult;
                    break;
            }
            inputs.Add(Input(argument, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)],
                kind == EvaluationInputKind.NestedResult ? nested : null));
        }

        string name = call.TargetMethod.Name;
        var rawTypes = new Dictionary<int, SqlTypeDescriptor>();
        var valueType = previous?.Value;
        var resultType = previous?.Result;
        foreach (var arg in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
        {
            var parameter = arg.Parameter!;
            int ordinal = parameter.Ordinal;
            var child = children[ordinal];
            var role = binding.ParameterRoles[ordinal].Role;
            SqlTypeDescriptor? descriptor = null;
            if (role == ArgumentRole.RuntimeValue)
            {
                descriptor = parameter.Name switch
                {
                    "value" => declared,
                    "match" => valueType,
                    "result" => resultType ?? declared,
                    _ => null
                };
                if (descriptor is null)
                    return Reject(arg.Value, "ORMPC004", "The raw CASE operand requires a known SQL type.");
                rawTypes.Add(ordinal, descriptor);
            }
            else if (child != null && parameter.Type is INamedTypeSymbol { TypeArguments: [var carrier], Name: "Field" or "Query" } typed)
            {
                var scalar = ScalarValueType.Find(carrier);
                if (scalar is null) return Reject(arg.Value, "ORMPC012", "The CASE operand has no proved scalar carrier.");
                descriptor = scalar.Carrier == SpecialType.System_String ? ScalarFieldCompiler.TextType(child).Descriptor : scalar.Descriptor;
                if (typed.Name == "Query")
                {
                    if (!child.IsQuery) return Reject(arg.Value, "ORMPC004", "The CASE subquery needs a fixed scalar projection.");
                    var resultCarrier = ((INamedTypeSymbol)call.Type!).TypeArguments.Last();
                    var lifted = ScalarValueType.Find(resultCarrier);
                    if (lifted is null) return Reject(arg.Value, "ORMPC012", "The scalar subquery requires a nullable result carrier.");
                    descriptor = lifted.Carrier == SpecialType.System_String ? SqlTypes.NullableText.Descriptor : lifted.Descriptor;
                }
            }
            if (parameter.Name == "value") valueType = descriptor;
            if (parameter.Name == "resultType") resultType = declared;
            if (parameter.Name == "result" && resultType is null) resultType = descriptor;
        }
        if (name.StartsWith("End", StringComparison.Ordinal) && call.Type is INamedTypeSymbol { TypeArguments: [var end] } &&
            ScalarValueType.Find(end) is { } endType)
            resultType = endType.Carrier == SpecialType.System_String ? SqlTypes.NullableText.Descriptor : endType.Descriptor;
        var raw = FinishGroup(call, binding, operation, inputs, id, parentGroup, rawTypes: rawTypes);
        operands.AddRange(children.OfType<ScalarExpressionPlan>());
        return new(binding, call, new ScalarCaseStage(valueType, resultType, declaredMember), null, operands.ToImmutable(), raw);
    }
}
