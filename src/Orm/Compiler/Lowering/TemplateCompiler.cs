using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed class ScalarValidationException(IInvocationOperation origin, Exception cause) : Exception(cause.Message, cause)
{
    internal IInvocationOperation Origin { get; } = origin;
}

internal static class TemplateCompiler
{
    internal static CompiledSitePlan CompileScalar(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, ITypeSymbol rowType, ScalarExpressionPlan expression, MethodBinding projection, ScalarExpressionPlanner planner,
        ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var captures = planner.Captures.ToImmutable();
        var (root, shape) = rowType.SpecialType switch
        {
            SpecialType.System_Int32 => Render(ScalarQuery(expression, IntField, planner.Int32Descriptor)),
            SpecialType.System_Int64 => Render(ScalarQuery<long>(expression, (e, d) => e.CaptureOrdinal.HasValue || e.ConstantValue is not null
                ? LeafField(e, SqlTypes.Int64) : WideField(e, d), planner.Int32Descriptor)),
            SpecialType.System_Boolean => RenderLeaf(SqlTypes.Boolean),
            SpecialType.System_String => Render(ScalarQuery<string>(expression, (e, _) => TextField(e), planner.Int32Descriptor)),
            SpecialType.System_Double => RenderLeaf(SqlTypes.Float64),
            SpecialType.System_Decimal => RenderLeaf(SqlTypes.Decimal),
            _ => throw new InvalidOperationException("Unknown scalar projection carrier.")
        };
        Field<string> TextField(ScalarExpressionPlan expression)
        {
            if (expression.CaptureOrdinal.HasValue || expression.ConstantValue is not null)
                return LeafField(expression, SqlTypes.Text);
            var fields = new Field<string>[expression.Binding.ParameterRoles.Length];
            int child = 0;
            for (int i = 0; i < fields.Length; i++)
            {
                var raw = expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i);
                fields[i] = raw is null ? TextField(expression.Operands[child++]) : new(SqlTypes.Text,
                    SqlSemanticBuilder.Parameter(new SlotId(raw.CaptureOrdinal + 1L), captures[raw.CaptureOrdinal].Descriptor),
                    ParameterValues.Empty);
            }
            return TextFieldRecipes.Construct(expression.Binding, fields);
        }
        (SqlNode, ResultShape) RenderLeaf<T>(SqlType<T> type) =>
            Render(ScalarQuery(expression, (e, _) => LeafField(e, type), planner.Int32Descriptor));
        Field<T> LeafField<T>(ScalarExpressionPlan e, SqlType<T> type)
        {
            if (e.ConstantValue is T constant) return Sql.Literal(constant, type);
            if (e.CaptureOrdinal is not int ordinal || captures[ordinal].Descriptor != type.Descriptor)
                throw new InvalidOperationException("Projection capture differs from its planned type.");
            return new(type, SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1L), captures[ordinal].Descriptor), ParameterValues.Empty);
        }
        var steps = planner.Steps;
        var inputs = Enumerable.Range(0, steps.Count).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, inputs, null));
        var operation = RuntimeValuePlanner.Describe(terminal, endpoint, model, token);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind, operation, terminal.Syntax.Span,
            inputs, bind, null, -1, [], layouts.ToImmutable(), 0, site.QueryLocal?.Span ?? site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        var identity = ClrIdentityBuilder.FromSymbol(rowType, model.Compilation);
        var recipes = expression.ReplayRecipes();
        if (expression.Binding.OperationId != "select.where") recipes = recipes.Append(projection.ReplayRecipeId!);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, [.. recipes],
            [.. captures.Select(c => new ReplayBinding(c.Ordinal, c.Ordinal, null, null))], [], [], [boundary], [.. inputs, bind], [],
            identity.CanonicalName);
        var usedCaptures = layouts.Values.SelectMany(l => l.OccurrenceTokenMap).Select(o => o.SourceId).Distinct().Order();
        return new(site, captures, steps.ToImmutable(), planner.Groups, [], [boundary],
            [new([], 0, root, [.. usedCaptures], templates.ToImmutable())], "Args_" + site.SiteId,
            shape, identity.CanonicalName, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId) { ScalarExpression = expression };

        (SqlNode, ResultShape) Render<T>(Query<T> query)
        {
            var known = SessionProfileFacts.ExactProfile(terminal, model, token);
            foreach (var (profile, template) in ProfileLowering.Render(profiles, known, p => SqlRenderer.Render(query, p), rejected, token))
            {
                templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile,
                    template.Parameters, template.ListParameters, template.Result) { AppliedRuleIds = template.AppliedRuleIds });
                var occurrences = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
                foreach (var occurrence in template.Parameters)
                {
                    long source = occurrence.Slot.Value - 1;
                    if (source < 0 || source >= captures.Length || occurrence.ElementIndex != -1)
                        throw new InvalidOperationException("The shared renderer returned an unknown scalar value origin.");
                    int ordinal = (int)source;
                    occurrences.Add(new(occurrence.Ordinal, ordinal, -1, TokenSourceKind.CaptureSlot, ordinal, captures[ordinal].ResultOrdinal));
                }
                layouts.Add(new(0, profile.Name), new([], occurrences.ToImmutable()));
            }
            return (query.Node, query.Projection.Shape);
        }
    }

    internal static CompiledSitePlan CompileConditional(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, ITypeSymbol rowType, IConditionalOperation choice, ScalarExpressionPlan whenTrue,
        ScalarExpressionPlan whenFalse, MethodBinding projection, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        int selector = -1;
        CompiledSitePlan LowerArm(ScalarExpressionPlan arm, ImmutableArray<ProfileCandidate> candidates)
        {
            var planner = new ScalarExpressionPlanner(model, site, matcher, token);
            foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
            {
                if (argument.Parameter!.Ordinal != 0) planner.TerminalArgument(argument);
                else
                {
                    selector = planner.Steps.Count;
                    planner.Steps.Add(new(selector, EvaluationStepKind.Selector, choice.Condition.Syntax.Span, [], choice.Condition.Type));
                }
            }
            return CompileScalar(model, site, terminal, endpoint, rowType, arm, projection, planner, candidates, rejected, token);
        }
        var first = LowerArm(whenTrue, profiles);
        var second = LowerArm(whenFalse, first.ProfileCandidates);
        var admitted = second.ProfileCandidates;
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        VariantPlan Variant(CompiledSitePlan arm, int index)
        {
            var original = arm.Variants.Single();
            var templates = admitted.ToImmutableDictionary(p => p.Name, p => original.Templates[p.Name], StringComparer.Ordinal);
            foreach (var p in admitted)
                layouts.Add(new(index, p.Name), arm.BindingBoundaries.Single().Layouts[new(0, p.Name)]);
            return new([new(selector, index)], index, original.Root, [], templates);
        }
        ImmutableArray<VariantPlan> variants = [Variant(first, 0), Variant(second, 1)];
        var boundary = first.BindingBoundaries.Single() with { Layouts = layouts.ToImmutable() };
        var sourceReplay = first.CaptureReplayPlan!;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId,
            [whenTrue.Binding.ReplayRecipeId!, whenFalse.Binding.ReplayRecipeId!, projection.ReplayRecipeId!],
            [], [], [], [boundary], sourceReplay.RetainedEvaluationSteps, [], first.ResultMappingId);
        return new(site, [], first.EvaluationSteps, [], [], [boundary], variants, first.GeneratedArgumentType,
            first.ResultShape, first.ResultMappingId, [], admitted, replay, first.GeneratedEntrypoint)
            { Conditional = new(choice, whenTrue, whenFalse, selector) };
    }

    private static Query<T> ScalarQuery<T>(ScalarExpressionPlan expression, Func<ScalarExpressionPlan, SqlTypeDescriptor, Field<T>> field,
        SqlTypeDescriptor descriptor) => expression.Binding.OperationId switch
    {
        "select.where" => ScalarQuery(expression.Operands[0], field, descriptor).Where(Predicate(expression.Operands[1], descriptor)),
        "select.projection" => Sql.Select(field(expression.Operands[0], descriptor)),
        _ => Sql.Select(field(expression, descriptor))
    };

    private static Condition Predicate(ScalarExpressionPlan expression, SqlTypeDescriptor descriptor)
    {
        var operands = expression.Operands;
        switch (expression.Binding.OperationId)
        {
            case "atom.a04.true": return Sql.True();
            case "atom.a04.false": return Sql.False();
            case "atom.a04.unknown": return Sql.Unknown();
            case "atom.a04.and": return Predicate(operands[0], descriptor).And(Predicate(operands[1], descriptor));
            case "atom.a04.or": return Predicate(operands[0], descriptor).Or(Predicate(operands[1], descriptor));
            case "atom.a04.not": return Predicate(operands[0], descriptor).Not();
        }
        var left = IntField(operands[0], descriptor);
        var right = expression.RawOperands is [{ CaptureOrdinal: var capture }] ? Parameter(capture, descriptor) : IntField(operands[1], descriptor);
        return expression.Binding.OperationId switch
        {
            "atom.a05.eq" => left.Eq(right),
            "atom.a05.ne" => left.Ne(right),
            "atom.a05.lt" => left.Lt(right),
            "atom.a05.le" => left.Le(right),
            "atom.a05.gt" => left.Gt(right),
            "atom.a05.ge" => left.Ge(right),
            _ => throw new InvalidOperationException("Unknown scalar predicate recipe.")
        };
    }

    // Lower with the runtime's own field constructors. Host-local slots carry only a
    // descriptor and provenance; no application value or callback is used to render.
    private static Field<int> Parameter(int capture, SqlTypeDescriptor descriptor) => new(SqlTypes.Int32,
        SqlSemanticBuilder.Parameter(new SlotId(capture + 1L), descriptor), ParameterValues.Empty);

    private static Field<int> IntField(ScalarExpressionPlan expression, SqlTypeDescriptor descriptor)
    {
        if (expression.ConstantValue is int value) return Sql.Literal(value, SqlTypes.Int32);
        if (expression.CaptureOrdinal is { } capture) return Parameter(capture, descriptor);
        if (!IntegerFieldRecipe.TryGet(expression.Binding, out var recipe) || recipe.Arity != expression.Operands.Length)
            throw new InvalidOperationException("Unregistered Int32 field constructor.");
        Field<int>[] operands = [.. expression.Operands.Select(operand => IntField(operand, descriptor))];
        try
        {
            return recipe.Construct(operands);
        }
        catch (Exception error) when (error is KordaOrmException { Code: "KORM-QUERY-002" or "KORM-TYPE-001" } ||
            error is ArgumentException && error.Data["KordaCode"] is "KORM-QUERY-002")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private static Field<long> WideField(ScalarExpressionPlan expression, SqlTypeDescriptor descriptor)
    {
        var left = IntField(expression.Operands[0], descriptor);
        var right = expression.RawOperands is [{ CaptureOrdinal: var capture }] ? Parameter(capture, descriptor) : IntField(expression.Operands[1], descriptor);
        return expression.Binding.OperationId switch
        {
            "arithmetic.add" => left.Add(right),
            "arithmetic.subtract" => left.Subtract(right),
            "arithmetic.multiply" => left.Multiply(right),
            _ => throw new InvalidOperationException("Unknown widened arithmetic semantic recipe.")
        };
    }
}
