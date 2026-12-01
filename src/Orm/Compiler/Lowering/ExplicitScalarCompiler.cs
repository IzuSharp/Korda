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
        var row = source.Setting.HasValue ? ((INamedTypeSymbol)source.Handles[0].Type!).TypeArguments.Single() : terminal.TargetMethod.TypeArguments.Single();
        var identity = ClrIdentityBuilder.FromSymbol(row, model.Compilation);
        var runtimeType = source.ValueType.Descriptor;
        var descriptor = SqlTypeDescriptor.FromMetadata(runtimeType.Id, identity, runtimeType.Nullability, runtimeType.Facets);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactFactoryProfile(source.Profile, model, token);
        var slot = new SlotId(1);
        SqlNode node;
        ResultShape? result;
        IStatementPart statement;
        if (source.Setting is { } setting)
        {
            node = new ControlStatementNode(setting.Kind, setting.Name, SqlSemanticBuilder.Parameter(slot, descriptor));
            statement = new SqlStatement(node, ParameterValues.Empty);
            result = null;
        }
        else
        {
            var parameter = SqlSemanticBuilder.Parameter(slot, descriptor) with { DeclaredName = "explicit", ConversionId = source.Declaration?.CodecId };
            SqlNode expression = source.Handles.Length == 2
                ? SqlSemanticBuilder.ScalarFunction(FunctionId.BitXor, [parameter, parameter], [descriptor, descriptor], descriptor)
                : parameter;
            var column = SqlSemanticBuilder.ProjectColumn(expression, descriptor, 0, ordinalAliases: false);
            result = ResultShape.Flat([column]);
            node = SqlSemanticBuilder.SelectProjection([new(expression, column.Alias, descriptor)]);
            statement = new CompiledStatement(node, result);
        }
        string resultIdentity = result is null ? "nonquery" : identity.CanonicalName;
        foreach (var (profile, template) in ProfileLowering.Render(profiles, known,
            p =>
            {
                source.Declaration?.RequireProfile(p);
                return SqlRenderer.Compile(statement, p, null);
            }, rejected, token, knownSource: "render"))
        {
            if (template.Parameters.IsEmpty || template.Parameters.Any(p => p.Slot != slot || p.Type != descriptor || p.ElementIndex != -1))
                throw new InvalidOperationException("Unexpected explicit scalar occurrence.");
            templates.Add(profile.Name, new(template.Id, template.Sql, profile.Profile, template.Parameters,
                template.Lists, template.Result) { AppliedRuleIds = template.AppliedRules, SessionRequirement = template.Requirement });
            layouts.Add(new(0, profile.Name), new([], [.. template.Parameters.Select(p =>
                new OccurrenceTokenBinding(p.Ordinal, 0, -1, TokenSourceKind.ExplicitParameterInput, 0, 0))]));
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
        var input = new ExplicitParameterInput(0, 0, ExplicitInputKind.Scalar, 0, row, descriptor, source.Handles[0],
            source.Handles[0].Syntax.Span, handleSteps[0], source.Values, source.Values.Syntax.Span, valuesStep, -1, null, 0);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(source.Bind, source.BindMethod, model, token), source.Bind.Syntax.Span,
            [renderStep, valuesStep], bindStep, profileStep, valuesStep, [0], layouts.ToImmutable(), 0, site.SourceSpan,
            site.SiteId, OwnershipProof.SingleUseRegion, false);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, source.Recipes, [], [new(0, 0, null, null)], [],
            [boundary], [.. steps.Select(step => step.Ordinal)], [renderStep], resultIdentity);
        return new(site, [], steps.ToImmutable(), [], [input], [boundary], [new([], 0, node, [], templates.ToImmutable())],
            "Args_" + site.SiteId, result, resultIdentity, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId)
            { ExplicitScalar = source };

    }
}
