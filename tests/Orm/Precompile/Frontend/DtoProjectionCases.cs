using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class DtoProjectionCases
{
    private sealed record Oracle(int Value);
    private sealed record MixedOracle(byte Octet, ushort? Missing, uint Wide);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            public sealed record Reading(int Value);
            public sealed record Sibling(int Value);
            public sealed record Wrong(long Value);
            public sealed record Mixed(byte Octet, ushort? Missing, uint Wide);
            class Calls {
                Reading Read(int x, OrmSession s) => Sql.Select(Sql.Project<Reading>(Sql.Value(x).As("Value"))).First(s);
                Sibling Other(int x, OrmSession s) => Sql.Select(Sql.Project<Sibling>(Sql.Value(x).As("Value"))).First(s);
                Reading Dynamic(int x, string alias, OrmSession s) => Sql.Select(Sql.Project<Reading>(Sql.Value(x).As(alias))).First(s);
                Wrong Mismatched(int x, OrmSession s) => Sql.Select(Sql.Project<Wrong>(Sql.Value(x).As("Value"))).First(s);
                Reading Misspelled(int x, OrmSession s) => Sql.Select(Sql.Project<Reading>(Sql.Value(x).As("Other"))).First(s);
                Mixed Projected(OrmSession s, byte octet) => Sql.Select(Sql.Project<Mixed>(Sql.Literal(4294967295u).As("Wide"),
                    Sql.Value(octet).As("Octet"), Sql.Literal((ushort?)null).As("Missing"))).First(s);
                Mixed Duplicate(OrmSession s) => Sql.Select(Sql.Project<Mixed>(Sql.Literal(1u).As("Wide"),
                    Sql.Value((byte)2).As("Octet"), Sql.Literal((ushort?)null).As("Wide"))).First(s);
                Mixed WrongWidth(OrmSession s) => Sql.Select(Sql.Project<Mixed>(Sql.Literal(1u).As("Wide"),
                    Sql.Value((sbyte)2).As("Octet"), Sql.Literal((ushort?)null).As("Missing"))).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Rows.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 8 || sites[2].Diagnostic?.Code != "ORMPC004" || sites.Skip(3).Where((_, i) => i != 2).Any(s => s is not { Plan: null, Diagnostic.Code: "ORMPC014" }))
            throw new InvalidOperationException("Dynamic aliases and mismatched DTO members must remain uncompiled.");
        var auto = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, profiles, catalog.Bindings, catalog.Matches, default);
        if (auto[2].Diagnostic?.Severity != Korda.Orm.Precompile.Protocol.ProtocolSeverity.Info ||
            auto.Skip(3).Where((_, i) => i != 2).Any(s => s.Diagnostic?.Severity != Korda.Orm.Precompile.Protocol.ProtocolSeverity.Error))
            throw new InvalidOperationException("A dynamic alias can fall back in Auto, while a provably incorrect mapping must fail.");
        var mixed = sites[5].Plan ?? throw new InvalidOperationException(sites[5].Diagnostic?.Message);
        var ordinary = Sql.Select(Sql.Project<MixedOracle>(Sql.Literal(uint.MaxValue).As("Wide"),
            Sql.Value((byte)128).As("Octet"), Sql.Literal((ushort?)null).As("Missing")));
        foreach (var profile in profiles)
        {
            var expected = SqlRenderer.Render(ordinary, profile.Profile);
            var actual = mixed.Variants.Single().Templates[profile.Name];
            if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql || actual.Result is null ||
                !actual.Result.Columns.SequenceEqual(expected.Result.Columns) || !actual.Result.Members.SequenceEqual(expected.Result.Members) ||
                actual.Parameters is not [{ Ordinal: 0, ElementIndex: -1 } item] || item.Type != SqlTypes.UInt8.Descriptor)
                throw new InvalidOperationException("Mixed DTO columns and parameter identities changed across rendering routes.");
        }
        var runtime = Sql.Select(Sql.Project<Oracle>(Sql.Value(41).As("Value")));
        foreach (var (site, row) in sites.Take(2).Zip(new[] { "Reading", "Sibling" }))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Code + ": " + site.Diagnostic?.Message);
            var identity = ClrIdentityBuilder.FromSymbol(compilation.GetTypeByMetadataName(row)!, compilation);
            if (plan.ResultMappingId != identity.CanonicalName || plan.Captures is not [{ Ordinal: 0 }] ||
                plan.Captures[0].Descriptor != SqlTypes.Int32.Descriptor)
                throw new InvalidOperationException("The DTO identity and its captured Int32 carrier must remain distinct.");
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(runtime, profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql || actual.Result is null ||
                    !actual.Result.Columns.SequenceEqual(expected.Result.Columns) || !actual.Result.Members.SequenceEqual(expected.Result.Members) ||
                    actual.Parameters is not [{ Ordinal: 0, ElementIndex: -1 } parameter] ||
                    parameter.Type != expected.Parameters.Single().Type || parameter.Name != expected.Parameters[0].Name)
                    throw new InvalidOperationException("DTO SQL, result members, occurrence layout or canonical template changed.");
            }
        }
    }
}
