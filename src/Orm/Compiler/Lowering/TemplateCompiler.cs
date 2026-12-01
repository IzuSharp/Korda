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
        ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token, DtoProjection? dto = null)
    {
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var captures = planner.Captures.ToImmutable();
        var fields = new ScalarFieldCompiler(captures, planner.Int32Descriptor, planner.TextDescriptor);
        var (root, shape) = (dto?.ColumnType ?? ScalarValueType.Find(rowType))?.Member switch
        {
            nameof(SqlTypes.Int8) => Render<sbyte>(e => fields.Leaf(e, SqlTypes.Int8)),
            nameof(SqlTypes.NullableInt8) => Render<sbyte?>(e => fields.Leaf(e, SqlTypes.NullableInt8)),
            nameof(SqlTypes.UInt8) => Render<byte>(e => fields.Leaf(e, SqlTypes.UInt8)),
            nameof(SqlTypes.DecimalInteger) => Render<System.Numerics.BigInteger>(e => fields.Leaf(e, SqlTypes.DecimalInteger)),
            nameof(SqlTypes.NullableDecimalInteger) => Render<System.Numerics.BigInteger?>(e => fields.Leaf(e, SqlTypes.NullableDecimalInteger)),
            nameof(SqlTypes.NullableUInt8) => Render<byte?>(e => fields.Leaf(e, SqlTypes.NullableUInt8)),
            nameof(SqlTypes.Int16) => Render<short>(e => fields.Leaf(e, SqlTypes.Int16)),
            nameof(SqlTypes.NullableInt16) => Render<short?>(e => fields.Leaf(e, SqlTypes.NullableInt16)),
            nameof(SqlTypes.UInt16) => Render<ushort>(e => fields.Leaf(e, SqlTypes.UInt16)),
            nameof(SqlTypes.NullableUInt16) => Render<ushort?>(e => fields.Leaf(e, SqlTypes.NullableUInt16)),
            nameof(SqlTypes.UInt32) => Render<uint>(e => fields.Leaf(e, SqlTypes.UInt32)),
            nameof(SqlTypes.NullableUInt32) => Render<uint?>(e => fields.Leaf(e, SqlTypes.NullableUInt32)),
            nameof(SqlTypes.Int32) => Render(fields.Int32),
            nameof(SqlTypes.NullableInt32) => Render<int?>(e => fields.Leaf(e, SqlTypes.NullableInt32)),
            nameof(SqlTypes.Int64) => Render(fields.Int64),
            nameof(SqlTypes.NullableInt64) => Render<long?>(e => fields.Leaf(e, SqlTypes.NullableInt64)),
            nameof(SqlTypes.Float32) => Render<float>(e => fields.Leaf(e, SqlTypes.Float32)),
            nameof(SqlTypes.NullableFloat32) => Render<float?>(e => fields.Leaf(e, SqlTypes.NullableFloat32)),
            nameof(SqlTypes.NullableDecimal) => Render<decimal?>(e => fields.Leaf(e, SqlTypes.NullableDecimal)),
            nameof(SqlTypes.Boolean) => Render<bool>(e => fields.Leaf(e, SqlTypes.Boolean)),
            nameof(SqlTypes.Binary) => Render(fields.Binary),
            nameof(SqlTypes.Text) => Render(fields.Text),
            nameof(SqlTypes.Date) => Render<System.DateOnly>(e => fields.Leaf(e, SqlTypes.Date)),
            nameof(SqlTypes.NullableDate) => Render<System.DateOnly?>(e => fields.Leaf(e, SqlTypes.NullableDate)),
            nameof(SqlTypes.Time) => Render<System.TimeOnly>(e => fields.Leaf(e, SqlTypes.Time)),
            nameof(SqlTypes.NullableTime) => Render<System.TimeOnly?>(e => fields.Leaf(e, SqlTypes.NullableTime)),
            nameof(SqlTypes.Timestamp) => Render<System.DateTime>(e => fields.Leaf(e, SqlTypes.Timestamp)),
            nameof(SqlTypes.NullableTimestamp) => Render<System.DateTime?>(e => fields.Leaf(e, SqlTypes.NullableTimestamp)),
            nameof(SqlTypes.TimestampTz) => Render<System.DateTimeOffset>(e => fields.Leaf(e, SqlTypes.TimestampTz)),
            nameof(SqlTypes.NullableTimestampTz) => Render<System.DateTimeOffset?>(e => fields.Leaf(e, SqlTypes.NullableTimestampTz)),
            nameof(SqlTypes.Uuid) => Render<System.Guid>(e => fields.Leaf(e, SqlTypes.Uuid)),
            nameof(SqlTypes.NullableUuid) => Render<System.Guid?>(e => fields.Leaf(e, SqlTypes.NullableUuid)),
            nameof(SqlTypes.Float64) => Render<double>(e => fields.Leaf(e, SqlTypes.Float64)),
            nameof(SqlTypes.NullableFloat64) => Render<double?>(e => fields.Leaf(e, SqlTypes.NullableFloat64)),
            nameof(SqlTypes.Decimal) => Render<decimal>(e => fields.Leaf(e, SqlTypes.Decimal)),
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
        if (dto is not null) recipes = recipes.Append(dto.AliasBinding.ReplayRecipeId!).Append(dto.ProjectBinding.ReplayRecipeId!);
        if (!expression.IsQuery) recipes = recipes.Append(projection.ReplayRecipeId!);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, [.. recipes],
            [.. captures.Select(c => new ReplayBinding(c.Ordinal, c.Ordinal, null, null))], [], [], [boundary], [.. inputs, bind], [],
            identity.CanonicalName);
        var usedCaptures = layouts.Values.SelectMany(l => l.OccurrenceTokenMap).Select(o => o.SourceId).Distinct().Order();
        return new(site, captures, steps.ToImmutable(), planner.Groups, [], [boundary],
            [new([], 0, root, [.. usedCaptures], templates.ToImmutable())], "Args_" + site.SiteId,
            shape, identity.CanonicalName, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId) { ScalarExpression = expression, DtoProjection = dto };

        (SqlNode, ResultShape) Render<T>(Func<ScalarExpressionPlan, Field<T>> buildField)
        {
            IStatementPart part;
            if (dto is null)
            {
                part = fields.Query(expression, buildField);
            }
            else
            {
                var field = buildField(expression);
                var type = field.Type.Descriptor;
                var alias = SqlSemanticBuilder.Alias(field.Node, dto.Alias);
                var column = SqlSemanticBuilder.ProjectColumn(alias, type, 0, ordinalAliases: false);
                var query = SqlSemanticBuilder.SelectProjection([new(SqlSemanticBuilder.Unalias(alias), column.Alias, type)]);
                part = new CompiledStatement(query, ResultShape.Flat([column]));
            }
            var known = SessionProfileFacts.ExactProfile(terminal, model, token);
            foreach (var (profile, template) in ProfileLowering.Render(profiles, known,
                p => SqlRenderer.Compile(part, p, null), rejected, token))
                Record(profile, new(template.Id, template.Sql, profile.Profile, template.Parameters, template.Lists,
                    template.Result) { AppliedRuleIds = template.AppliedRules });
            return (part.StatementNode, part.DeclaredResult!);
        }

        void Record(ProfileCandidate profile, RenderedPlan template)
        {
            templates.Add(profile.Name, template);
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
