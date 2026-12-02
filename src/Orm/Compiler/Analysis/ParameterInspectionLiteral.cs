using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// The accessor result is fixed by the parameter shape. Keep each reached typed snapshot
// in C# source order, without constructing or rendering the intermediate SQL fields.
internal sealed record ParameterInspectionLiteral(object? Value, ImmutableArray<MethodBinding> Bindings, ImmutableArray<string> Snapshots)
{
    internal static ParameterInspectionLiteral? Read(IOperation source, KnownMethodMatcher matcher, out string? diagnostic)
    {
        diagnostic = null;
        if (source is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32 } cast)
            source = cast.Operand;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not
            { ResultRuleId: "parameter.inspection" } read) return null;
        var used = ImmutableArray.CreateBuilder<MethodBinding>();
        var snapshots = ImmutableArray.CreateBuilder<string>();
        try
        {
            var shape = Shape(call.Arguments.Single().Value);
            if (shape is null) { diagnostic = "ORMPC004"; return null; }
            object? result = (call.TargetMethod.Name, shape) switch
            {
                (nameof(ParameterOperations.GetParamName), Param<int> slot) => slot.GetParamName(),
                (nameof(ParameterOperations.GetParamName), Field<int> field) => field.GetParamName(),
                (nameof(ParameterOperations.GetParamMode), Param<int> slot) => (int)slot.GetParamMode(),
                (nameof(ParameterOperations.GetParamMode), Field<int> field) => (int)field.GetParamMode(),
                (nameof(ParameterOperations.GetParamType), Param<int> slot) => (int)slot.GetParamType(),
                (nameof(ParameterOperations.GetParamType), Field<int> field) => (int)field.GetParamType(),
                (nameof(ParameterOperations.IsInline), Field<int> field) => field.IsInline(),
                _ => throw new InvalidOperationException("Unknown scalar parameter inspection.")
            };
            used.Add(read);
            return new(result, used.ToImmutable(), snapshots.ToImmutable());
        }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            diagnostic = "ORMPC008";
            return null;
        }

        object? Shape(IOperation argument)
        {
            if (argument is ILocalReferenceOperation local)
            {
                // A caller-owned local has already evaluated its initializer.
                if (NameInspectionLiteral.UnchangedLocalInitializer(local) is not { } initializer) return null;
                int count = snapshots.Count;
                var result = Shape(initializer);
                snapshots.Count = count;
                return result;
            }
            if (argument is not IInvocationOperation factory || matcher.Match(factory.TargetMethod).Binding is not { } binding) return null;
            object? form;
            var inner = factory.Type as INamedTypeSymbol;
            var carrier = inner?.TypeArguments is [var element] ? ScalarValueType.Find(element) : null;
            if (carrier is null) return null;
            if (binding.ResultRuleId == "parameter.bound-slot")
                form = Shape(factory.Arguments.Single().Value) is Field<int> original ? original.GetBoundParameter() : null;
            else if (binding.OperationId == "atom.a02.literal")
            {
                // These CLR constants are valid structural literals without a user conversion.
                if (factory.Arguments is not [{ Value.ConstantValue: { HasValue: true, Value: int or bool } }]) return null;
                form = Sql.Literal(0);
            }
            else if (binding.OperationId == "atom.a02.value" && binding.EvaluationRecipeId == "capture.after-inputs")
            {
                if (!Observe(factory, carrier)) return null;
                form = Sql.Value(0);
            }
            else if (binding.OperationId == "atom.a02.value" && binding.EvaluationRecipeId == "parameter.reference")
                form = Shape(factory.Arguments.Single().Value) is Param<int> referenced ? Sql.Value(referenced) : null;
            else if (binding.OperationId == "atom.a02.param")
            {
                if (inner!.Name == "Field")
                {
                    if (!Observe(factory, carrier)) return null;
                }
                else if (factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "type") is { } witness)
                {
                    if (witness.Parameter!.Type.Name == "Field" ? Shape(witness.Value) is null : !KnownType(witness, carrier))
                        return null;
                }
                var name = factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "name");
                if (name is null) form = Sql.Param<int>();
                else if (name.Value.ConstantValue is not { HasValue: true, Value: string text }) return null;
                else form = factory.Type?.Name == "Field" ? (object)Sql.Param(text, 0) : Sql.Param<int>(text);
            }
            else return null;
            if (form is not null) used.Add(binding);
            return form;
        }

        static bool KnownType(IArgumentOperation argument, ScalarValueType carrier) =>
            argument.Parameter!.Type.Name == "SqlType" && argument.SemanticModel is { } model &&
            (ScalarExpressionPlanner.KnownDescriptor(model, argument.Value, carrier.Member) ||
             ScalarExpressionPlanner.KnownDescriptor(model, argument.Value, carrier.DescriptorMember(carrier.InferredDescriptor)));

        bool Observe(IInvocationOperation factory, ScalarValueType carrier)
        {
            if (factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "value") is not { } raw) return false;
            var type = factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "type");
            if (type is not null && !KnownType(type, carrier)) return false;
            string descriptor;
            if (type is not null) descriptor = RuntimeValuePlanner.SourceExpression(type).ToString();
            else if (factory.TargetMethod.Name == nameof(Sql.Param) || factory.TargetMethod.IsGenericMethod)
                descriptor = "global::Korda.Orm.Sql.GetDataType<" + carrier.SourceKeyword(raw.Parameter!.Type) + ">()";
            else descriptor = "global::Korda.Orm.SqlTypes." + carrier.Member;
            snapshots.Add("global::Korda.Orm.ParameterCapture.Capture(" + descriptor + ", " +
                RuntimeValuePlanner.SourceExpression(raw) + ")");
            return true;
        }
    }
}
