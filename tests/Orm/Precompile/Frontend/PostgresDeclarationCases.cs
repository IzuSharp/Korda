using System.Collections.Immutable;
using System.Net;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class PostgresDeclarationCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var closed = new[] { ("Cidr", "System.Net.IPNetwork"), ("Inet", "SqlInet"),
            ("Int4Range", "SqlRange<int>"), ("Int8Range", "SqlRange<long>"), ("Citext", "string"),
            ("Hstore", "System.Collections.Immutable.ImmutableDictionary<string,string?>"), ("Ltree", "string") };
        var source = "#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class App {" + string.Join("\n",
            closed.Select(c => $$"""
                {{c.Item2}} Capture{{c.Item1}}(System.Func<{{c.Item2}}> read, OrmSession session) =>
                    Sql.Select(AdvancedTypeCatalog.{{c.Item1}}.Value(value: read())).Single(session);
                {{c.Item2}} Reference{{c.Item1}}({{c.Item2}} value, OrmSession session)
                {
                    var p = Sql.Param("p", AdvancedTypeCatalog.{{c.Item1}}.Type);
                    return SqlRenderer.Render(Sql.Select(AdvancedTypeCatalog.{{c.Item1}}.Value(p)), PostgreSqlProfile.Create()).Bind(ParameterValues.Empty.With(p, value)).Single(session);
                }
                """)) + """
                SqlInet Opaque(PostgresTypeDeclaration<SqlInet> declaration, SqlInet value, OrmSession session) =>
                    Sql.Select(declaration.Value(value)).Single(session);
                SqlInet Other(SqlInet value, OrmSession session) => Sql.Select(Sql.Value(value)).Single(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("PostgresDeclarations.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidOperationException(string.Join("\n", errors));
        var selected = profiles.Select(profile => profile with { Opportunistic = true }).ToImmutableArray();
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, selected, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 16 || sites.Skip(14).Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC012"))
            throw new InvalidOperationException("Unproved declarations or primitive value factories must retain their runtime route.");
        var edits = new List<SiteReplacement>();
        Compare(0, AdvancedTypeCatalog.Cidr, IPNetwork.Parse("192.0.2.0/24"));
        Compare(2, AdvancedTypeCatalog.Inet, new SqlInet(IPAddress.Parse("192.0.2.42"), 24));
        Compare(4, AdvancedTypeCatalog.Int4Range, SqlRange<int>.Empty);
        Compare(6, AdvancedTypeCatalog.Int8Range, SqlRange<long>.Empty);
        Compare(8, AdvancedTypeCatalog.Citext, "FoO");
        Compare(10, AdvancedTypeCatalog.Hstore, ImmutableDictionary<string, string?>.Empty.Add("name", null));
        Compare(12, AdvancedTypeCatalog.Ltree, "root.child");
        RewriteVerifier.Apply(compilation, edits);

        void Compare<T>(int index, PostgresTypeDeclaration<T> declaration, T sample)
        {
            var handle = Sql.Param("p", declaration.Type);
            var controls = new[] { declaration.Value(sample), declaration.Value(handle) };
            foreach (var (site, field) in sites.Skip(index).Take(2).Zip(controls))
            {
                var expected = SqlRenderer.Render(Sql.Select(field), PostgreSqlProfile.Create());
                var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
                var variant = plan.Variants.Single();
                var actual = variant.Templates.Single().Value;
                var occurrence = expected.Parameters.Single();
                if (actual.Profile.Family != DatabaseFamily.PostgreSql || actual.Sql != expected.Sql || actual.TemplateId != expected.Id ||
                    actual.Parameters.Single() with { Slot = occurrence.Slot } != occurrence || !actual.ListParameters.IsEmpty ||
                    actual.Result is null || !actual.Result.Columns.SequenceEqual(expected.Result.Columns) ||
                    !actual.Result.Members.SequenceEqual(expected.Result.Members) ||
                    actual.Result.Columns.Single().ConversionId != declaration.CodecId ||
                    occurrence.Type != declaration.Type.Descriptor || actual.Result.Columns.Single().Type != declaration.Type.Descriptor ||
                    !site.RejectedProfiles.Select(p => p.Candidate.Profile.Family).Order().SequenceEqual(
                        new[] { DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb }.Order()))
                    throw new InvalidOperationException($"The compiled {declaration.CodecId} value changed its ordinary SQL, template identity, parameter layout or result shape.");
                FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Result, expected.Parameters, expected.ListParameters);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason))
                    throw new InvalidOperationException("The closed PostgreSQL value could not be emitted: " + reason);
                edits.Add(edit);
            }
            var captured = sites[index].Plan!;
            var group = captured.EvaluationGroups.Single();
            if (group.Inputs is not [{ Kind: EvaluationInputKind.Barrier } receiver, { Kind: EvaluationInputKind.RawValue } value] ||
                receiver.EvaluationStepOrdinal >= value.EvaluationStepOrdinal || group.PostInputStepOrdinals.Single() <= value.EvaluationStepOrdinal ||
                captured.Captures.Single().Descriptor != declaration.Type.Descriptor)
                throw new InvalidOperationException("The declaration getter and value must precede exactly one capture.");
            var explicitPlan = sites[index + 1].Plan!;
            if (!explicitPlan.Captures.IsEmpty || explicitPlan.ExplicitInputs.Single().Descriptor != declaration.Type.Descriptor)
                throw new InvalidOperationException("The named PostgreSQL parameter must retain its bind boundary.");
        }
    }
}
