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

internal static class TextualMembershipCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using Korda.Orm;
            using Korda.Orm.Execution;
            [CollectionBuilder(typeof(Factory), nameof(Factory.Build))]
            class Bag : IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator() => throw new NotSupportedException();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }
            static class Factory { public static Bag Build(ReadOnlySpan<int> items) => throw new NotSupportedException(); }
            class Cases
            {
                int Unknown(OrmSession s, Func<IEnumerable<int>> items) =>
                    Sql.Select(Sql.One()).Where(Sql.One().In(items())).FirstOrDefault(s);
                int Built(OrmSession s, Func<int> first) =>
                    Sql.Select(Sql.One()).Where(Sql.One().In((Bag)([first(), 2]))).FirstOrDefault(s);
                int Spread(OrmSession s, Func<int> first, Func<IEnumerable<int>> rest) =>
                    Sql.Select(Sql.One()).Where(Sql.One().In((IEnumerable<int>)[first(), ..rest()])).FirstOrDefault(s);
                int Fixed(OrmSession s, Func<int> first, Func<int> second) =>
                    Sql.Select(Sql.One()).Where(Sql.One().In(new int[] {first(), second()})).FirstOrDefault(s);
                int Array(OrmSession s, Func<int[]> array) =>
                    Sql.Select(Sql.One()).Where(Sql.One().Eq(Sql.Any<int>(SqlTypes.Int32, array()))).FirstOrDefault(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "TextualMembership.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, [profiles.Single(p => p.Profile.Family == DatabaseFamily.PostgreSql)], catalog.Bindings, catalog.Matches, default);
            var expectedRanges = new[] { "items()", "[first(), 2]", "rest()" };
            for (int i = 0; i < expectedRanges.Length; i++)
            {
                var diagnostic = sites[i].Diagnostic;
                if (sites[i].Plan is not null || diagnostic is not { Code: "ORMPC011", Source: { } span } ||
                    diagnostic.Severity != (policy == SqlPrecompilePolicy.Auto ? ProtocolSeverity.Info : ProtocolSeverity.Error) ||
                    source.Substring(span.Start, span.Length) != expectedRanges[i])
                    throw new InvalidDataException("Unexpected variable-arity diagnostic: " + diagnostic);
            }
            if (sites is not [_, _, _, { Plan: { } list }, { Plan: { } array }] ||
                list.Captures.Length != 2 || array.Captures is not [{ Descriptor: { } one }] ||
                one == SqlTypes.Int32.Descriptor || list.Captures.Any(c => c.Descriptor != SqlTypes.Int32.Descriptor))
                throw new InvalidDataException("Scalar list inputs and a declared SQL array require different original transports: " +
                    string.Join(" | ", sites.Select(site => site.Diagnostic?.Message ?? "Compiled")));
        }
    }
}
