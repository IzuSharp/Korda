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

internal static class SchemaReturningCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> inputs,
        ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System.Data.Common; using System.Threading; using System.Threading.Tasks;
            using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
            class Commands {
                long Insert(DbConnection db, ProviderServices services, int limit) => Sql.InsertInto(Tables.Archive.Table).DefaultValues().ReturningResult(Tables.Archive.Id).Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
                Task<long> Delete(DbConnection db, ProviderServices services, int limit, CancellationToken t) => QueryExecutionExtensions.FirstAsync(cancellationToken: t, session:OrmSession.Borrow(db, SqliteProfile.Create(limit), services),
                    mutation: DmlOperations.ReturningResult(f1:Tables.Archive.Id, command:(Mutation)Sql.DeleteFrom(Tables.Archive.Table).Where(Sql.True())));
                long Opaque(Mutation m, OrmSession s) => m.ReturningResult(Tables.Archive.Id).First(s);
                Mutation External() => throw new System.Exception();
                long Factory(OrmSession s) => External().ReturningResult(Tables.Archive.Id).First(s);
                long Other(Field<long> f, OrmSession s) => Sql.InsertInto(Tables.Archive.Table).DefaultValues().ReturningResult(f).First(s);
            }
            """;
        string[] terminals = ["First", "FirstOrDefault", "Single", "SingleOrDefault",
            "FirstAsync", "FirstOrDefaultAsync", "SingleAsync", "SingleOrDefaultAsync"];
        var cardinalities = terminals.Select(name => (name.EndsWith("Async", StringComparison.Ordinal) ? "Task<long>" : "long") +
            $" M{name}(DbConnection db, ProviderServices services, int limit) => Sql.InsertInto(Tables.Archive.Table).DefaultValues()" +
            $".ReturningResult(Tables.Archive.Id).{name}(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));");
        var text = SourceText.From(code + "\nclass EndpointCases {" + string.Join("\n", cardinalities) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Returning.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var schemas = CompiledSchemaReader.Read(compilation, references, inputs, default);
        var alternatives = profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var sites = Analyze(alternatives);
        if (sites.Length != 5 + terminals.Length || sites.Skip(2).Take(3).Any(s => s.Diagnostic?.Code != "ORMPC003"))
            throw new Exception("A caller-owned mutation or returning field was accepted: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        var declaration = Table.Define(new SqlName(["Archive"]));
        var id = declaration.Column("Id", SqlTypes.Int64);
        var table = declaration.WithColumns(id);
        ReturningMutation<long>[] expected = [Sql.InsertInto(table).DefaultValues().ReturningResult(id),
            Sql.DeleteFrom(table).Where(Sql.True()).ReturningResult(id)];
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < 2; i++)
        {
            var plan = sites[i].Plan ?? throw new Exception(sites[i].Diagnostic?.Message);
            string operation = i == 0 ? "returning.insert.fixed" : "returning.delete.fixed";
            if (plan.SchemaReturning?.Selected is not { } selected || selected.OperationId != operation || selected.AvailabilityId != operation)
                throw new Exception("The compiler failed to select the exact mutation identity.");
            foreach (var candidate in profiles)
            {
                if (candidate.Profile.Family == DatabaseFamily.MySql)
                {
                    if (!sites[i].RejectedProfiles.Any(p => p.Candidate.Name == candidate.Name && p.Reason == operation + ".unsupported"))
                        throw new Exception("Missing rejected RETURNING capability " + candidate.Name);
                    continue;
                }
                var reference = SqlRenderer.Render(expected[i], candidate.Profile);
                var actual = plan.Variants.Single().Templates[candidate.Name];
                if (actual.TemplateId != reference.Id || actual.Sql != reference.Sql ||
                    !actual.Result!.Columns.SequenceEqual(reference.Result.Columns) || !actual.AppliedRuleIds.SequenceEqual(reference.AppliedRuleIds))
                    throw new Exception("The projected column, SQL or identity differs on " + candidate.Name);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            replacements.Add(replacement);
        }
        var mysql = profiles.Single(p => p.Profile.Family == DatabaseFamily.MySql);
        if (Analyze([mysql with { Opportunistic = false }])[0].Diagnostic?.Code != "ORMPC009")
            throw new Exception("Required MySQL RETURNING must reject its unsupported operation.");
        var missing = Analyze(alternatives, catalog.Bindings.Where(b => b.ReceiverOperations.IsEmpty));
        if (missing[0].Diagnostic?.Code != "ORMPC002") throw new Exception("Missing the exact method row must remain a coverage miss.");
        foreach (var (name, item) in terminals.Zip(sites.Skip(5)))
        {
            if (item.Plan is not { } plan || !plan.Site.TerminalSymbolId.Contains("." + name + "``1(Korda.Orm.ReturningMutation", StringComparison.Ordinal) ||
                !CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out _))
                throw new Exception("The exact returning-row endpoint failed to bind and emit for " + name);
            replacements.Add(replacement);
        }
        RewriteVerifier.Apply(compilation, replacements);

        ImmutableArray<FrontendSite> Analyze(ImmutableArray<ProfileCandidate> candidates, IEnumerable<MethodBinding>? bindings = null) =>
            FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
                candidates, bindings ?? catalog.Bindings, catalog.Matches, default, schemas: schemas);
    }
}
