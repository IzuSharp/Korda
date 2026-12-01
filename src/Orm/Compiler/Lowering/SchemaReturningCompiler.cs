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
        if (binding.ReceiverOperations.IsEmpty || call.Arguments.Length != call.TargetMethod.Arity + 1) return null;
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
        if (command == null || command.Comparison is not null || SchemaTableCompiler.Resolve(command.Table, schemas) is not { } relation)
            return null;
        var fields = ImmutableArray.CreateBuilder<ReturningField>();
        foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Skip(1))
        {
            if (argument.Value is not IPropertyReferenceOperation getter ||
                SchemaTableCompiler.ResolveColumn(relation, command.Table, getter) is not { Column.Nullable: false } column) return null;
            fields.Add(new(getter, column));
        }
        if (binding.ReplayRecipeId != "Korda.Orm.DmlOperations.ReturningResult") { reason = "ORMPC012"; return null; }
        return new(call, binding, command, fields.ToImmutable(), cast);
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, SchemaReturning proof, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected,
        CancellationToken token)
    {
        var command = proof.Command;
        var table = SchemaTableCompiler.Declare(command.Relation, null, out _);
        if (table == null) return null;
        var declared = table.Node.DeclaredColumns.ToDictionary(c => c.Name.Segments[0], StringComparer.Ordinal);
        var columns = proof.Fields.Select(field => declared[field.Column.Column.Name]).ToImmutableArray();
        var carriers = proof.Call.TargetMethod.TypeArguments;
        for (int i = 0; i < columns.Length; i++)
            if (ScalarValueType.Find(carriers[i].SpecialType)?.Descriptor.ClrIdentity != columns[i].Type.ClrIdentity)
                return null;
        DmlNode mutation = command.PredicateRecipe switch
        {
            null when command.Assignment is { } assignment => SchemaUpdateCompiler.Apply(table.Node, assignment),
            null => SqlSemanticBuilder.InsertDefaults(SqlSemanticBuilder.Insert(table.Node, [], null, null, null, [])),
            "Korda.Orm.Sql.True" => Delete(true), "Korda.Orm.Sql.False" => Delete(false), "Korda.Orm.Sql.Unknown" => Delete(null),
            _ => throw new InvalidOperationException("Unknown RETURNING mutation predicate.")
        };
        string kind = mutation switch { InsertNode => "insert", UpdateNode => "update", DeleteNode => "delete", _ => throw new InvalidOperationException("Unexpected mutation kind.") };
        var operation = proof.Binding.ReceiverOperations.Single(o => o.ReceiverKind == kind);
        var resultColumns = columns.Select((column, index) => SqlSemanticBuilder.ProjectColumn(column, column.Type, index,
            ordinalAliases: columns.Length > 1)).ToImmutableArray();
        var shape = ResultShape.Flat(resultColumns);
        var returning = SqlSemanticBuilder.Returning(mutation, [.. columns.Select((node, i) => new ProjectionItem(node, resultColumns[i].Alias, node.Type))]);
        var part = new CompiledStatement(returning, shape);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
        {
            if (argument.Parameter!.Ordinal != 0) { planner.TerminalArgument(argument); continue; }
            foreach (var input in proof.Call.Arguments)
            {
                if (input.Parameter!.Ordinal == 0) SchemaCommandCompiler.Evaluate(command, planner);
                else planner.SchemaBarrier(proof.Fields[input.Parameter.Ordinal - 1].Getter);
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
            var t = SqlRenderer.Compile(part, profile, null);
            return new(t.Id, t.Sql, profile, t.Parameters, t.Lists, t.Result) { AppliedRuleIds = t.AppliedRules };
        }
    }
}
