using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class ArrayQueryCases
{
    private static void VerifyRoutineBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string one = """new SqlFunctionSignature<int>(Sql.Name("f"), SqlTypes.Int32, "profile.f", RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor)""";
        var source = $$"""
            using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution;
            class RoutineCases {
                int Unknown(SqlFunctionSignature<int> f, OrmSession s) => Sql.Select(Sql.Function(f, Sql.One())).First(s);
                int Args(IEnumerable<IField> args, OrmSession s) => Sql.Select(Sql.Function("f", {{one}}, args)).First(s);
                int Name(OrmSession s) => Sql.Select(Sql.Function("other", {{one}}, Sql.One())).First(s);
                int Type(OrmSession s) => Sql.Select(Sql.Function({{one}}, Sql.Literal(true))).First(s);
                int Empty(OrmSession s) => Sql.Select(Sql.AggregateDistinct(new SqlFunctionSignature<int>(Sql.Name("f"), SqlTypes.Int32, "profile.f", RoutineVolatility.Immutable))).First(s);
                int Model(OrmSession s) => Sql.Select(Sql.Literal(Sql.Aggregate({{one}}, Sql.Two()).GetFunctionArguments().Length)).First(s);
                int BadIndex(OrmSession s) => Sql.Select(Sql.Function({{one}}, Sql.One()).GetFunctionArguments()[1].AsField(SqlTypes.Int32)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RoutineBoundaryCases.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        foreach (var mode in new[] { SqlPrecompilePolicy.Require, SqlPrecompilePolicy.Auto })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                mode, profiles, catalog.Bindings, catalog.Matches, default);
            string[] codes = ["ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008"];
            if (sites.Length != codes.Length) throw new InvalidDataException("The routine boundary site count changed.");
            foreach (var (site, code) in sites.Zip(codes))
            {
                var severity = mode == SqlPrecompilePolicy.Require || code == "ORMPC008" ? ProtocolSeverity.Error : ProtocolSeverity.Info;
                if (site.Plan is not null || site.Diagnostic?.Code != code || site.Diagnostic.Severity != severity)
                    throw new InvalidDataException($"Unexpected {mode} routine diagnostic at {site.Site.Root.Syntax}: {site.Diagnostic}");
            }
        }
    }
}
