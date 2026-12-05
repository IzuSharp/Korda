using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class ExplicitBindingProof
{
    private static ExplicitScalarBinding? RecognizeMutation(IInvocationOperation terminal, SemanticModel model,
        KnownMethodMatcher matcher, CancellationToken token)
    {
        if (!Receiver(terminal, out var bind) || !TerminalOrder(terminal) || !Positional(bind) ||
            matcher.Match(bind.TargetMethod).Binding is not { } bindMethod) return null;
        bool combined = bindMethod.OperationId == "execution.render-and-bind";
        var render = combined ? bind : bind.Instance as IInvocationOperation;
        if (render is null || !Positional(render) || render.Arguments.Length != 3 ||
            render.TargetMethod.Parameters[0].Type.ToDisplayString() != "Korda.Orm.Mutation" ||
            matcher.Match(render.TargetMethod).Binding is not { } renderMethod ||
            !(combined || bindMethod.ReplayRecipeId == "Korda.Orm.RenderedMutationTemplate.Bind" &&
                renderMethod.OperationId == "execution.render" && render.Arguments[2].ArgumentKind == ArgumentKind.DefaultValue) ||
            render.Arguments[1].Value is not IInvocationOperation profile || !ProviderProfileFactory.IsTrusted(profile)) return null;
        var value = render.Arguments[0].Value;
        if (value is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) value = upcast.Operand;
        if (value is not IInvocationOperation query) return null;
        var locals = query.Descendants().OfType<ILocalReferenceOperation>().OrderBy(r => r.Syntax.SpanStart);
        var handles = locals.Where(r => r.Type is INamedTypeSymbol { Name: "Param" }).ToImmutableArray();
        if (handles.IsEmpty || ExplicitQueryProof.ReadParameters(handles, 1, terminal, model, matcher, token) is not { } slots) return null;
        var retained = locals.Where(r => !slots.Known.ContainsKey(r.Local)).ToImmutableArray();
        if (retained.Any(r => r.Local.RefKind != RefKind.None || r.Type is not INamedTypeSymbol type ||
            type.ContainingNamespace.ToDisplayString() != "Korda.Orm" || type.Name is not ("Table" or "Field" or "UpdateBuilder" or "DeleteBuilder" or "MergeBuilder")) ||
            query.Descendants().Any(part => part is IAnonymousFunctionOperation or IDelegateCreationOperation or IParameterReferenceOperation or IInstanceReferenceOperation ||
                part is IPropertyReferenceOperation prop && prop.Property.ContainingType.ToDisplayString() != "Korda.Orm.SqlTypes" ||
                part is IConversionOperation { OperatorMethod: not null })) return null;
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        using var ids = new RelationId.AllocationScope();
        var mutation = NameInspectionLiteral.ExplicitMutation(query, slots.Known, matcher, bindings);
        if (ids.Used != 0 || mutation is null || !QueryExpressions.CapturedSlots(mutation.Node).ToHashSet()
                .SetEquals(Enumerable.Range(1, slots.Parameters.Length).Select(i => new SlotId(i)))) return null;
        bindings.Add(renderMethod);
        if (!combined) bindings.Add(bindMethod);
        return new(render, bind, query, handles, profile, bind.Arguments[combined ? 2 : 0].Value, bindMethod,
            ScalarValueType.Of(SqlTypes.Int32.Descriptor), [.. bindings.Select(b => b.ReplayRecipeId!)])
            { Mutation = new(mutation, slots.Parameters, slots.Inputs) { Declarations = retained } };
    }
}

internal static partial class NameInspectionLiteral
{
    internal static Mutation? ExplicitMutation(IInvocationOperation query, IReadOnlyDictionary<ILocalSymbol, WindowHandle> parameters,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        try { return Read(query) is Mutation mutation && ReferenceEquals(mutation.Captured, ParameterValues.Empty) ? mutation : null; }
        catch (Exception e) when (e is UnprovenOperand or KordaOrmException or ArgumentException) { return null; }

        object? Read(IOperation value)
        {
            if (!value.DescendantsAndSelf().OfType<ILocalReferenceOperation>().Any(r => parameters.ContainsKey(r.Local)))
                return Declaration(value, matcher, bindings);
            if (value is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding)
                throw new UnprovenOperand();
            if (binding.ResultRuleId == "merge.declaration") return StandardMerge(call, binding, matcher, bindings, Read);
            if (binding.ResultRuleId == "mutation.guarded-write" || binding.OperationId == "update.confirm-all-rows")
                return GuardedWrite(call, binding, matcher, bindings, Read);
            if (binding.ResultRuleId == "mutation.condition" || binding.OperationId == "delete.where")
                return PredicateStage(call, binding, matcher, bindings, Read);
            if (binding.ResultRuleId == "mutation.write-model" && call.TargetMethod.Name is
                nameof(DmlOperations.OrderBy) or nameof(DmlOperations.AddOrderBy) or nameof(DmlOperations.OrderByOrdinal))
                return GuardedModel(call, binding, matcher, bindings, Read);
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            if (binding.ResultRuleId != "mutation.explicit-parameter" || args[^1] is not ILocalReferenceOperation handle ||
                !parameters.TryGetValue(handle.Local, out var parameter)) throw new UnprovenOperand();
            if (binding.OperationId is "update.limit" or "delete.limit")
            {
                var limited = (Read(args[0]), parameter.Field) switch
                {
                    (UpdateBuilder u, Field<int> n) => (Mutation)u.Limit(n),
                    (UpdateBuilder u, Field<long> n) => u.Limit(n),
                    (DeleteBuilder d, Field<int> n) => d.Limit(n),
                    (DeleteBuilder d, Field<long> n) => d.Limit(n),
                    _ => throw new UnprovenOperand()
                };
                bindings.Add(binding);
                return limited;
            }
            var stage = args.Length == 2 ? null : Read(args[0]);
            var assignment = Sql.AssignField(ClosedField(args[^2], matcher, bindings), parameter.Field);
            bindings.Add(binding);
            return stage switch
            {
                UpdateBuilder update => update.Set(assignment),
                MergeAssignmentStep first => first.Set(assignment),
                MergeAssigned next => next.Set(assignment),
                null when binding.OperationId == "mutation.scalar-assignment" => assignment,
                _ => throw new UnprovenOperand()
            };
        }
    }
}
