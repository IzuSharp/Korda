using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed record FiniteDefinition(IInvocationOperation Select, ScalarExpressionPlan Field, bool PreservePath, int PathIncrement,
    FiniteFilter? Filter = null)
{
    internal int? CaptureOrdinal => Filter?.CaptureOrdinal ?? Field.CaptureOrdinal;
}
internal sealed record FiniteFilter(ScalarExpressionPlan Predicate, ScalarExpressionPlan Left, IArgumentOperation Input, int CaptureOrdinal);
internal sealed record FiniteQueryPlan(FiniteQueryRegion Region, ImmutableArray<FiniteDefinition> Definitions, ImmutableArray<int> SelectedDefinition);

internal static class FiniteQueryCompiler
{
    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, FiniteQueryRegion region, IInvocationOperation terminal,
        MethodBinding endpoint, ScalarTerminal result, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token, out ScalarProblem? problem)
    {
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        var definitions = ImmutableArray.CreateBuilder<FiniteDefinition>();
        var origins = new Dictionary<IOperation, int>();
        var selectors = new List<(int Step, int Multiplier, int Arity)>();
        int alternatives = 1;
        if (region.Initial is { } initial && Read(initial, false, 0, null) is { } initialError)
        { problem = initialError; return null; }
        foreach (var branch in region.Branches)
        {
            int step = planner.Steps.Count;
            bool previous = region.Initial is not null || selectors.Count != 0;
            planner.Steps.Add(new(step, EvaluationStepKind.Selector, branch.Selector.Syntax.Span, [], branch.Selector.Type));
            selectors.Add((step, alternatives, branch.Definitions.Length));
            foreach (var (arm, index) in branch.Definitions.Select((arm, index) => (arm, index)).OrderBy(item => item.arm?.Syntax.SpanStart))
                if (arm is not null && Read(arm, previous, alternatives * index, (step, index)) is { } error)
                { problem = error; return null; }
            alternatives *= branch.Definitions.Length;
        }
        foreach (var argument in terminal.Arguments)
            if (argument.ArgumentKind != ArgumentKind.DefaultValue && argument.Parameter?.Ordinal != 0) planner.TerminalArgument(argument);
        var captures = planner.Captures.ToImmutable();
        var compiler = new ScalarFieldCompiler(captures, planner.Int32Descriptor, planner.TextDescriptor);
        var builders = compiler.For(ScalarValueType.Find(result.RowType)!);
        var bodies = definitions.Select(definition =>
        {
            var query = compiler.Query(definition.Field, builders.Field);
            return (IStatementPart)(definition.Filter is { } filter ? query.Where(compiler.Predicate(filter.Predicate)) : query);
        }).ToArray();
        var templates = bodies.Select(_ => ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal)).ToArray();
        var known = SessionProfileFacts.ExactProfile(terminal, model, token);
        var accepted = ProfileLowering.Render(profiles, known, profile => bodies.Select(body => SqlRenderer.Compile(body, profile, null)).ToArray(), rejected, token);
        foreach (var (candidate, rendered) in accepted)
            for (int i = 0; i < rendered.Length; i++)
            {
                var template = rendered[i];
                templates[i].Add(candidate.Name, new(template.Id, template.Sql, candidate.Profile, template.Parameters, template.Lists, template.Result)
                    { AppliedRuleIds = template.AppliedRules });
            }
        var variants = ImmutableArray.CreateBuilder<VariantPlan>();
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var selected = ImmutableArray.CreateBuilder<int>();
        for (int path = 0; path < alternatives; path++)
        {
            int final = region.Initial is { } first ? origins[first] : -1;
            var steps = ImmutableArray.CreateBuilder<SelectorDecision>();
            for (int i = 0; i < selectors.Count; i++)
            {
                var (step, multiplier, arity) = selectors[i];
                int index = path / multiplier % arity;
                steps.Add(new(step, index));
                if (region.Branches[i].Definitions[index] is { } replacement) final = origins[replacement];
            }
            if (final < 0) throw new InvalidOperationException("A finite query path lacks a reaching definition.");
            selected.Add(final);
            int? slot = definitions[final].CaptureOrdinal;
            var subset = templates[final].ToImmutable();
            foreach (var (name, template) in subset)
            {
                var occurrences = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
                foreach (var occurrence in template.Parameters)
                {
                    if (slot is not int origin || occurrence.Slot.Value != origin + 1L || occurrence.Type != captures[origin].Descriptor || occurrence.ElementIndex != -1)
                        throw new InvalidOperationException("A finite query template lost its source capture.");
                    occurrences.Add(new(occurrence.Ordinal, origin, -1, TokenSourceKind.CaptureSlot, origin, captures[origin].ResultOrdinal));
                }
                layouts.Add(new(path, name), new(template.TemplateId, [], occurrences.ToImmutable()));
            }
            variants.Add(new(steps.ToImmutable(),path,bodies[final].StatementNode,slot is int id ? [id] : [],subset));
        }
        var evaluated = Enumerable.Range(0, planner.Steps.Count).ToImmutableArray();
        int bind = planner.Steps.Count;
        planner.Steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, evaluated, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind, RuntimeValuePlanner.Describe(terminal, endpoint, model, token),
            terminal.Syntax.Span, evaluated, bind, null, -1, [], layouts.ToImmutable(), 0, region.Local.Span, site.SiteId, OwnershipProof.SingleUseRegion,false);
        string row = ClrIdentityBuilder.FromSymbol(result.RowType, model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, [.. definitions.SelectMany(d => d.Field.ReplayRecipes().Append("Korda.Orm.Sql.Select").Concat(
                d.Filter is { } filter ? filter.Predicate.ReplayRecipes().Append("Korda.Orm.QueryOperations.Where") : []))],
            [.. captures.Select(c => new ReplayBinding(c.Ordinal,c.Ordinal,null,null))], [], [], [boundary], [.. evaluated,bind], [], row);
        problem = null;
        return new(site,captures,planner.Steps.ToImmutable(),planner.Groups,[],[boundary],variants.ToImmutable(),"Args_" + site.SiteId,bodies[0].DeclaredResult,
            row,[],[.. accepted.Select(item => item.Candidate)],replay,"Entry_" + site.SiteId)
        { FiniteQuery = new(region, definitions.ToImmutable(), selected.ToImmutable()) };

        static bool NamedInt(ScalarExpressionPlan value) => value.Binding.OperationId switch
        {
            "atom.a02.zero" or "atom.a02.one" or "atom.a02.two" => value.Invocation.Arguments.IsEmpty,
            "atom.a02.literal" => value.Invocation.Arguments is [{ Value.ConstantValue: { HasValue: true, Value: int } }],
            _ => false
        };

        ScalarProblem? Read(IInvocationOperation select, bool previous, int increment, (int Step, int Arm)? choice)
        {
            if (matcher.Match(select.TargetMethod).Binding?.DocumentationId ==
                "M:Korda.Orm.QueryOperations.Where``1(Korda.Orm.Query{``0},Korda.Orm.Condition)")
            {
                if (region.Branches.Length != 1 || region.Initial is not { } seed ||
                    !origins.TryGetValue(seed, out var first) || definitions[first].CaptureOrdinal is not null ||
                    select.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is not ILocalReferenceOperation local ||
                    !SymbolEqualityComparer.Default.Equals(local.Local, region.Local.Local) ||
                    select.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 1)?.Value is not IInvocationOperation condition ||
                    matcher.Match(condition.TargetMethod).Binding?.DocumentationId is not
                        ("M:Korda.Orm.FieldOperations.Eq``1(Korda.Orm.Field{``0},Korda.Orm.Field{``0})" or
                         "M:Korda.Orm.FieldOperations.Eq``1(Korda.Orm.Field{``0},``0)") ||
                    choice is not { } arm)
                    return new(select, "ORMPC004", "The filtered branch needs a constant scalar seed and a known equality.");
                int before = planner.Captures.Count;
                var predicate = planner.Build(condition);
                if (predicate is null) return planner.Problem;
                if (planner.Captures.Count != before + 1 || predicate.Operands.IsEmpty || !NamedInt(predicate.Operands[0]) ||
                    planner.Captures[before].Descriptor != SqlTypes.Int32.Descriptor)
                    return new(condition, "ORMPC004", "The optional filter requires one Int32 value and a closed left operand.");
                IInvocationOperation captureCall;
                if (predicate.RawOperands is [{ ParameterOrdinal: 1, CaptureOrdinal: var raw }] && raw == before) captureCall = condition;
                else if (predicate.Operands is [_, { Binding.OperationId: "atom.a02.value", CaptureOrdinal: var captured } value] && captured == before)
                    captureCall = value.Invocation;
                else return new(condition, "ORMPC004", "The optional filter requires an original scalar snapshot.");
                var slot = planner.Captures[before];
                var input = captureCall.Arguments.Single(a => a.Parameter?.Ordinal == slot.ParameterOrdinal);
                if (!ReferenceEquals(input.Value, slot.Expression)) return new(condition, "ORMPC004", "The filter argument has no exact capture origin.");
                planner.Captures[before] = slot with { CaptureGuard = $"selector[{arm.Step}]={arm.Arm}" };
                origins.Add(select, definitions.Count);
                definitions.Add(new(select, definitions[first].Field, previous, increment, new(predicate, predicate.Operands[0], input, before)));
                return null;
            }
            if (matcher.Match(select.TargetMethod).Binding is not { DocumentationId: "M:Korda.Orm.Sql.Select``1(Korda.Orm.Field{``0})", OperationId: "select.projection" } ||
                select.Arguments is not [{ Value: IInvocationOperation field }] || matcher.Match(field.TargetMethod).Binding is not { } binding ||
                binding.OperationId is not ("atom.a02.value" or "atom.a02.zero" or "atom.a02.one" or "atom.a02.two" or "atom.a02.literal"))
                return new(select,"ORMPC004","This finite branch requires a scalar projection with a known value or literal.");
            var expression = planner.Build(field);
            if (expression is null) return planner.Problem;
            if (expression.CaptureOrdinal is { } id)
            {
                var slot = planner.Captures[id];
                if (binding.EvaluationRecipeId != "capture.after-inputs" || expression.Declaration is not null || slot.Descriptor != SqlTypes.Int32.Descriptor)
                    return new(field,"ORMPC004","This branch has no proved Int32 snapshot.");
                if (choice is { } selectedArm) planner.Captures[id] = slot with { CaptureGuard = $"selector[{selectedArm.Step}]={selectedArm.Arm}" };
            }
            else if (binding.OperationId == "atom.a02.literal" ? field.Arguments.Length != 1 || field.Arguments[0].Value.ConstantValue is not { HasValue: true, Value: int } :
                binding.OperationId == "atom.a02.value" || !field.Arguments.IsEmpty)
                return new(field,"ORMPC004","The finite scalar literal must have its original Int32 value.");
            origins.Add(select, definitions.Count);
            definitions.Add(new(select,expression,previous,increment));
            return null;
        }
    }
}
