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
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class PostgresFactoryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App
            {
                string Text(Func<Func<string,string>> snapshot, Func<string> read, OrmSession s) =>
                    Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext, Sql.Name("public","citext"),
                        "postgresql.public.citext.v1", snapshot()).Value(read())).Single(s);
                string Path(Func<Func<string,string>> snapshot, Func<string> read, OrmSession s) =>
                    Sql.Select(Sql.PostgresType<string>(snapshot: snapshot(), codecId: "postgresql.public.ltree.v1",
                        name: Sql.Name("public","ltree"), family: PostgresTypeFamily.Ltree).Value(read())).Single(s);
                SqlRange<int> Range(Func<Func<SqlRange<int>,SqlRange<int>>> snapshot, Func<SqlRange<int>> read, OrmSession s) =>
                    Sql.Select(Sql.PostgresRange<SqlRange<int>,int>(Sql.Name("pg_catalog","int4range"),
                        SqlTypes.Int32, "pg.int4range", snapshot()).Value(read())).Single(s);
                int Contains(Func<Func<SqlRange<long>,SqlRange<long>>> snapshot, Func<long> read, SqlRange<long> range, OrmSession s) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(value: Sql.Value(read()), range: AdvancedTypeCatalog.Int8Range.Value(range),
                        declaration: Sql.PostgresRange<SqlRange<long>,long>(Sql.Name("pg_catalog","int8range"), SqlTypes.Int64,
                        "pg.int8range", snapshot()))).FirstOrDefault(s);
                string Reference(Func<Func<string,string>> snapshot, Func<string> read, OrmSession s)
                {
                    var p = Sql.Param("p", Sql.PostgresType<string>(PostgresTypeFamily.Citext,
                        Sql.Name("public","citext"), "postgresql.public.citext.v1", snapshot()).Type);
                    return SqlRenderer.Render(Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext,
                        Sql.Name("public","citext"), "postgresql.public.citext.v1", snapshot()).Value(p)),
                        PostgreSqlProfile.Create()).Bind(ParameterValues.Empty.With(p, read())).Single(s);
                }
                long DomainInvoice(long value, OrmSession s) =>
                    Sql.Select(Sql.Domain(Sql.Name("public","Invoice.Id"), SqlTypes.Int64).AsDomainDataType("domain.base").Value(value)).Single(s);
                long DomainCustomer(Func<Func<long,long>> snapshot, long value, OrmSession s) =>
                    Sql.Select(Sql.PostgresType<long>(PostgresTypeFamily.Domain, Sql.Name("public","Customer.Id"), "domain.base", snapshot()).Value(value)).Single(s);
                int DomainCount(int value, OrmSession s)
                {
                    var p = Sql.Param("n", Sql.Domain(Sql.Name("app","Count"),SqlTypes.Int32).AsDomainDataType("domain.base").Type);
                    return SqlRenderer.Render(Sql.Select(Sql.Domain(Sql.Name("app","Count"),SqlTypes.Int32).AsDomainDataType("domain.base").Value(p)),
                        PostgreSqlProfile.Create()).Bind(ParameterValues.Empty.With(p,value)).Single(s);
                }
                string Custom(string codec, OrmSession s) => Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext,
                    Sql.Name("public","citext"), codec, x => x).Value("a")).Single(s);
                string Schema(OrmSession s) => Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext,
                    Sql.Name("app","citext"), "postgresql.public.citext.v1", x => x).Value("a")).Single(s);
                string Family(OrmSession s) => Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Ltree,
                    Sql.Name("public","citext"), "postgresql.public.citext.v1", x => x).Value("a")).Single(s);
                string Facet(OrmSession s) => Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext,
                    Sql.Name("public","citext"), "postgresql.public.citext.v1", x => x, facets: new(Length: 4)).Value("a")).Single(s);
                SqlRange<int> Element(SqlRange<int> r, OrmSession s) => Sql.Select(Sql.PostgresRange<SqlRange<int>,long>(
                    Sql.Name("pg_catalog","int4range"), SqlTypes.Int64, "pg.int4range", x => x).Value(r)).Single(s);
                long DomainCodec(long value, OrmSession s) => Sql.Select(Sql.Domain(Sql.Name("public","Invoice.Id"),
                    SqlTypes.Int64).AsDomainDataType("other.domain").Value(value)).Single(s);
                long DomainVariable(string name, long value, OrmSession s) => Sql.Select(Sql.Domain(Sql.Name("public",name),
                    SqlTypes.Int64).AsDomainDataType("domain.base").Value(value)).Single(s);
                long OtherDomain(long value, OrmSession s)
                {
                    var p = Sql.Param("p", Sql.Domain(Sql.Name("public","Invoice.Id"), SqlTypes.Int64).AsDomainDataType("domain.base").Type);
                    return SqlRenderer.Render(Sql.Select(Sql.Domain(Sql.Name("public","Customer.Id"),SqlTypes.Int64).AsDomainDataType("domain.base").Value(p)),
                        PostgreSqlProfile.Create()).Bind(ParameterValues.Empty.With(p,value)).Single(s);
                }
                string Nullability(OrmSession s) => Sql.Select(Sql.PostgresType<string>(PostgresTypeFamily.Citext,
                    Sql.Name("public","citext"), "postgresql.public.citext.v1", x => x, SqlNullability.Nullable).Value("a")).Single(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("PostgresFactory.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray(),
            catalog.Bindings, catalog.Matches, default);
        var rejected = sites.Skip(8).ToArray();
        var differentDomain = rejected.Where(s => tree.GetRoot().FindNode(s.Site.SourceSpan)
            .FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Identifier.ValueText == "OtherDomain").ToArray();
        if (sites.Length != 19 || rejected.Any(s => s.Plan is not null) ||
            rejected.Except(differentDomain).Any(s => s.Diagnostic?.Code != "ORMPC012") ||
            !differentDomain.Select(s => s.Diagnostic?.Code).Order().SequenceEqual(["ORMPC003", "ORMPC012", "ORMPC012"]))
            throw new InvalidOperationException("An unproved factory must retain its runtime route: " +
                string.Join(", ", sites.Select(s => s.Diagnostic?.Code ?? "compiled")));
        var edits = new List<SiteReplacement>();
        string[] codecs = [AdvancedTypeCatalog.Citext.CodecId, AdvancedTypeCatalog.Ltree.CodecId, AdvancedTypeCatalog.Int4Range.CodecId];
        for (int i = 0; i < 8; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            var template = plan.Variants.Single().Templates.Single().Value;
            if (template.Profile.Family != DatabaseFamily.PostgreSql || (i < 3 && template.Result?.Columns.Single().ConversionId != codecs[i]) ||
                !site.RejectedProfiles.Select(p => p.Candidate.Profile.Family).Order().SequenceEqual(
                    new[] { DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb }.Order()))
                throw new InvalidOperationException("A declaration factory lost its closed codec or selected another provider.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidOperationException(reason);
            edits.Add(edit);
        }
        var pg = profiles.Single(p => p.Profile.Family == DatabaseFamily.PostgreSql);
        var r = Sql.Param("r", AdvancedTypeCatalog.Int8Range.Type);
        var v = Sql.Param("v", SqlTypes.Int64);
        ScalarExpressionCases.Compare(sites[3].Plan!, pg, Sql.Select(Sql.One()).Where(
            Sql.RangeContains(AdvancedTypeCatalog.Int8Range, AdvancedTypeCatalog.Int8Range.Value(r), Sql.Value(v))));
        CheckDomain(5, Sql.Domain(Sql.Name("public", "Invoice.Id"), SqlTypes.Int64).AsDomainDataType("domain.base"));
        CheckDomain(6, Sql.Domain(Sql.Name("public", "Customer.Id"), SqlTypes.Int64).AsDomainDataType("domain.base"));
        CheckDomain(7, Sql.Domain(Sql.Name("app", "Count"), SqlTypes.Int32).AsDomainDataType("domain.base"));
        if (sites[5].Plan!.Variants.Single().Templates.Single().Value.TemplateId == sites[6].Plan!.Variants.Single().Templates.Single().Value.TemplateId)
            throw new InvalidOperationException("The two named Int64 domains share a template identity.");
        RewriteVerifier.Apply(compilation, edits);

        void CheckDomain<T>(int index, PostgresTypeDeclaration<T> declaration)
        {
            var template = sites[index].Plan!.Variants.Single().Templates.Single().Value;
            var parameter = Sql.Param("v", declaration.Type);
            var expected = SqlRenderer.Render(Sql.Select(declaration.Value(parameter)), pg.Profile);
            var plan = sites[index].Plan!;
            var input = index == 7 ? plan.ExplicitInputs.Single().Descriptor : plan.Captures.Single().Descriptor;
            Type? runtime = null;
            try { runtime = input.ClrType; } catch (InvalidOperationException) { }
            if (runtime is not null || input != declaration.Type.Descriptor ||
                template.Sql != expected.Sql || template.Parameters.Single().Type != declaration.Type.Descriptor ||
                template.Result?.Columns.Single().ConversionId != declaration.CodecId ||
                template.Result.Columns.Single().Type != declaration.Type.Descriptor)
                throw new InvalidOperationException("A registered domain lost its SQL identity, descriptor or codec.");
        }
    }
}
