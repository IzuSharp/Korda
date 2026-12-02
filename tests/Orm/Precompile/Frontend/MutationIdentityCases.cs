using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class MutationIdentityCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string tables = """var t=Table.Define(Sql.Name("identity_rows"),[new TableKeyDefinition(["id"],true,true)]); var src=Table.Define(Sql.Name("identity_source"));""";
        const string id = """t.Column("id",SqlTypes.Int32)""";
        const string val = """t.Column("v",SqlTypes.Int32)""";
        const string insert = "Sql.InsertInto(t,new IField[]{" + id + "," + val + "}).Values(new IField[]{Sql.Literal(41),Sql.Literal(9)})";
        const string update = "Sql.Update(t).Set(" + val + ",Sql.Literal(15)).AllRows()";
        const string merge = "Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget()";
        const string tail = ".ThenInsert(new IField[]{" + id + "," + val + "}).Values(new IField[]{Sql.Literal(27),Sql.Literal(5)})";
        var expressions = new[]
        {
            insert + ".Returning(t.Identity(" + id + ")).Single(s)",
            update + ".Returning(identity).Single(s)",
            "((Mutation)" + insert + ").Returning(t.Identity(" + id + ")).Single(s)",
            merge + ".OverridingSystemValue(" + id + ")" + tail + ".Execute(s)",
            merge + ".OverridingUserValue(" + id + ")" + tail + ".Execute(s)",
            "Sql.MergeInto(t).Columns(" + id + ").Key(" + id + ").Select(Sql.Select(Sql.Literal(31))).Execute(s)",
            insert + ".Returning(src.Identity(src.Column(\"id\",SqlTypes.Int32))).Single(s)",
            merge + ".OverridingSystemValue(" + id + ").OverridingUserValue(" + id + ")" + tail + ".Execute(s)",
        };
        var methods = expressions.Select((expr, i) => $"int Site{i}(OrmSession s) {{{tables} " +
            (i == 1 ? "var identity=t.Identity(" + id + ");" : "") + "return " + expr + ";}");
        var source = "using Korda.Orm; using Korda.Orm.Execution; class IdentityCases {" + string.Join("\n", methods) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("IdentityCases.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 8 || sites.Skip(5).Any(s => s.Diagnostic?.Code != "ORMPC008"))
            throw new InvalidDataException("Foreign or repeated identity declarations escaped validation: " + string.Join(", ", sites.Select(s => s.Diagnostic?.Code)));
        var target = Table.Define(Sql.Name("identity_rows"), [new TableKeyDefinition(["id"], true, true)]);
        var field = target.Column("id", SqlTypes.Int32);
        var value = target.Column("v", SqlTypes.Int32);
        var key = target.Identity(field);
        var add = Sql.InsertInto(target, new IField[] { field, value }).Values(new IField[] { Sql.Literal(41), Sql.Literal(9) });
        var modify = Sql.Update(target).Set(value, Sql.Literal(15)).AllRows();
        var branch = Sql.MergeInto(target).Using(Table.Define(Sql.Name("identity_source"))).On(Sql.False()).WhenNotMatchedByTarget();
        Mutation Finish(MergeNewRow row) => row.ThenInsert(new IField[] { field, value }).Values(new IField[] { Sql.Literal(27), Sql.Literal(5) });
        IStatementPart[] ordinary = [add.Returning(key), modify.Returning(key), ((Mutation)add).Returning(key),
            Finish(branch.OverridingSystemValue(field)), Finish(branch.OverridingUserValue(field))];
        var edits = new List<SiteReplacement>();
        foreach (var (site, part) in sites.Zip(ordinary))
        {
            var plan = site.Plan ?? throw new InvalidDataException(site.Site.Root.Syntax + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                try
                {
                    (TemplateId id, string sql) result;
                    if (part is ReturningMutation<int> row)
                    {
                        var rendered = SqlRenderer.Render(row, profile.Profile);
                        result = (rendered.Id, rendered.Sql);
                    }
                    else
                    {
                        var rendered = SqlRenderer.Render((Mutation)part, profile.Profile);
                        result = (rendered.Id, rendered.Sql);
                    }
                    var actual = plan.Variants.Single().Templates[profile.Name];
                    if (result != (actual.TemplateId, actual.Sql)) throw new InvalidDataException("Changed identity SQL on " + profile.Name);
                }
                catch (KordaOrmException e) when (e.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                {
                    if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == e.Operation))
                        throw new InvalidDataException("Lost identity refusal " + e.Operation);
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
