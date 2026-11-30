using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class TemplateCompiler
{
    internal static CompiledSitePlan CompileScalar(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, IInvocationOperation field, MethodBinding atom, bool isCapture,
        ImmutableArray<string> recipes, ImmutableArray<ProfileCandidate> profiles, CancellationToken token)
    {
        // No runtime argument is needed to construct a parameter node. Its identity
        // is local to this site and independent of the host's global SlotId allocator.
        var slot = new SlotId(1);
        var builtin = SqlTypes.Int32.Descriptor;
        var identity = ClrIdentityBuilder.FromSymbol(site.ResultSymbol, model.Compilation);
        var descriptor = SqlTypeDescriptor.FromMetadata(builtin.Id, identity, builtin.Nullability, builtin.Facets);
        var query = Sql.Select(isCapture
            ? new Field<int>(SqlTypes.Int32, SqlSemanticBuilder.Parameter(slot, descriptor), ParameterValues.Empty)
            : Sql.One());
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        foreach (var profile in profiles)
        {
            token.ThrowIfCancellationRequested();
            var template = SqlRenderer.Render(query, profile.Profile);
            templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile,
                template.Parameters, template.ListParameters, template.Result));
            var occurrences = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
            foreach (var occurrence in template.Parameters)
            {
                if (!isCapture || occurrence.Slot != slot || occurrence.ElementIndex != -1)
                    throw new InvalidOperationException("The rendered scalar uses an unknown value origin.");
                occurrences.Add(new(occurrence.Ordinal, 0, -1, TokenSourceKind.CaptureSlot, 0, 0));
            }
            layouts.Add(new(0, profile.Name), new([], occurrences.ToImmutable()));
        }

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        var captures = ImmutableArray.CreateBuilder<CaptureSlot>();
        var groups = ImmutableArray.CreateBuilder<EvaluationGroup>();
        // A named static extension call may evaluate its session before building the query.
        foreach (var argument in terminal.Arguments)
        {
            if (argument.Parameter!.Ordinal == 1)
                steps.Add(new(steps.Count, EvaluationStepKind.TerminalArgument,
                    RuntimeValuePlanner.SourceExpression(argument).Span, [], argument.Parameter.Type));
            else if (isCapture)
                AddCapture(model, site, atom, field, descriptor, steps, captures, groups, token);
        }
        var inputs = Enumerable.Range(0, steps.Count).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, inputs, null));
        var operation = RuntimeValuePlanner.Describe(terminal, endpoint, model, token);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind, operation, terminal.Syntax.Span,
            inputs, bind, null, -1, [], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, recipes, isCapture ? [new(0, 0, null, null)] : [],
            [], [], [boundary], [.. inputs, bind], [], identity.CanonicalName);
        return new(site, captures.ToImmutable(), steps.ToImmutable(), groups.ToImmutable(), [], [boundary],
            [new([], 0, query.Node, isCapture ? [0] : [], templates.ToImmutable())], "Args_" + site.SiteId,
            query.Projection.Shape, identity.CanonicalName, [], profiles, replay, "Entry_" + site.SiteId);
    }

    private static void AddCapture(SemanticModel model, QuerySite site, MethodBinding atom, IInvocationOperation field,
        SqlTypeDescriptor descriptor, ImmutableArray<EvaluationStep>.Builder steps,
        ImmutableArray<CaptureSlot>.Builder captures, ImmutableArray<EvaluationGroup>.Builder groups, CancellationToken token)
    {
        var operation = RuntimeValuePlanner.Describe(field, atom, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in field.Arguments)
        {
            var span = RuntimeValuePlanner.SourceExpression(argument).Span;
            int ordinal = argument.Parameter!.Ordinal;
            inputs.Add(new(inputs.Count, steps.Count, ordinal == 0 ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier,
                argument.Parameter.Type, argument.Value, span, operation.Conversions[inputs.Count], ordinal, null, null, null));
            steps.Add(new(steps.Count, EvaluationStepKind.Value, span, [], argument.Parameter.Type));
        }
        int capture = steps.Count;
        var value = inputs.Single(i => i.ParameterOrdinal == 0);
        var contracts = model.Compilation.SourceModule.ReferencedAssemblySymbols.Single(a => a.Name == "Korda.Orm.Contracts");
        var captureMethod = contracts.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture")
            .OfType<IMethodSymbol>().Single().Construct(value.ParameterType);
        steps.Add(new(capture, EvaluationStepKind.Capture, field.Syntax.Span,
            [.. inputs.Select(i => i.EvaluationStepOrdinal)], value.ParameterType));
        captures.Add(new(0, value.ParameterType, descriptor, value.Expression, operation, 0, captureMethod, null, capture));
        groups.Add(new(0, operation, field.Syntax.Span, null, inputs.ToImmutable(), atom.EvaluationRecipeId, [capture],
            new(0, "Tokens_" + site.SiteId, [new(0, 0, value.ParameterType, descriptor)])));
    }
}
