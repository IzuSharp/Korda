using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;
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
        foreach (var schema in schemas)
        {
            if (!schema.Members.TryGetValue(tableRoot.Property, out var relationId) ||
                !schema.Members.TryGetValue(table.Property, out var tableId) || relationId != tableId ||
                !schema.Members.TryGetValue(field.Property, out var columnId)) continue;
            var relation = schema.Tables[relationId];
            var column = relation.Columns.SingleOrDefault(c => c.Column.Id == columnId);
            if (column is not null) return new(from, binding, select, projection, field, table, relation, column);
        }
        return null;
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, SchemaProjection schema, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        if (schema.Column.Column.Nullable) return null;
        var relation = schema.Relation.Relation;
        var columns = relation.Columns.ToDictionary(c => c.Id);
        var keys = relation.Keys.OrderBy(k => k.Id.Value, StringComparer.Ordinal).Select(k => new TableKeyDefinition(
            [.. k.Columns.Select(id => columns[id].Name)], k.Kind == SchemaKeyKind.Primary, k.Columns.All(id => !columns[id].Nullable)));
        var name = new SqlName(relation.Name.Schema is { } qualifier ? [qualifier, relation.Name.Name] : [relation.Name.Name]);
        var table = Table.Define(name, [.. keys]);
        var declarations = new List<IField>();
        IField? selected = null;
        foreach (var column in schema.Relation.Columns)
        {
            var field = DeclareColumn(table, column);
            if (field is null) return null;
            declarations.Add(field);
            if (column == schema.Column) selected = field;
        }
        table = table.WithColumns([.. declarations]);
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

    private static IField? DeclareColumn(Table table, SchemaColumnPlan column)
    {
        // Only built-in, fully closed descriptors may be constructed in the host.
        // A custom descriptor member can run application code, even for a sibling column.
        if (column.SqlIdentity is not null || column.Codec is not null) return null;
        var member = column.Member.Replace("global::", "", StringComparison.Ordinal);
        return member switch
        {
            "Korda.Orm.SqlTypes.Int32" => Declare(SqlTypes.Int32, "int"),
            "Korda.Orm.SqlTypes.NullableInt32" => Declare(SqlTypes.NullableInt32, "int"),
            "Korda.Orm.SqlTypes.Int64" => Declare(SqlTypes.Int64, "long"),
            "Korda.Orm.SqlTypes.NullableInt64" => Declare(SqlTypes.NullableInt64, "long"),
            "Korda.Orm.SqlTypes.Boolean" => Declare(SqlTypes.Boolean, "bool"),
            "Korda.Orm.SqlTypes.NullableBoolean" => Declare(SqlTypes.NullableBoolean, "bool"),
            "Korda.Orm.SqlTypes.Float64" => Declare(SqlTypes.Float64, "double"),
            "Korda.Orm.SqlTypes.NullableFloat64" => Declare(SqlTypes.NullableFloat64, "double"),
            "Korda.Orm.SqlTypes.Text" => Declare(SqlTypes.Text, "string"),
            "Korda.Orm.SqlTypes.NullableText" => Declare(SqlTypes.NullableText, "string"),
            "Korda.Orm.SqlTypes.Decimal" => Declare(SqlTypes.Decimal, "decimal"),
            "Korda.Orm.SqlTypes.NullableDecimal" => Declare(SqlTypes.NullableDecimal, "decimal"),
            _ => null
        };

        IField? Declare<T>(SqlType<T> type, string keyword)
        {
            var clr = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            string suffix = column.Column.Nullable ? "?" : "";
            string carrier = column.Carrier.Replace("global::", "", StringComparison.Ordinal);
            if (carrier != clr.FullName + suffix && carrier != keyword + suffix) return null;
            var descriptor = type.Descriptor;
            var local = column.Column.Facets;
            var inherited = column.TypeFacets;
            var facets = descriptor.Id.Value switch
            {
                "text" => descriptor.Facets with { Length = local.Length ?? inherited.Length ?? descriptor.Facets.Length },
                "decimal" => descriptor.Facets with
                {
                    Precision = local.FractionalSeconds ?? local.Precision ?? inherited.FractionalSeconds ?? inherited.Precision ?? descriptor.Facets.Precision,
                    Scale = local.Scale ?? inherited.Scale ?? descriptor.Facets.Scale
                },
                _ => descriptor.Facets
            };
            return table.Column(column.Column.Name, SqlTypes.Define<T>(new SqlTypeDescriptor(descriptor.Id, typeof(T),
                column.Column.Nullable ? SqlNullability.Nullable : SqlNullability.NonNull, facets), type));
        }
    }

}
