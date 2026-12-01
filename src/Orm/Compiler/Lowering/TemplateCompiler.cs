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
        var fields = new ScalarFieldCompiler(captures, planner.Int32Descriptor, planner.TextDescriptor);
        var (root, shape) = ScalarValueType.Find(rowType)?.Member switch
        {
            nameof(SqlTypes.Int8) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.Int8))),
            nameof(SqlTypes.NullableInt8) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.NullableInt8))),
            nameof(SqlTypes.UInt8) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.UInt8))),
            nameof(SqlTypes.DecimalInteger) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.DecimalInteger))),
            nameof(SqlTypes.NullableDecimalInteger) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.NullableDecimalInteger))),
            nameof(SqlTypes.NullableUInt8) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.NullableUInt8))),
            nameof(SqlTypes.Int16) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.Int16))),
            nameof(SqlTypes.NullableInt16) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.NullableInt16))),
            nameof(SqlTypes.UInt16) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.UInt16))),
            nameof(SqlTypes.NullableUInt16) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.NullableUInt16))),
            nameof(SqlTypes.UInt32) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.UInt32))),
            nameof(SqlTypes.NullableUInt32) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.NullableUInt32))),
            nameof(SqlTypes.Int32) => Render(fields.Query(expression, fields.Int32)),
            nameof(SqlTypes.Int64) => Render(fields.Query(expression, fields.Int64)),
            nameof(SqlTypes.Boolean) => Render(fields.Query(expression, fields.Boolean)),
            nameof(SqlTypes.NullableBoolean) => Render(fields.Query(expression, fields.NullableBoolean)),
            nameof(SqlTypes.Text) => Render(fields.Query(expression, fields.Text)),
            nameof(SqlTypes.Float64) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.Float64))),
            nameof(SqlTypes.Decimal) => Render(fields.Query(expression, e => fields.Leaf(e, SqlTypes.Decimal))),
            _ => throw new InvalidOperationException("Unknown scalar projection carrier.")
        };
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
}
