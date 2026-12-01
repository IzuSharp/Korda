using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class ExplicitScalarCompiler
{
    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        ExplicitScalarBinding source, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var row = terminal.Type!;
        var identity = ClrIdentityBuilder.FromSymbol(row, model.Compilation);
        var runtimeType = source.ValueType.Descriptor;
        var descriptor = SqlTypeDescriptor.FromMetadata(runtimeType.Id, identity, runtimeType.Nullability, runtimeType.Facets);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactFactoryProfile(source.Profile, model, token);
        var (node, shape) = source.ValueType.Carrier switch
        {
            SpecialType.System_Int32 => Render(SqlTypes.Int32, source.Handles.Length == 2 ? static f => Sql.BitXor(f, f) : null),
            SpecialType.System_Int64 => Render(SqlTypes.Int64),
            SpecialType.System_String => Render(SqlTypes.Text),
            SpecialType.System_Boolean => Render(SqlTypes.Boolean),
            SpecialType.System_Decimal => Render(SqlTypes.Decimal),
            SpecialType.System_Double => Render(SqlTypes.Float64),
            _ => throw new InvalidOperationException("Unsupported explicit parameter type.")
        };

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        int Step(EvaluationStepKind kind, IOperation operation, params int[] dependencies)
        {
            int index = steps.Count;
            steps.Add(new(index, kind, operation.Syntax.Span, [.. dependencies], operation.Type));
            return index;
        }
        var handleSteps = source.Handles.Select(h => Step(EvaluationStepKind.Value, h)).ToArray();
        int profileStep = Step(EvaluationStepKind.Value, source.Profile);
        int renderStep = Step(EvaluationStepKind.Guard, source.Render, [.. handleSteps, profileStep]);
        int valuesStep = Step(EvaluationStepKind.Value, source.Values, renderStep);
        int bindStep = Step(EvaluationStepKind.Binding, source.Bind, renderStep, valuesStep);
        Step(EvaluationStepKind.TerminalArgument, terminal.Arguments[1].Value, bindStep);
        var input = new ExplicitParameterInput(0, 0, ExplicitInputKind.Scalar, 0, row, descriptor, source.Handles[0],
            source.Handles[0].Syntax.Span, handleSteps[0], source.Values, source.Values.Syntax.Span, valuesStep, -1, null, 0);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(source.Bind, source.BindMethod, model, token), source.Bind.Syntax.Span,
            [renderStep, valuesStep], bindStep, profileStep, valuesStep, [0], layouts.ToImmutable(), 0, site.SourceSpan,
            site.SiteId, OwnershipProof.SingleUseRegion, false);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, source.Recipes, [], [new(0, 0, null, null)], [],
            [boundary], [.. steps.Select(step => step.Ordinal)], [renderStep], identity.CanonicalName);
        return new(site, [], steps.ToImmutable(), [], [input], [boundary], [new([], 0, node, [], templates.ToImmutable())],
            "Args_" + site.SiteId, shape, identity.CanonicalName, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId)
            { ExplicitScalar = source };

        (QueryNode Node, ResultShape Shape) Render<T>(SqlType<T> type, Func<Field<T>, Field<T>>? repeat = null)
        {
            // The original declaration validates and names the real handle. The host uses one
            // stable slot for all occurrences of that same local in this proved region.
            var handle = new Param<T>(new SlotId(1), "explicit", type);
            var field = Sql.Value(handle);
            var query = Sql.Select(repeat is null ? field : repeat(field));
            foreach (var (profile, template) in ProfileLowering.Render(profiles, known, p => SqlRenderer.Render(query, p), rejected, token, knownSource: "render"))
            {
                if (template.Parameters.IsEmpty || template.Parameters.Any(p => p.Slot != handle.Id || p.Type != descriptor || p.ElementIndex != -1))
                    throw new InvalidOperationException("Unexpected explicit scalar occurrence.");
                templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile, template.Parameters,
                    template.ListParameters, template.Result) { AppliedRuleIds = template.AppliedRuleIds });
                layouts.Add(new(0, profile.Name), new([], [.. template.Parameters.Select(p =>
                    new OccurrenceTokenBinding(p.Ordinal, 0, -1, TokenSourceKind.ExplicitParameterInput, 0, 0))]));
            }
            return (query.Node, query.Projection.Shape);
        }
    }
}
