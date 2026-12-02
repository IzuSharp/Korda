using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class StreamFrameCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System;
            using System.Threading;
            using System.Collections.Generic;
            class Reader
            {
                IAsyncEnumerable<long> Stream(Func<long> read, Func<OrmSession> session, CancellationToken token) =>
                    Sql.Select(Sql.Count().Over(Sql.Window().OrderBy(Sql.One().Asc())
                        .RowsBetween(WindowBound.Preceding(Sql.Value(read())), WindowBound.CurrentRow))).StreamAsync(session(), token);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "StreamFrame.cs");
        var selected = profiles.Where(p => p.Profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite).ToImmutableArray();
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, selected, catalog.Bindings, catalog.Matches, default);
        if (sites is not [{ Plan: { } plan }] || plan.Captures.Length != 1 ||
            !plan.Variants.Single().Templates.Values.All(t => t.Parameters is [{ Constraint: ParameterValueConstraint.NonNegativeInt64 }]))
            throw new InvalidDataException("Stream admission requires a pure signed-offset constraint on its one occurrence: " +
                string.Join(", ", sites.Select(s => s.Diagnostic?.Message ?? "Compiled")));
    }
}
