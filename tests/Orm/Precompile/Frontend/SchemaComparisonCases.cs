using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SchemaComparisonCases
{
    internal static void Verify<T>(CSharpCompilation basis, ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> inputs,
        ImmutableArray<ProfileCandidate> profiles, string carrier, SqlType<T> type, T sample)
    {
        string[] methods = ["Eq", "Ne", "Lt", "Le", "Gt", "Ge"];
        var queries = methods.Select(method => $$"""
            int {{method}}(DbConnection db, ProviderServices services, int limit, {{carrier}} key) =>
                DmlOperations.Where(predicate: FieldOperations.{{method}}(right: key, left: Tables.Archive.Id),
                    command: Sql.DeleteFrom(Tables.Archive.Table)).Execute(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            """);
        var program = "using System.Data.Common;using Korda.Orm;using Korda.Orm.Execution;using Example.Archive;class Commands {" +
            string.Join("\n", queries) + $$"""
            int Raw(OrmSession s, Field<{{carrier}}> external, {{carrier}} key) => Sql.DeleteFrom(Tables.Archive.Table).Where(external.Eq(key)).Execute(s);
            int Other(OrmSession s, Param<{{carrier}}> key) => Sql.DeleteFrom(Tables.Archive.Table).Where(Tables.Archive.Id.Eq(key)).Execute(s);
            }
            """;
        var text = SourceText.From(program, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("KeyedCommands.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var schemas = CompiledSchemaReader.Read(compilation, references, inputs, default);
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default, schemas: schemas);
        if (sites.Length != methods.Length + 2 || sites[^2].Diagnostic?.Code != "ORMPC003" || sites[^1].Plan != null)
            throw new Exception("A parameter-handle overload or unproved external column escaped its original route.");
        var baseTable = Table.Define(new SqlName(["Archive"]));
        var field = baseTable.Column("Id", type);
        var table = baseTable.WithColumns(field);
        Condition[] conditions = [field.Eq(sample), field.Ne(sample), field.Lt(sample), field.Le(sample), field.Gt(sample), field.Ge(sample)];
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < methods.Length; i++)
        {
            var plan = sites[i].Plan ?? throw new Exception(sites[i].Diagnostic?.Message);
            if (plan.Captures is not [{ Ordinal: 0, ParameterOrdinal: 1 }] ||
                plan.EvaluationGroups is not [{ Inputs: [{ ParameterOrdinal: 1 }, { ParameterOrdinal: 0 }] }] ||
                !plan.EvaluationSteps.Take(4).Select(s => (s.Kind, text.ToString(s.SourceSpan))).SequenceEqual(new[] {
                    (EvaluationStepKind.Value, "key"), (EvaluationStepKind.SchemaBarrier, "Tables.Archive.Id"),
                    (EvaluationStepKind.Capture, $"FieldOperations.{methods[i]}(right: key, left: Tables.Archive.Id)"),
                    (EvaluationStepKind.SchemaBarrier, "Tables.Archive.Table") }))
                throw new Exception("Comparison captured an operand before both arguments or reordered the two schema getters.");
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(Sql.DeleteFrom(table).Where(conditions[i]), profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                var occurrence = actual.Parameters.Single();
                var reference = expected.Parameters.Single();
                if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql || occurrence.Ordinal != reference.Ordinal ||
                    occurrence.Type != reference.Type || occurrence.Name != reference.Name || occurrence.Constraint != reference.Constraint ||
                    plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap is not
                        [{ SourceKind: TokenSourceKind.CaptureSlot, SourceId: 0, ResultTokenOrdinal: 0 }])
                    throw new Exception("The nonquery template or its frozen logical value differs from the runtime comparison.");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            replacements.Add(replacement);
        }
        RewriteVerifier.Apply(compilation, replacements);
    }
}
