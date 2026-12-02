using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class SchemaCommandCompiler
{
    internal static bool IsTerminal(IInvocationOperation call, string? binding)
    {
        const string prefix = "M:Korda.Orm.Execution.MutationExecutionExtensions.";
        return call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Execution" &&
            (binding, call.TargetMethod.OriginalDefinition.GetDocumentationCommentId()) is
            ("execution.execute", prefix + "Execute(Korda.Orm.Mutation,Korda.Orm.Execution.OrmSession)") or
            ("execution.execute-async", prefix + "ExecuteAsync(Korda.Orm.Mutation,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)");
    }

    internal static SchemaCommand? Prove(IOperation operand, KnownMethodMatcher matcher,
        ImmutableArray<CompiledSchemaModel> schemas, out string reason)
    {
        reason = "ORMPC003";
        if (operand is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) operand = upcast.Operand;
        if (operand is not IInvocationOperation clause) return null;
        var (outer, error) = matcher.Match(clause.TargetMethod);
        if (error is not null) { reason = error; return null; }
        if (outer!.OperationId == "update.confirm-all-rows")
            return SchemaUpdateCompiler.Prove(clause, outer, matcher, schemas, out reason);
        bool insert = outer.OperationId == "insert.defaults";
        if (!insert && outer.OperationId != "delete.where") return null;
        if (clause.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation target ||
            target.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not IPropertyReferenceOperation table ||
            target.Syntax is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 }) return null;
        var (inner, targetError) = matcher.Match(target.TargetMethod);
        if (targetError is not null) { reason = targetError; return null; }
        if (inner!.OperationId != (insert ? "insert.target" : "delete.target") || SchemaTableCompiler.Resolve(table, schemas) is not { } relation)
            return null;
        if (outer.ReplayRecipeId != (insert ? "Korda.Orm.DmlOperations.DefaultValues" : "Korda.Orm.DmlOperations.Where") ||
            inner.ReplayRecipeId != (insert ? "Korda.Orm.Sql.InsertInto" : "Korda.Orm.Sql.DeleteFrom"))
        { reason = "ORMPC012"; return null; }
        IInvocationOperation? condition = null;
        string? recipe = null;
        SchemaComparison? comparison = null;
        if (!insert)
        {
            if (clause.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value is not IInvocationOperation test) return null;
            var (predicate, predicateError) = matcher.Match(test.TargetMethod);
            if (predicateError is not null) { reason = predicateError; return null; }
            recipe = predicate!.ReplayRecipeId;
            if (test.Arguments.IsEmpty)
            {
                if (predicate.OperationId is not ("atom.a04.true" or "atom.a04.false" or "atom.a04.unknown")) return null;
                if (recipe != "Korda.Orm.Sql." + test.TargetMethod.Name) { reason = "ORMPC012"; return null; }
            }
            else
            {
                if (predicate.OperationId is not ("atom.a05.eq" or "atom.a05.ne" or "atom.a05.lt" or "atom.a05.le" or "atom.a05.gt" or "atom.a05.ge") ||
                    test.TargetMethod.TypeArguments is not [{ SpecialType: SpecialType.System_Int32 or SpecialType.System_Int64 }] ||
                    test.Arguments.Length != 2 || predicate.ParameterRoles[1].Role != ArgumentRole.RuntimeValue ||
                    test.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IPropertyReferenceOperation field ||
                    SchemaTableCompiler.ResolveColumn(relation, table, field) is not { Column.Nullable: false } declared)
                    return null;
                if (recipe != "Korda.Orm.FieldOperations." + test.TargetMethod.Name || predicate.EvaluationRecipeId != "capture.after-inputs")
                { reason = "ORMPC012"; return null; }
                comparison = new(test, predicate, field, declared);
            }
            condition = test;
        }
        return new(clause, target, table, relation.Table, condition, recipe, recipe is null ?
            [inner.ReplayRecipeId, outer.ReplayRecipeId] : [inner.ReplayRecipeId, recipe, outer.ReplayRecipeId]) { Comparison = comparison };
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        SchemaCommand command, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        if (SchemaTableCompiler.Declare(command.Relation, command.Comparison?.Column, out var selected) is not { } table) return null;
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
        {
            if (argument.Parameter!.Ordinal != 0) { planner.TerminalArgument(argument); continue; }
            Evaluate(command, planner);
        }
        Mutation? mutation = command.PredicateRecipe switch
        {
            null when command.Assignment is { } assignment => new UpdateBuilder(SchemaUpdateCompiler.Apply(table.Node, assignment), ParameterValues.Empty),
            null => Sql.InsertInto(table).DefaultValues(),
            "Korda.Orm.Sql.True" => Sql.DeleteFrom(table).Where(Sql.True()),
            "Korda.Orm.Sql.False" => Sql.DeleteFrom(table).Where(Sql.False()),
            "Korda.Orm.Sql.Unknown" => Sql.DeleteFrom(table).Where(Sql.Unknown()),
            _ when selected is Field<int> column => Compare(column),
            _ when selected is Field<long> column => Compare(column),
            _ => null
        };
        if (mutation is null) return null;
        return CompileNonQuery(model, site, terminal, endpoint, planner, mutation.Node, command.Recipes,
            profile => SqlRenderer.Render(mutation, profile), profiles, rejected, token) with { SchemaCommand = command };

        DeleteBuilder Compare<T>(Field<T> column)
        {
            var descriptor = planner.Captures.Single().Descriptor;
            if (descriptor != column.TypeDescriptor) throw new InvalidOperationException("The scalar capture differs from its generated column descriptor.");
            var right = new Field<T>(column.Type, SqlSemanticBuilder.Parameter(new SlotId(1), descriptor), ParameterValues.Empty);
            var predicate = command.Comparison!.Binding.OperationId switch
            {
                "atom.a05.eq" => column.Eq(right), "atom.a05.ne" => column.Ne(right), "atom.a05.lt" => column.Lt(right),
                "atom.a05.le" => column.Le(right), "atom.a05.gt" => column.Gt(right), "atom.a05.ge" => column.Ge(right),
                _ => throw new InvalidOperationException("Unknown column comparison.")
            };
            return Sql.DeleteFrom(table).Where(predicate);
        }
    }

    internal static CompiledSitePlan CompileNonQuery(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, ScalarExpressionPlanner planner, SqlNode root, ImmutableArray<string> recipes,
        Func<SqlProfile, RenderedMutationTemplate> render, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var captures = planner.Captures.ToImmutable();
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactProfile(terminal, model, token);
        var accepted = ProfileLowering.Render(profiles, known, render, rejected, token);
        foreach (var (profile, t) in accepted)
        {
            templates.Add(profile.Name, new(t.Id, t.Sql, t.Profile, t.Parameters, t.ListParameters, null)
                { AppliedRuleIds = t.AppliedRuleIds, SessionRequirement = t.SessionRequirement, RequiresZeroRowsets = t.RequiresZeroRowsets });
            layouts.Add(new(0, profile.Name), CaptureLayout(t.Id, captures, t.Parameters));
        }
        var steps = planner.Steps;
        int bind = steps.Count;
        var preceding = steps.Select(s => s.Ordinal).ToImmutableArray();
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, preceding, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind,
            RuntimeValuePlanner.Describe(terminal, endpoint, model, token), terminal.Syntax.Span, preceding, bind, null, -1,
            [], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        const string result = "nonquery";
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, recipes, [.. captures.Select(c => new ReplayBinding(c.Ordinal, c.Ordinal, null, null))], [], [], [boundary], [.. preceding, bind], [], result);
        return new(site, captures, steps.ToImmutable(), planner.Groups, [], [boundary], [new([], 0, root, [.. captures.Select(c => c.Ordinal)], templates.ToImmutable())],
            "Args_" + site.SiteId, null, result, [], [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId);
    }

    internal static void Evaluate(SchemaCommand command, ScalarExpressionPlanner planner)
    {
        if (command.Assignment is { } assignment)
        {
            planner.CaptureAssignment(assignment, command.Table);
            return;
        }
        foreach (var part in command.Clause.Arguments)
        {
            if (part.Parameter!.Ordinal == 0) planner.SchemaBarrier(command.Table);
            else if (command.Comparison is { } comparison) planner.CaptureColumnComparison(comparison);
        }
    }

    internal static BoundaryLayout CaptureLayout(TemplateId templateId, ImmutableArray<CaptureSlot> captures, ImmutableArray<ParameterOccurrence> parameters)
    {
        if (captures.IsEmpty != parameters.IsEmpty)
            throw new InvalidOperationException("The mutation layout does not represent its proved values.");
        var occurrences = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
        foreach (var occurrence in parameters)
        {
            long slot = occurrence.Slot.Value;
            if (slot < 1 || slot > captures.Length || occurrence.ElementIndex != -1)
                throw new InvalidOperationException("The rendered command has no corresponding frozen operand.");
            var capture = captures[(int)slot - 1];
            if (occurrence.Type != capture.Descriptor)
                throw new InvalidOperationException("The rendered command operand differs from its captured type.");
            occurrences.Add(new(occurrence.Ordinal, capture.Ordinal, -1, TokenSourceKind.CaptureSlot, capture.Ordinal, capture.ResultOrdinal));
        }
        return new(templateId, [], occurrences.ToImmutable());
    }
}
