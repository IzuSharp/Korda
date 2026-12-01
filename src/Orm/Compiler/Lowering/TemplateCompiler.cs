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
        ImmutableArray<ProfileCandidate> profiles, CancellationToken token)
    {
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var captures = planner.Captures.ToImmutable();
        var (root, shape) = rowType.SpecialType == SpecialType.System_Int64
            ? Render(Sql.Select(WideField(expression, planner.Int32Descriptor)))
            : Render(Sql.Select(IntField(expression, planner.Int32Descriptor)));
        var steps = planner.Steps;
        var inputs = Enumerable.Range(0, steps.Count).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, inputs, null));
        var operation = RuntimeValuePlanner.Describe(terminal, endpoint, model, token);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind, operation, terminal.Syntax.Span,
            inputs, bind, null, -1, [], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        var identity = ClrIdentityBuilder.FromSymbol(rowType, model.Compilation);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, [.. expression.ReplayRecipes(), projection.ReplayRecipeId!],
            [.. captures.Select(c => new ReplayBinding(c.Ordinal, c.Ordinal, null, null))], [], [], [boundary], [.. inputs, bind], [],
            identity.CanonicalName);
        return new(site, captures, steps.ToImmutable(), planner.Groups, [], [boundary],
            [new([], 0, root, [.. captures.Select(c => c.Ordinal)], templates.ToImmutable())], "Args_" + site.SiteId,
            shape, identity.CanonicalName, [], profiles, replay, "Entry_" + site.SiteId) { ScalarExpression = expression };

        (SqlNode, ResultShape) Render<T>(Query<T> query)
        {
            foreach (var profile in profiles)
            {
                token.ThrowIfCancellationRequested();
                var template = SqlRenderer.Render(query, profile.Profile);
                templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile,
                    template.Parameters, template.ListParameters, template.Result) { AppliedRuleIds = template.AppliedRuleIds });
                var occurrences = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
                foreach (var occurrence in template.Parameters)
                {
                    long source = occurrence.Slot.Value - 1;
                    if (source < 0 || source >= captures.Length || occurrence.ElementIndex != -1)
                        throw new InvalidOperationException("The shared renderer returned an unknown scalar value origin.");
                    int ordinal = (int)source;
                    occurrences.Add(new(occurrence.Ordinal, ordinal, -1, TokenSourceKind.CaptureSlot, ordinal, 0));
                }
                layouts.Add(new(0, profile.Name), new([], occurrences.ToImmutable()));
            }
            return (query.Node, query.Projection.Shape);
        }
    }

    // Lower with the runtime's own field constructors. Host-local slots carry only a
    // descriptor and provenance; no application value or callback is used to render.
    private static Field<int> Parameter(int capture, SqlTypeDescriptor descriptor) => new(SqlTypes.Int32,
        SqlSemanticBuilder.Parameter(new SlotId(capture + 1L), descriptor), ParameterValues.Empty);

    private static Field<int> IntField(ScalarExpressionPlan expression, SqlTypeDescriptor descriptor)
    {
        if (expression.ConstantValue is { } value) return Sql.Literal(value, SqlTypes.Int32);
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
        var right = expression.RawOperandCaptureOrdinal is { } capture ? Parameter(capture, descriptor) : IntField(expression.Operands[1], descriptor);
        return expression.Binding.OperationId switch
        {
            "arithmetic.add" => left.Add(right),
            "arithmetic.subtract" => left.Subtract(right),
            "arithmetic.multiply" => left.Multiply(right),
            _ => throw new InvalidOperationException("Unknown widened arithmetic semantic recipe.")
        };
    }
}
