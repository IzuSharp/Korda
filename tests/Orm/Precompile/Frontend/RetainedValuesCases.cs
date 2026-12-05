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

internal static class RetainedValuesCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            #nullable enable
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class ValuesQuery
            {
                static List<Row<int, string, long>> Read(OrmSession session)
                {
                    var row = Sql.Row(Sql.Literal(2), Sql.Literal("x", SqlTypes.Text), Sql.Literal(3L));
                    var table = Sql.Values(row, row);
                    var count = table.Column("c1", SqlTypes.Int32);
                    var label = table.Column("c2", SqlTypes.Text);
                    var weight = table.Column("c3", SqlTypes.Int64);
                    return Sql.Select(count, label, weight).From(table).ToList(session);
                }
                static List<Row<long, string?, byte[]?>> Captures(OrmSession session, long number, string? label, byte[]? payload)
                {
                    var repeated = Sql.Row(Sql.Value(number).Add(Sql.Literal(1L)), Sql.Value(label, SqlTypes.NullableText),
                        Sql.Value(payload, SqlTypes.NullableBinary));
                    var table = Sql.Values(Sql.Row(Sql.Literal(0L), Sql.Value<string?>(null, SqlTypes.NullableText),
                        Sql.Value<byte[]?>(null, SqlTypes.NullableBinary)), repeated, repeated);
                    var count = table.Column("c1", SqlTypes.Int64);
                    var text = table.Column("c2", SqlTypes.NullableText);
                    var bytes = table.Column("c3", SqlTypes.NullableBinary);
                    return Sql.Select(count, text, bytes).From(table).ToList(session);
                }
                static List<int> Correlated(OrmSession session)
                {
                    var items = Table.Define(Sql.Name("items"));
                    var next = Sql.Select(items.Column("i", SqlTypes.Int32).As("value")).AsTable("next");
                    return Sql.Select(next.Column("value", SqlTypes.Int32)).From(items)
                        .Join(next, Sql.True(), JoinKind.LateralInner).OrderBy(items.Column("i", SqlTypes.Int32).Asc()).ToList(session);
                }
                static List<int> UnknownAlias(OrmSession session, string alias)
                {
                    var items = Table.Define(Sql.Name("items"));
                    var next = Sql.Select(items.Column("i", SqlTypes.Int32).As("value")).AsTable(alias);
                    return Sql.Select(next.Column("value", SqlTypes.Int32)).From(items)
                        .Join(next, Sql.True(), JoinKind.LateralInner).ToList(session);
                }
                static List<int> OtherOwner(OrmSession session)
                {
                    var other = Sql.Values(Sql.Row(Sql.One()));
                    var table = Sql.Values(Sql.Row(Sql.One()));
                    var field = other.Column("c1", SqlTypes.Int32);
                    return Sql.Select(field).From(table).ToList(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RetainedValues.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 5 || sites[0].Plan is not { } plan || sites[1].Plan is not { } captured ||
            sites[2].Plan is not { } correlated || sites[3].Plan is not null || sites[4].Plan is not null)
            throw new InvalidOperationException("Retained VALUES ownership: " + string.Join(", ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
        var ordinaryRow = Sql.Row(Sql.Literal(2), Sql.Literal("x", SqlTypes.Text), Sql.Literal(3L));
        var table = Sql.Values(ordinaryRow, ordinaryRow);
        var ordinary = Sql.Select(table.Column("c1", SqlTypes.Int32), table.Column("c2", SqlTypes.Text), table.Column("c3", SqlTypes.Int64)).From(table);
        foreach (var profile in profiles)
            if (plan.Variants.Single().Templates[profile.Name].TemplateId != SqlRenderer.Render(ordinary, profile.Profile).Id)
                throw new InvalidOperationException("A retained VALUES projection changed its ordered result on " + profile.Name);
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason) || replacement is null)
            throw new InvalidOperationException(reason);
        if (captured.StructuralInputQuery is not { } inputs || inputs.Slots.Length != 5 ||
            !inputs.RetainedValueOrdinals.Order().SequenceEqual(Enumerable.Range(0, 5)) ||
            captured.Variants.Single().Templates.Values.Any(t => t.Parameters.Length != 8))
            throw new InvalidOperationException("Repeated VALUES rows must reuse the original five frozen scalars at eight SQL occurrences.");
        if (!CompiledSiteEmitter.TryEmit(compilation, captured, out var frozen, out reason) || frozen is null)
            throw new InvalidOperationException(reason);
        var items = Table.Define(Sql.Name("items"));
        var next = Sql.Select(items.Column("i", SqlTypes.Int32).As("value")).AsTable("next");
        var joined = Sql.Select(next.Column("value", SqlTypes.Int32)).From(items)
            .Join(next, Sql.True(), JoinKind.LateralInner).OrderBy(items.Column("i", SqlTypes.Int32).Asc());
        foreach (var profile in profiles)
        {
            if (profile.Profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.MySql)
            {
                var expected = SqlRenderer.Render(joined, profile.Profile);
                var actual = correlated.Variants.Single().Templates[profile.Name];
                if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id)
                    throw new InvalidOperationException("The lateral projection changed its column identity.");
            }
            else if (!sites[2].RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                throw new InvalidOperationException("A correlated derived relation was emitted on " + profile.Name);
        }
        if (!CompiledSiteEmitter.TryEmit(compilation, correlated, out var lateral, out reason) || lateral is null)
            throw new InvalidOperationException(reason);
        var rewritten = RewriteVerifier.Apply(compilation, [replacement, frozen, lateral]);
        if (rewritten.GetDiagnostics().FirstOrDefault(d => d.Id == "CS8620") is { } nullability)
            throw new InvalidOperationException(nullability.ToString());
    }
}
