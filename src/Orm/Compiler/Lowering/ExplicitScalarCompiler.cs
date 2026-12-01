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
        var row = terminal.TargetMethod.TypeArguments.Single();
        var identity = ClrIdentityBuilder.FromSymbol(row, model.Compilation);
        var runtimeType = source.ValueType.Descriptor;
        var descriptor = SqlTypeDescriptor.FromMetadata(runtimeType.Id, identity, runtimeType.Nullability, runtimeType.Facets);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactFactoryProfile(source.Profile, model, token);
        ResultShape shape;
        QueryNode node;
        if (source.Window is { } window)
        {
            shape = window.Body.Projection.Shape;
            node = window.Body.Node;
        }
        else
        {
            var parameter = SqlSemanticBuilder.Parameter(new SlotId(1), descriptor) with
                { DeclaredName = "explicit", ConversionId = source.Declaration?.CodecId };
            SqlNode expression = source.ProjectionReads == 2
                ? SqlSemanticBuilder.ScalarFunction(FunctionId.BitXor, [parameter, parameter], [descriptor, descriptor], descriptor)
                : parameter;
            var column = SqlSemanticBuilder.ProjectColumn(expression, descriptor, 0, ordinalAliases: false);
            shape = ResultShape.Flat([column]);
            node = SqlSemanticBuilder.SelectProjection([new(expression, column.Alias, descriptor)]);
            if (source.Page is { } page) node = SqlSemanticBuilder.Page(node, parameter, offset: page.OperationId == "query.offset");
        }
        var statement = new CompiledStatement(node, shape);
        ImmutableArray<SqlTypeDescriptor> descriptors = source.Window is { } declared ? [.. declared.Parameters.Select(p => p.Descriptor)] : [descriptor];
        foreach (var (profile, template) in ProfileLowering.Render(profiles, known,
            p =>
            {
                source.Declaration?.RequireProfile(p);
                return SqlRenderer.Compile(statement, p, null);
            }, rejected, token, knownSource: "render"))
        {
            if (template.Parameters.IsEmpty || template.Parameters.Any(p => p.Slot.Value < 1 || p.Slot.Value > descriptors.Length ||
                    p.Type != descriptors[(int)p.Slot.Value - 1] || p.ElementIndex != -1) ||
                template.Parameters.Select(p => p.Slot).Distinct().Count() != descriptors.Length)
                throw new InvalidOperationException("Unexpected explicit scalar occurrence.");
            templates.Add(profile.Name, new(template.Id, template.Sql, profile.Profile, template.Parameters,
                template.Lists, template.Result) { AppliedRuleIds = template.AppliedRules });
            layouts.Add(new(0, profile.Name), new([], [.. template.Parameters.Select(p =>
                new OccurrenceTokenBinding(p.Ordinal, (int)p.Slot.Value - 1, -1, TokenSourceKind.ExplicitParameterInput, (int)p.Slot.Value - 1, (int)p.Slot.Value - 1))]));
        }

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        int Step(EvaluationStepKind kind, IOperation operation, params int[] dependencies)
        {
            int index = steps.Count;
            steps.Add(new(index, kind, operation.Syntax.Span, [.. dependencies], operation.Type));
            return index;
        }
        int[] receiverSteps = source.Receiver is { } receiver ? [Step(EvaluationStepKind.Value, receiver)] : [];
        var handleSteps = source.Handles.Select(h => Step(EvaluationStepKind.Value, h, receiverSteps)).ToArray();
        int profileStep = Step(EvaluationStepKind.Value, source.Profile);
        int renderStep = Step(EvaluationStepKind.Guard, source.Render, [.. handleSteps, profileStep]);
        int valuesStep = Step(EvaluationStepKind.Value, source.Values, renderStep);
        int bindStep = Step(EvaluationStepKind.Binding, source.Bind, renderStep, valuesStep);
        int previous = bindStep;
        foreach (var argument in terminal.Arguments.Where(a => a.Parameter?.Ordinal != 0 && a.ArgumentKind != ArgumentKind.DefaultValue))
            previous = Step(EvaluationStepKind.TerminalArgument, argument.Value, previous);
        var inputs = ImmutableArray.CreateBuilder<ExplicitParameterInput>();
        for (int i = 0; i < descriptors.Length; i++)
        {
            int read = source.Window?.Inputs.IndexOf(i) ?? 0;
            var handle = source.Handles[read];
            inputs.Add(new(i, 0, ExplicitInputKind.Scalar, i, source.Window?.Parameters[i].Carrier ?? row, descriptors[i], handle,
                handle.Syntax.Span, handleSteps[read], source.Values, source.Values.Syntax.Span, valuesStep, -1, null, i));
        }
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(source.Bind, source.BindMethod, model, token), source.Bind.Syntax.Span,
            [renderStep, valuesStep], bindStep, profileStep, valuesStep, [.. inputs.Select(i => i.InputId)], layouts.ToImmutable(), 0, site.SourceSpan,
            site.SiteId, OwnershipProof.SingleUseRegion, false);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, source.Recipes, [], [.. inputs.Select(i => new ReplayBinding(i.InputId, i.InputId, null, null))], [],
            [boundary], [.. steps.Select(step => step.Ordinal)], [renderStep], identity.CanonicalName);
        return new(site, [], steps.ToImmutable(), [], inputs.ToImmutable(), [boundary], [new([], 0, node, [], templates.ToImmutable())],
            "Args_" + site.SiteId, shape, identity.CanonicalName, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId)
            { ExplicitScalar = source };

    }
}
