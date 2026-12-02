using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class SchemaProjectionCompiler
{
    internal static SchemaProjection? Prove(IInvocationOperation from, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<CompiledSchemaModel> schemas, out string reason)
    {
        reason = "ORMPC003";
        if (schemas.IsDefaultOrEmpty || from.TargetMethod.OriginalDefinition.GetDocumentationCommentId() !=
            "M:Korda.Orm.QueryOperations.From``1(Korda.Orm.Query{``0},Korda.Orm.TableLike)" || from.Arguments.Length != 2 ||
            from.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation select)
            return null;
        var source = from.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value;
        if (source is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) source = upcast.Operand;
        if (source is not IPropertyReferenceOperation table || SchemaTableCompiler.Resolve(table, schemas) is not { } relation) return null;
        var (projection, error) = matcher.Match(select.TargetMethod);
        if (error is not null) { reason = error; return null; }
        if (projection!.OperationId is not ("select.projection" or "select.distinct-projection") || select.TargetMethod.Arity != select.Arguments.Length ||
            select.Arguments.Length is < 1 or > 22) return null;
        if (!SchemaProjection.KnownSelect(projection) || binding.ReplayRecipeId != "Korda.Orm.QueryOperations.From")
        {
            reason = "ORMPC012";
            return null;
        }
        var fields = SchemaTableCompiler.ResolveFields(select, 0, table, relation);
        return fields.IsEmpty ? null : new(from, binding, select, projection, fields, table, relation.Table);
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, SchemaProjection schema, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        if (SchemaTableCompiler.Project(schema.Relation, schema.Fields, schema.Select.TargetMethod.TypeArguments, model.Compilation) is not { } projection) return null;
        var select = SqlSemanticBuilder.SelectProjection(projection.Items);
        if (schema.Distinct) select = SqlSemanticBuilder.Distinct(select, new(SelectDistinctKind.Distinct, []));
        var query = SqlSemanticBuilder.From(select, projection.Table.Node);
        var part = new CompiledStatement(query, projection.Shape);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactProfile(terminal, model, token);
        var accepted = ProfileLowering.Render(profiles, known, p => SqlRenderer.Compile(part, p, null), rejected, token);
        foreach (var (profile, t) in accepted)
        {
            templates.Add(profile.Name, new(t.Id, t.Sql, profile.Profile, t.Parameters, t.Lists, t.Result) { AppliedRuleIds = t.AppliedRules });
            layouts.Add(new(0, profile.Name), new(t.Id, [], []));
        }
        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        void Add(EvaluationStepKind kind, IOperation value) => steps.Add(new(steps.Count, kind, value.Syntax.Span,
            steps.Count == 0 ? [] : [steps.Count - 1], value.Type));
        void Barriers()
        {
            foreach (var argument in schema.From.Arguments)
                if (argument.Parameter!.Ordinal == 0)
                {
                    foreach (var field in schema.Select.Arguments)
                        Add(EvaluationStepKind.SchemaBarrier, field.Value);
                }
                else Add(EvaluationStepKind.SchemaBarrier, schema.Table);
        }
        if (site.QueryLocal != null) Barriers();
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
            if (argument.Parameter!.Ordinal != 0) Add(EvaluationStepKind.TerminalArgument, argument.Value);
            else if (site.QueryLocal == null) Barriers();
        var inputs = steps.Select(s => s.Ordinal).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, inputs, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind,
            RuntimeValuePlanner.Describe(terminal, endpoint, model, token), terminal.Syntax.Span, inputs, bind, null, -1, [],
            layouts.ToImmutable(), 0, site.QueryLocal?.Span ?? site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        var row = ClrIdentityBuilder.FromSymbol(result.RowType, model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, [schema.SelectBinding.ReplayRecipeId!, schema.FromBinding.ReplayRecipeId!],
            [], [], [], [boundary], [.. inputs, bind], [], row);
        return new(site, [], steps.ToImmutable(), [], [], [boundary], [new([], 0, query, [], templates.ToImmutable())],
            "Args_" + site.SiteId, projection.Shape, row, [], [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId) { SchemaProjection = schema };
    }

}
