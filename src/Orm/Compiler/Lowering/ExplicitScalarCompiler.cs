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
        ExplicitScalarBinding source, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        if (source.Membership is { } membership)
            return ExplicitListCompiler.Compile(model, site, terminal, source, membership, profiles, rejected, token);
        var row = source switch
        {
            { ClosedCommand: not null } => model.Compilation.GetSpecialType(SpecialType.System_Int32),
            { IsCommand: true } => ((INamedTypeSymbol)source.Handles[0].Type!).TypeArguments.Single(),
            _ => terminal.TargetMethod.TypeArguments.Single()
        };
        var identity = ClrIdentityBuilder.FromSymbol(row, model.Compilation);
        var runtimeType = source.ParameterGroup?.Parameters[0].Descriptor ?? source.ValueType!.Descriptor;
        var descriptor = source.ParameterGroup is not null ? runtimeType :
            SqlTypeDescriptor.FromMetadata(runtimeType.Id, identity, runtimeType.Nullability, runtimeType.Facets);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactFactoryProfile(source.Profile, model, token);
        ResultShape? shape;
        SqlNode node;
        if (source.ClosedCommand is { } closed)
        {
            shape = null;
            node = closed.Body.StatementNode;
        }
        else if (source.Setting is { } setting)
        {
            shape = null;
            node = new ControlStatementNode(setting.Kind, setting.Name, SqlSemanticBuilder.Parameter(new SlotId(1), descriptor));
        }
        else if (source.Mutation is { } mutation)
        {
            shape = null;
            node = mutation.Body.Node;
        }
        else if (source.Window is { } window)
        {
            shape = window.Body.DeclaredResult;
            node = window.Body.StatementNode;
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
            var projection = SqlSemanticBuilder.SelectProjection([new(expression, column.Alias, descriptor)]);
            node = source.Page is { } page ? SqlSemanticBuilder.Page(projection, parameter, offset: page.OperationId == "query.offset") : projection;
        }
        IStatementPart statement = source.ClosedCommand?.Body ?? (source.Mutation is { } command ? command.Body :
            shape is null ? new SqlStatement(node, ParameterValues.Empty) : new CompiledStatement(node, shape));
        string resultIdentity = shape is null ? "nonquery" : identity.CanonicalName;
        ImmutableArray<SqlTypeDescriptor> descriptors = source switch
        {
            { ClosedCommand: not null } => [],
            { ParameterGroup: { } declared } => [.. declared.Parameters.Select(p => p.Descriptor)],
            _ => [descriptor]
        };
        var raw = source.Window?.Raw;
        var valueCalls = source.Window?.ValueCalls ?? [];
        var captures = source.Window?.Captures ?? [];
        int capturesCount = captures.Length;
        descriptors = [.. captures.Select(c => c.Descriptor), .. descriptors];
        foreach (var (profile, template) in ProfileLowering.Render(profiles, known,
            p =>
            {
                source.Declaration?.RequireProfile(p);
                return SqlRenderer.Compile(statement, p, null);
            }, rejected, token, knownSource: "render"))
        {
            if (template.Parameters.IsEmpty != descriptors.IsEmpty || template.Parameters.Any(p => p.Slot.Value < 1 || p.Slot.Value > descriptors.Length ||
                    p.Type != descriptors[(int)p.Slot.Value - 1] || p.ElementIndex != -1) ||
                template.Parameters.Select(p => p.Slot).Distinct().Count() != descriptors.Length)
                throw new InvalidOperationException("Unexpected explicit scalar occurrence.");
            templates.Add(profile.Name, new(template.Id, template.Sql, profile.Profile, template.Parameters,
                template.Lists, template.Result) { AppliedRuleIds = template.AppliedRules, SessionRequirement = template.Requirement, RequiresZeroRowsets = statement is DeclaredSqlCommand });
            layouts.Add(new(0, profile.Name), new(template.Id, [], [.. template.Parameters.Select(p =>
            {
                int slot = (int)p.Slot.Value - 1;
                return slot < capturesCount ? new OccurrenceTokenBinding(p.Ordinal, slot, -1, TokenSourceKind.CaptureSlot, slot, 0) :
                    new OccurrenceTokenBinding(p.Ordinal, slot, -1, TokenSourceKind.ExplicitParameterInput, slot - capturesCount, slot);
            })]));
        }

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        var frozen = ImmutableArray<CaptureSlot>.Empty;
        var groups = ImmutableArray<EvaluationGroup>.Empty;
        var reads = source.Handles.Concat(source.ParameterGroup?.Declarations ?? []).OrderBy(r => r.Syntax.SpanStart).ToArray();
        var readSteps = new Dictionary<Microsoft.CodeAnalysis.Text.TextSpan, int>();
        if (capturesCount > 0)
        {
            var planner = new ScalarExpressionPlanner(model, site, matcher, token);
            if (raw is not null)
            {
                planner.FreezeWindowArgument(raw);
                foreach (var read in reads)
                    readSteps.Add(read.Syntax.Span, planner.Groups.Single().Inputs.Single(input =>
                        input.SourceSpan.Contains(read.Syntax.Span)).EvaluationStepOrdinal);
            }
            else
            {
                // The original query interleaves handle/field reads and snapshot callbacks in C# source order.
                var sourceOrder = valueCalls.Select(c => (IOperation)c.Call).Concat(reads).OrderBy(input => input.Syntax.SpanStart);
                foreach (var input in sourceOrder)
                {
                    if (input is ILocalReferenceOperation)
                    {
                        int index = planner.Steps.Count;
                        readSteps.Add(input.Syntax.Span, index);
                        planner.Steps.Add(new(index, EvaluationStepKind.Value, input.Syntax.Span, [], input.Type));
                    }
                    else planner.FreezeWindowArgument(valueCalls.Single(c => ReferenceEquals(c.Call, input)));
                }
            }
            frozen = planner.Captures.ToImmutable();
            groups = planner.Groups;
            steps.AddRange(planner.Steps);
        }
        int Step(EvaluationStepKind kind, IOperation operation, params int[] dependencies)
        {
            int index = steps.Count;
            steps.Add(new(index, kind, operation.Syntax.Span, [.. dependencies], operation.Type));
            return index;
        }
        int[] receiverSteps = source.Receiver is { } receiver ? [Step(EvaluationStepKind.Value, receiver)] : [];
        if (capturesCount == 0)
            foreach (var read in reads) readSteps.Add(read.Syntax.Span, Step(EvaluationStepKind.Value, read, receiverSteps));
        var handleSteps = source.Handles.Select(h => readSteps[h.Syntax.Span]).ToArray();
        // A later Bind reads the immutable template. Its factory and profile already ran
        // at the declaration, even if previous bindings failed or never ran.
        bool initializes = source.Retained is not { FirstUse: false };
        int? queryStep = source.Combined ? Step(EvaluationStepKind.Value, source.Query, [.. steps.Select(step => step.Ordinal)]) : null;
        int profileStep = initializes ? Step(EvaluationStepKind.Value, source.Profile,
            queryStep is int queryInput ? [queryInput] : [.. frozen.Select(c => c.EvaluationStepOrdinal)]) :
            Step(EvaluationStepKind.Value, source.Retained!.Read);
        int renderStep, valuesStep;
        if (!source.Combined)
        {
            renderStep = initializes ? Step(EvaluationStepKind.Guard, source.Render, [.. readSteps.Values, profileStep]) : profileStep;
            if (source.Retained is { FirstUse: true } retained) renderStep = Step(EvaluationStepKind.Value, retained.Read, renderStep);
            valuesStep = Step(EvaluationStepKind.Value, source.Values, renderStep);
        }
        else
        {
            valuesStep = Step(EvaluationStepKind.Value, source.Values, profileStep);
            renderStep = Step(EvaluationStepKind.Guard, source.Render, [.. readSteps.Values, valuesStep]);
        }
        int bindStep = Step(EvaluationStepKind.Binding, source.Bind, renderStep, valuesStep);
        int previous = bindStep;
        foreach (var argument in terminal.Arguments.Where(a => a.Parameter?.Ordinal != 0 && a.ArgumentKind != ArgumentKind.DefaultValue))
            previous = Step(EvaluationStepKind.TerminalArgument, argument.Value, previous);
        var inputs = ImmutableArray.CreateBuilder<ExplicitParameterInput>();
        for (int i = 0; i < descriptors.Length - capturesCount; i++)
        {
            int read = source.ParameterGroup?.Inputs.IndexOf(i) ?? 0;
            var handle = source.Handles[read];
            inputs.Add(new(i, 0, ExplicitInputKind.Scalar, i + capturesCount, source.ParameterGroup?.Parameters[i].Carrier ?? row, descriptors[i + capturesCount], handle,
                handle.Syntax.Span, handleSteps[read], source.Values, source.Values.Syntax.Span, valuesStep, -1, null, i + capturesCount));
        }
        var boundary = new BindingBoundaryPlan(0, source.Combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(source.Bind, source.BindMethod, model, token), source.Bind.Syntax.Span,
            queryStep is int queryOrdinal ? [queryOrdinal, profileStep, valuesStep] : [renderStep, valuesStep], bindStep, profileStep, valuesStep, [.. inputs.Select(i => i.InputId)], layouts.ToImmutable(), 0, site.SourceSpan,
            site.SiteId, OwnershipProof.SingleUseRegion, descriptors.IsEmpty);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, source.Recipes, [.. frozen.Select(c => new ReplayBinding(c.Ordinal, c.Ordinal, null, null))], [.. inputs.Select(i => new ReplayBinding(i.InputId, i.LogicalSlot, null, null))], [],
            [boundary], [.. steps.Select(step => step.Ordinal)], [renderStep], resultIdentity);
        return new(site, frozen, steps.ToImmutable(), groups, inputs.ToImmutable(), [boundary], [new([], 0, node, [.. frozen.Select(c => c.Ordinal)], templates.ToImmutable())],
            "Args_" + site.SiteId, shape, resultIdentity, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId)
            { ExplicitScalar = source };

    }
}
