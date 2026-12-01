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
    internal static bool IsTerminal(IInvocationOperation call, string binding)
    {
        const string prefix = "M:Korda.Orm.Execution.MutationExecutionExtensions.";
        return call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Execution" &&
            (binding, call.TargetMethod.OriginalDefinition.GetDocumentationCommentId()) is
            ("execution.execute", prefix + "Execute(Korda.Orm.Mutation,Korda.Orm.Execution.OrmSession)") or
            ("execution.execute-async", prefix + "ExecuteAsync(Korda.Orm.Mutation,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)");
    }

    internal static SchemaCommand? Prove(IInvocationOperation terminal, KnownMethodMatcher matcher,
        ImmutableArray<CompiledSchemaModel> schemas, out string reason)
    {
        reason = "ORMPC003";
        var operand = terminal.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value;
        if (operand is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) operand = upcast.Operand;
        if (operand is not IInvocationOperation clause) return null;
        var (outer, error) = matcher.Match(clause.TargetMethod);
        if (error is not null) { reason = error; return null; }
        bool insert = outer!.OperationId == "insert.defaults";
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
        if (!insert)
        {
            if (clause.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value is not IInvocationOperation test) return null;
            var (predicate, predicateError) = matcher.Match(test.TargetMethod);
            if (predicateError is not null) { reason = predicateError; return null; }
            if (predicate!.OperationId is not ("atom.a04.true" or "atom.a04.false" or "atom.a04.unknown") || !test.Arguments.IsEmpty)
                return null;
            recipe = predicate.ReplayRecipeId;
            if (recipe != "Korda.Orm.Sql." + test.TargetMethod.Name) { reason = "ORMPC012"; return null; }
            condition = test;
        }
        return new(clause, target, table, relation.Table, condition, recipe, recipe is null ?
            [inner.ReplayRecipeId, outer.ReplayRecipeId] : [inner.ReplayRecipeId, recipe, outer.ReplayRecipeId]);
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        SchemaCommand command, ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        if (SchemaTableCompiler.Declare(command.Relation, null, out _) is not { } table) return null;
        Mutation mutation = command.PredicateRecipe switch
        {
            null => Sql.InsertInto(table).DefaultValues(),
            "Korda.Orm.Sql.True" => Sql.DeleteFrom(table).Where(Sql.True()),
            "Korda.Orm.Sql.False" => Sql.DeleteFrom(table).Where(Sql.False()),
            "Korda.Orm.Sql.Unknown" => Sql.DeleteFrom(table).Where(Sql.Unknown()),
            _ => throw new InvalidOperationException("Unknown mutation predicate.")
        };
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactProfile(terminal, model, token);
        var accepted = ProfileLowering.Render(profiles, known, p => SqlRenderer.Render(mutation, p), rejected, token);
        foreach (var (profile, t) in accepted)
        {
            templates.Add(profile.Name, new(t.Id, t.Sql, t.Profile, t.Parameters, t.ListParameters, null)
                { AppliedRuleIds = t.AppliedRuleIds, SessionRequirement = t.SessionRequirement, RequiresZeroRowsets = t.RequiresZeroRowsets });
            layouts.Add(new(0, profile.Name), new([], []));
        }
        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
        {
            bool target = argument.Parameter!.Ordinal == 0;
            IOperation source = target ? command.Table : argument.Value;
            steps.Add(new(steps.Count, target ? EvaluationStepKind.SchemaBarrier : EvaluationStepKind.TerminalArgument,
                source.Syntax.Span, steps.Count == 0 ? [] : [steps.Count - 1], source.Type));
        }
        int bind = steps.Count;
        var preceding = steps.Select(s => s.Ordinal).ToImmutableArray();
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, preceding, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind,
            RuntimeValuePlanner.Describe(terminal, endpoint, model, token), terminal.Syntax.Span, preceding, bind, null, -1,
            [], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        const string result = "nonquery";
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, command.Recipes, [], [], [], [boundary], [.. preceding, bind], [], result);
        return new(site, [], steps.ToImmutable(), [], [], [boundary], [new([], 0, mutation.Node, [], templates.ToImmutable())],
            "Args_" + site.SiteId, null, result, [], [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId) { SchemaCommand = command };
    }
}
