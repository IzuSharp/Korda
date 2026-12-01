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
            from.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation select ||
            select.Arguments is not [{ Value: IPropertyReferenceOperation { Instance: IPropertyReferenceOperation fieldRoot } field }] ||
            fieldRoot.Instance is not null || !fieldRoot.Property.IsStatic)
            return null;
        var source = from.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value;
        if (source is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) source = upcast.Operand;
        if (source is not IPropertyReferenceOperation { Instance: IPropertyReferenceOperation tableRoot, Property.Name: "Table" } table ||
            tableRoot.Instance is not null || !SymbolEqualityComparer.Default.Equals(fieldRoot.Property, tableRoot.Property))
            return null;
        var (projection, error) = matcher.Match(select.TargetMethod);
        if (error is not null) { reason = error; return null; }
        if (projection!.OperationId != "select.projection" || select.TargetMethod.OriginalDefinition.GetDocumentationCommentId() !=
            "M:Korda.Orm.Sql.Select``1(Korda.Orm.Field{``0})") return null;
        if (projection.ReplayRecipeId != "Korda.Orm.Sql.Select" || binding.ReplayRecipeId != "Korda.Orm.QueryOperations.From")
        {
            reason = "ORMPC012";
            return null;
        }
        if (SchemaTableCompiler.Resolve(table, schemas) is { } resolved && resolved.Model.Members.TryGetValue(field.Property, out var columnId))
        {
            var column = resolved.Table.Columns.SingleOrDefault(c => c.Column.Id == columnId);
            if (column is not null) return new(from, binding, select, projection, field, table, resolved.Table, column);
        }
        return null;
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, SchemaProjection schema, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        if (schema.Column.Column.Nullable) return null;
        var table = SchemaTableCompiler.Declare(schema.Relation, schema.Column, out var selected);
        if (table is null) return null;
        return selected switch
        {
            Field<int> field when result.RowType.SpecialType == SpecialType.System_Int32 => Build(field),
            Field<long> field when result.RowType.SpecialType == SpecialType.System_Int64 => Build(field),
            Field<bool> field when result.RowType.SpecialType == SpecialType.System_Boolean => Build(field),
            Field<double> field when result.RowType.SpecialType == SpecialType.System_Double => Build(field),
            Field<string> field when result.RowType.SpecialType == SpecialType.System_String => Build(field),
            Field<decimal> field when result.RowType.SpecialType == SpecialType.System_Decimal => Build(field),
            _ => null
        };

        CompiledSitePlan Build<T>(Field<T> field)
        {
            var query = Sql.Select(field).From(table);
            var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
            var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
            var known = SessionProfileFacts.ExactProfile(terminal, model, token);
            var accepted = ProfileLowering.Render(profiles, known, p => SqlRenderer.Render(query, p), rejected, token);
            foreach (var (profile, t) in accepted)
            {
                templates.Add(profile.Name, new(t.Id, t.Sql, t.Profile, t.Parameters, t.ListParameters, t.Result) { AppliedRuleIds = t.AppliedRuleIds });
                layouts.Add(new(0, profile.Name), new([], []));
            }
            var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
            void Add(EvaluationStepKind kind, IOperation value) => steps.Add(new(steps.Count, kind, value.Syntax.Span,
                steps.Count == 0 ? [] : [steps.Count - 1], value.Type));
            void Barriers()
            {
                foreach (var argument in schema.From.Arguments)
                    Add(EvaluationStepKind.SchemaBarrier, argument.Parameter!.Ordinal == 0 ? schema.Field : schema.Table);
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
            return new(site, [], steps.ToImmutable(), [], [], [boundary], [new([], 0, query.Node, [], templates.ToImmutable())],
                "Args_" + site.SiteId, query.Projection.Shape, row, [], [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId) { SchemaProjection = schema };
        }
    }

}
