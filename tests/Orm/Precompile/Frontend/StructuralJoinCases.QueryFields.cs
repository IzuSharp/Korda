using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralJoinCases
{
    internal static void VerifyQueryFields(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class UnprovenAliases
            {
                static string Observe() => throw new InvalidOperationException();
                int RuntimeAlias(OrmSession s, string alias) =>
                    Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(Sql.One()), alias).IsNotNull()).First(s);
                int RuntimeDelegate(OrmSession s) =>
                    Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(Sql.One()), f => Observe()).IsNotNull()).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("UnprovenAliases.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2 || sites.Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("An open scalar-subquery name lost its callback or dynamic proof boundary.");
        }
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(Sql.One())).IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(left.Column("v", SqlTypes.Int32)).From(left)).IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(left.Column("v", SqlTypes.Int32)).From(left), "fixed_name").IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(left.Column("v", SqlTypes.Int32)).From(left), f => "computed_name").IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(left.Column("v", SqlTypes.NullableInt32)).From(left)).IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(left.Column("v", SqlTypes.NullableInt32)).From(left), "fixed_name").IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsField(Sql.Select(left.Column("v", SqlTypes.NullableInt32)).From(left), f => "computed_name").IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsReferenceField(Sql.Select(left.Column("v", SqlTypes.Text)).From(left)).IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsReferenceField(Sql.Select(left.Column("v", SqlTypes.Text)).From(left), "fixed_name").IsNotNull())),
            Case((left, right) => Sql.Select(Sql.One()).Where(QueryFieldMetadata.AsReferenceField(Sql.Select(left.Column("v", SqlTypes.Text)).From(left), f => "computed_name").IsNotNull())),
        ], "subquery.field-metadata");
    }
}
