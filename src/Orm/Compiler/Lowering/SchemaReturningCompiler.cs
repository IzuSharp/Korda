using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class SchemaReturningCompiler
{
    internal static SchemaReturning? Prove(SemanticModel model, IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<CompiledSchemaModel> schemas, out string reason)
    {
        reason = "ORMPC003";
        if (call.Arguments.Length != 2 || binding.ReceiverOperations.IsEmpty ||
            call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is not IPropertyReferenceOperation field) return null;
        var root = call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
        CastExpressionSyntax? cast = null;
        if (root is IConversionOperation { Conversion.IsReference: true, Type.Name: "Mutation" } conversion)
        {
            if (!conversion.IsImplicit) cast = conversion.Syntax as CastExpressionSyntax;
            if (!conversion.IsImplicit && cast is null) return null;
            root = conversion.Operand;
        }
        if (root is IInvocationOperation application && FluentFrontend.IsApplicationOperation(model, application)) return null;
        var command = SchemaCommandCompiler.Prove(root, matcher, schemas, out reason);
        if (command == null || command.Comparison is not null || SchemaTableCompiler.Resolve(command.Table, schemas) is not { } relation ||
            SchemaTableCompiler.ResolveColumn(relation, command.Table, field) is not { Column.Nullable: false } column) return null;
        if (binding.ReplayRecipeId != "Korda.Orm.DmlOperations.ReturningResult") { reason = "ORMPC012"; return null; }
        return new(call, binding, command, field, column, cast);
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, SchemaReturning proof, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected,
        CancellationToken token)
    {
        var command = proof.Command;
        var table = SchemaTableCompiler.Declare(command.Relation, proof.Column, out var column);
        if (table == null || column is not IFieldPayload { Node: ColumnNode node } ||
            ScalarValueType.Find(result.RowType.SpecialType)?.Descriptor.ClrIdentity != node.Type.ClrIdentity) return null;
        DmlNode mutation = command.PredicateRecipe switch
        {
            null when command.Assignment is { } assignment => SchemaUpdateCompiler.Apply(table.Node, assignment),
            null => SqlSemanticBuilder.InsertDefaults(SqlSemanticBuilder.Insert(table.Node, [], null, null, null, [])),
            "Korda.Orm.Sql.True" => Delete(true), "Korda.Orm.Sql.False" => Delete(false), "Korda.Orm.Sql.Unknown" => Delete(null),
            _ => throw new InvalidOperationException("Unknown RETURNING mutation predicate.")
        };
        string kind = mutation switch { InsertNode => "insert", UpdateNode => "update", DeleteNode => "delete", _ => throw new InvalidOperationException("Unexpected mutation kind.") };
        var operation = proof.Binding.ReceiverOperations.Single(o => o.ReceiverKind == kind);
        var projection = SqlSemanticBuilder.ProjectColumn(node, node.Type, 0, ordinalAliases: false);
        var shape = ResultShape.Flat([projection]);
        var returning = SqlSemanticBuilder.Returning(mutation, [new ProjectionItem(node, projection.Alias, node.Type)]);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
        {
            if (argument.Parameter!.Ordinal != 0) { planner.TerminalArgument(argument); continue; }
            foreach (var input in proof.Call.Arguments)
            {
                if (input.Parameter!.Ordinal == 0) SchemaCommandCompiler.Evaluate(command, planner);
                else planner.SchemaBarrier(proof.Field);
            }
        }
        var steps = planner.Steps;
        var captures = planner.Captures.ToImmutable();
        var accepted = ProfileLowering.Render(profiles, SessionProfileFacts.ExactProfile(terminal, model, token), Render, rejected, token);
        foreach (var (candidate, template) in accepted)
        {
            templates.Add(candidate.Name, template);
            layouts.Add(new(0, candidate.Name), SchemaCommandCompiler.CaptureLayout(captures, template.Parameters));
        }
        var inputs = steps.Select(s => s.Ordinal).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, inputs, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind,
            RuntimeValuePlanner.Describe(terminal, endpoint, model, token), terminal.Syntax.Span, inputs, bind, null, -1,
            [], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        var row = ClrIdentityBuilder.FromSymbol(result.RowType, model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, [.. command.Recipes, proof.Binding.ReplayRecipeId!],
            [.. captures.Select(c => new ReplayBinding(c.Ordinal, c.Ordinal, null, null))], [], [], [boundary], [.. inputs, bind], [], row);
        return new(site, captures, steps.ToImmutable(), planner.Groups, [], [boundary], [new([], 0, returning, [.. captures.Select(c => c.Ordinal)], templates.ToImmutable())],
            "Args_" + site.SiteId, shape, row, [], [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId)
            { SchemaReturning = proof with { Selected = operation } };

        DeleteNode Delete(bool? value) => SqlSemanticBuilder.Delete(table.Node, [], SqlSemanticBuilder.Truth(value), false, null, []);

        RenderedPlan Render(SqlProfile profile)
        {
            var rules = profile.Rules ?? throw new KordaOrmException("KORM-DIALECT-001", operation.OperationId,
                "RETURNING requires the rules belonging to its selected profile.") { Profile = profile };
            var cell = rules.DescribeCapabilities(profile).Require(operation.OperationId, operation.AvailabilityId);
            if (cell.State is SqlCapabilityState.Unsupported or SqlCapabilityState.Unimplemented)
                throw new KordaOrmException("KORM-DIALECT-001", cell.ReasonId ?? operation.OperationId, $"Unavailable {operation.OperationId} for {profile.Family}.") { Profile = profile };
            return column switch
            {
                Field<int> value => RenderRow(value), Field<long> value => RenderRow(value),
                Field<bool> value => RenderRow(value), Field<string> value => RenderRow(value),
                Field<double> value => RenderRow(value), Field<decimal> value => RenderRow(value),
                _ => throw new InvalidOperationException("Unknown RETURNING scalar.")
            };

            RenderedPlan RenderRow<T>(Field<T> value)
            {
                var part = new ReturningMutation<T>(returning, ParameterValues.Empty, new Projection<T>(shape, [value]));
                var t = SqlRenderer.Render(part, profile);
                return new(t.Id, t.Sql, profile, t.Parameters, t.ListParameters, t.Result) { AppliedRuleIds = t.AppliedRuleIds };
            }
        }
    }
}
