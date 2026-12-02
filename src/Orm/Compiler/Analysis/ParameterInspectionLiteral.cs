using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// Preserve the whole source expression in C#. The scalar value is fixed by the bound
// parameter factories and accessors even when constructing their inputs has side effects.
internal sealed record ParameterInspectionLiteral(object? Value, ImmutableArray<MethodBinding> Bindings)
{
    internal static ParameterInspectionLiteral? Read(IOperation source, KnownMethodMatcher matcher, out string? diagnostic)
    {
        diagnostic = null;
        if (source is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32 } cast)
            source = cast.Operand;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not
            { ResultRuleId: "parameter.inspection" } read) return null;
        var used = ImmutableArray.CreateBuilder<MethodBinding>();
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
            return new(result, used.ToImmutable());
        }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            diagnostic = "ORMPC008";
            return null;
        }

        object? Shape(IOperation argument)
        {
            if (argument is ILocalReferenceOperation local)
                return NameInspectionLiteral.UnchangedLocalInitializer(local) is { } initializer ? Shape(initializer) : null;
            if (argument is not IInvocationOperation factory || matcher.Match(factory.TargetMethod).Binding is not { } binding) return null;
            object? form;
            if (binding.ResultRuleId == "parameter.bound-slot")
                form = Shape(factory.Arguments.Single().Value) is Field<int> original ? original.GetBoundParameter() : null;
            else if (binding.OperationId == "atom.a02.literal")
                form = Sql.Literal(0);
            else if (binding.OperationId == "atom.a02.value" && binding.EvaluationRecipeId == "capture.after-inputs")
                form = Sql.Value(0);
            else if (binding.OperationId == "atom.a02.value" && binding.EvaluationRecipeId == "parameter.reference")
                form = Shape(factory.Arguments.Single().Value) is Param<int> referenced ? Sql.Value(referenced) : null;
            else if (binding.OperationId == "atom.a02.param")
            {
                var name = factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "name");
                if (name is null) form = Sql.Param<int>();
                else if (name.Value.ConstantValue is not { HasValue: true, Value: string text }) return null;
                else form = factory.Type?.Name == "Field" ? (object)Sql.Param(text, 0) : Sql.Param<int>(text);
            }
            else return null;
            if (form is not null) used.Add(binding);
            return form;
        }
    }
}
