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
    private static void VerifyTemporalBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class DatePartCases
            {
                long OpenUnit(SqlDatePart unit, OrmSession s) => Sql.Select(Sql.Extract(new DateOnly(2024, 2, 29), unit, SqlTypes.Int64)).First(s);
                long OpenType(SqlType<long> type, OrmSession s) => Sql.Select(Sql.Extract(new DateOnly(2024, 2, 29), SqlDatePart.Month, type)).First(s);
                string TextResult(OrmSession s) => Sql.Select(Sql.Extract(new DateOnly(2024, 2, 29), SqlDatePart.Month, SqlTypes.Text)).First(s);
                int Required(OrmSession s) => Sql.Select(Sql.ExtractNullable((DateOnly?)null, SqlDatePart.Month, SqlTypes.Int32)).First(s);
                DateTime BadFieldPrecision(OrmSession s) => Sql.Select(Sql.CurrentTimestamp(Sql.Literal(-2))).First(s);
                string WrongModel(OrmSession s) => Sql.Select(Sql.Literal(Sql.One().GetExtractDatePart().ToSql())).First(s);
                string InvalidReplacement(OrmSession s) => Sql.Select(Sql.Literal(Sql.LocalDateAdd(Sql.CurrentDate(), Sql.One()).WithDateAddDatePart(SqlDatePart.Epoch).GetDateAddDatePart()!.Value.ToSql())).First(s);
                string UnknownKeyword(OrmSession s) => Sql.Select(Sql.Literal(((SqlDatePart)90).ToKeyword().Text)).First(s);
                string InvalidDate(OrmSession s) => Sql.Select(Sql.Literal(Sql.Extract(Sql.Literal(new DateOnly(2025, 2, 29), SqlTypes.Date), SqlDatePart.Day).GetExtractDatePart().ToSql())).First(s);
                string OpenDate(int day, OrmSession s) => Sql.Select(Sql.Literal(Sql.Extract(Sql.Literal(new DateOnly(2024, 2, day), SqlTypes.Date), SqlDatePart.Day).GetExtractDatePart().ToSql())).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("TemporalBoundaryCases.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        foreach (var mode in new[] { SqlPrecompilePolicy.Require, SqlPrecompilePolicy.Auto })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                mode, profiles, catalog.Bindings, catalog.Matches, default);
            string[] codes = ["ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004"];
            if (sites.Length != codes.Length) throw new InvalidDataException("Unexpected number of temporal boundary sites.");
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                var severity = mode == SqlPrecompilePolicy.Require || codes[i] == "ORMPC008" ? ProtocolSeverity.Error : ProtocolSeverity.Info;
                if (site.Plan is not null || site.Diagnostic?.Code != codes[i] || site.Diagnostic.Severity != severity)
                    throw new InvalidDataException($"Unexpected temporal diagnostic for {mode} at site {i}: {site.Diagnostic}.");
            }
        }
    }
}
