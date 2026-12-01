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
        var slot = new SlotId(1);
        var parameter = SqlSemanticBuilder.Parameter(slot, descriptor) with { DeclaredName = "explicit", ConversionId = source.Declaration?.CodecId };
        SqlNode expression = source.Handles.Length == 2
            ? SqlSemanticBuilder.ScalarFunction(FunctionId.BitXor, [parameter, parameter], [descriptor, descriptor], descriptor)
            : parameter;
        var column = SqlSemanticBuilder.ProjectColumn(expression, descriptor, 0, ordinalAliases: false);
        var shape = ResultShape.Flat([column]);
        var node = SqlSemanticBuilder.SelectProjection([new(expression, column.Alias, descriptor)]);
        switch (source.ValueType.Member)
        {
            case nameof(AdvancedTypeCatalog.Cidr): Render(AdvancedTypeCatalog.Cidr.Type); break;
            case nameof(AdvancedTypeCatalog.Citext): Render(AdvancedTypeCatalog.Citext.Type); break;
            case nameof(AdvancedTypeCatalog.Hstore): Render(AdvancedTypeCatalog.Hstore.Type); break;
            case nameof(AdvancedTypeCatalog.Ltree): Render(AdvancedTypeCatalog.Ltree.Type); break;
            case nameof(AdvancedTypeCatalog.Inet): Render(AdvancedTypeCatalog.Inet.Type); break;
            case nameof(AdvancedTypeCatalog.Int4Range): Render(AdvancedTypeCatalog.Int4Range.Type); break;
            case nameof(AdvancedTypeCatalog.Int8Range): Render(AdvancedTypeCatalog.Int8Range.Type); break;
            case nameof(SqlTypes.Int8): Render(SqlTypes.Int8); break;
            case nameof(SqlTypes.NullableInt8): Render(SqlTypes.NullableInt8); break;
            case nameof(SqlTypes.UInt8): Render(SqlTypes.UInt8); break;
            case nameof(SqlTypes.DecimalInteger): Render(SqlTypes.DecimalInteger); break;
            case nameof(SqlTypes.NullableDecimalInteger): Render(SqlTypes.NullableDecimalInteger); break;
            case nameof(SqlTypes.NullableUInt8): Render(SqlTypes.NullableUInt8); break;
            case nameof(SqlTypes.Int16): Render(SqlTypes.Int16); break;
            case nameof(SqlTypes.NullableInt16): Render(SqlTypes.NullableInt16); break;
            case nameof(SqlTypes.UInt16): Render(SqlTypes.UInt16); break;
            case nameof(SqlTypes.NullableUInt16): Render(SqlTypes.NullableUInt16); break;
            case nameof(SqlTypes.UInt32): Render(SqlTypes.UInt32); break;
            case nameof(SqlTypes.NullableUInt32): Render(SqlTypes.NullableUInt32); break;
            case nameof(SqlTypes.Int32): Render(SqlTypes.Int32); break;
            case nameof(SqlTypes.Int64): Render(SqlTypes.Int64); break;
            case nameof(SqlTypes.Text): Render(SqlTypes.Text); break;
            case nameof(SqlTypes.Boolean): Render(SqlTypes.Boolean); break;
            case nameof(SqlTypes.Decimal): Render(SqlTypes.Decimal); break;
            case nameof(SqlTypes.Float64): Render(SqlTypes.Float64); break;
            default: throw new InvalidOperationException("Unsupported explicit parameter type.");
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
            [boundary], [.. steps.Select(step => step.Ordinal)], [renderStep], identity.CanonicalName);
        return new(site, [], steps.ToImmutable(), [], [input], [boundary], [new([], 0, node, [], templates.ToImmutable())],
            "Args_" + site.SiteId, shape, identity.CanonicalName, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId)
            { ExplicitScalar = source };

        void Render<T>(SqlType<T> type)
        {
            // Supply the renderer its actual built-in CLR result type. The complete SQL node
            // and declared layout above are built independently of this typed result carrier.
            var field = new Field<T>(type, expression, ParameterValues.Empty);
            var query = new Query<T>(new Projection<T>(shape, [field]), node, ParameterValues.Empty);
            foreach (var (profile, template) in ProfileLowering.Render(profiles, known, p => { source.Declaration?.RequireProfile(p); return SqlRenderer.Render(query, p); }, rejected, token, knownSource: "render"))
            {
                if (template.Parameters.IsEmpty || template.Parameters.Any(p => p.Slot != slot || p.Type != descriptor || p.ElementIndex != -1))
                    throw new InvalidOperationException("Unexpected explicit scalar occurrence.");
                templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile, template.Parameters,
                    template.ListParameters, template.Result) { AppliedRuleIds = template.AppliedRuleIds });
                layouts.Add(new(0, profile.Name), new([], [.. template.Parameters.Select(p =>
                    new OccurrenceTokenBinding(p.Ordinal, 0, -1, TokenSourceKind.ExplicitParameterInput, 0, 0))]));
            }
        }
    }
}
