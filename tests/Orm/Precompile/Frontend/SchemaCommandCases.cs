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

internal static class SchemaCommandCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> inputs,
        ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System.Data.Common; using System.Threading;
            using System.Threading.Tasks;
            using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
            class Commands {
                int Insert(DbConnection db, ProviderServices services, int limit) => Sql.InsertInto(Tables.Archive.Table).DefaultValues().Execute(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
                Task<int> InsertAsync(DbConnection db, ProviderServices services, int limit, CancellationToken t) => MutationExecutionExtensions.ExecuteAsync(cancellationToken:t, session:OrmSession.Borrow(db, SqliteProfile.Create(limit), services),
                    mutation:DmlOperations.DefaultValues(command:Sql.InsertInto(target:Tables.Archive.Table)));
                int Remove(DbConnection db, ProviderServices services, int limit) => (Sql.DeleteFrom(Tables.Archive.Table)!).Where(Sql.True()).Execute(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
                Task<int> NoMatch(DbConnection db, ProviderServices services, int limit, CancellationToken t) => DmlOperations.Where(predicate: Sql.False(), command: Sql.DeleteFrom(Tables.Archive.Table)).ExecuteAsync(OrmSession.Borrow(db, SqliteProfile.Create(limit), services),t);
                int Unknown(DbConnection db, ProviderServices services, int limit) => Sql.DeleteFrom(Tables.Archive.Table).Where(Sql.Unknown()).Execute(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
                int DynamicTable(OrmSession s, Table source) => Sql.DeleteFrom(source).Where(Sql.True()).Execute(s);
                int DynamicPredicate(OrmSession s, Condition clause) => Sql.DeleteFrom(Tables.Archive.Table).Where(clause).Execute(s);
                int Other(OrmSession s, BoundMutation command) => command.Execute(s);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Commands.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var schemas = CompiledSchemaReader.Read(compilation, references, inputs, default);
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default, schemas: schemas);
        if (sites.Length != 8 || sites[5].Diagnostic?.Code != "ORMPC003" || sites[6].Diagnostic?.Code != "ORMPC003" ||
            sites[7].Diagnostic?.Code != "ORMPC002")
            throw new Exception("An unowned table, condition or mutation terminal overload was accepted.");
        var baseTable = Table.Define(new SqlName(["Archive"]));
        var table = baseTable.WithColumns(baseTable.Column("Id", SqlTypes.Int64));
        var insert = Sql.InsertInto(table).DefaultValues();
        Mutation[] expected = [insert, insert, Sql.DeleteFrom(table).Where(Sql.True()), Sql.DeleteFrom(table).Where(Sql.False()),
            Sql.DeleteFrom(table).Where(Sql.Unknown())];
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < expected.Length; i++)
        {
            var plan = sites[i].Plan ?? throw new Exception(sites[i].Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var rendered = SqlRenderer.Render(expected[i], profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                if (actual.Sql != rendered.Sql || actual.TemplateId != rendered.Id || actual.Result is not null ||
                    actual.SessionRequirement != rendered.SessionRequirement || actual.RequiresZeroRowsets != rendered.RequiresZeroRowsets ||
                    !actual.AppliedRuleIds.SequenceEqual(rendered.AppliedRuleIds))
                    throw new Exception($"The {profile.Name} nonquery differs from the runtime renderer.");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason))
                throw new Exception(reason);
            replacements.Add(replacement);
        }
        var barrier = sites[1].Plan!.EvaluationSteps.Single(s => s.Kind == EvaluationStepKind.SchemaBarrier);
        if (barrier.Ordinal != 2 || text.ToString(barrier.SourceSpan) != "Tables.Archive.Table")
            throw new Exception("Named session/token evaluations crossed the schema barrier.");
        RewriteVerifier.Apply(compilation, replacements);
    }
}
