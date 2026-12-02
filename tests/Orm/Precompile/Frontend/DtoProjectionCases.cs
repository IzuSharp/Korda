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
    private sealed record Pair(int Id, string Name);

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
        if (sites.Length != 8) throw new InvalidOperationException($"Expected eight DTO source sites, found {sites.Length}.");
        var auto = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, profiles, catalog.Bindings, catalog.Matches, default);
        foreach (var (index, name) in new[] { (2, "Dynamic"), (3, "Mismatched"), (4, "Misspelled"), (6, "Duplicate"), (7, "WrongWidth") })
        {
            string code = index == 2 ? "ORMPC004" : "ORMPC014";
            var severity = index == 2 ? Korda.Orm.Precompile.Protocol.ProtocolSeverity.Info : Korda.Orm.Precompile.Protocol.ProtocolSeverity.Error;
            if (sites[index].Plan != null || sites[index].Diagnostic?.Code != code ||
                auto[index].Plan != null || auto[index].Diagnostic?.Code != code || auto[index].Diagnostic?.Severity != severity)
                throw new InvalidOperationException($"{name} expected {code} in Require and {severity} in Auto; " +
                    $"observed {sites[index].Diagnostic} / {auto[index].Diagnostic}.");
        }
        var mixed = sites[5].Plan ?? throw new InvalidOperationException(sites[5].Diagnostic?.Message);
        var mixedQuery = Sql.Select(Sql.Project<MixedOracle>(Sql.Literal(uint.MaxValue).As("Wide"),
            Sql.Value((byte)128).As("Octet"), Sql.Literal((ushort?)null).As("Missing")));
        foreach (var profile in profiles)
        {
            var expected = SqlRenderer.Render(mixedQuery, profile.Profile);
            var actual = mixed.Variants.Single().Templates[profile.Name];
            if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql || actual.Result is null ||
                !actual.Result.Columns.SequenceEqual(expected.Result.Columns) || !actual.Result.Members.SequenceEqual(expected.Result.Members) ||
                actual.Parameters is not [{ Ordinal: 0, ElementIndex: -1 } item] || item.Type != SqlTypes.UInt8.Descriptor)
                throw new InvalidOperationException("Mixed DTO columns and parameter identities changed across rendering routes.");
        }
        const string pairSource = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            public sealed record MappedPair(int Id, string Name);
            class Calls {
                MappedPair Read(string name, int id, OrmSession s) => Sql.Select(Sql.Project<MappedPair>(
                    Sql.Value(name, SqlTypes.Text).As("Name"), Sql.Value(id).As("Id"))).Single(s);
                MappedPair Sequence(string name, int id, OrmSession s) => Sql.Select(Sql.Project<MappedPair>(new IField[] {
                    Sql.Value(id).As("Id"), Sql.Value(name, SqlTypes.Text).As("Name") })).Single(s);
                MappedPair Unknown(IField[] columns, OrmSession s) => Sql.Select(Sql.Project<MappedPair>(columns)).Single(s);
                MappedPair Missing(int id, OrmSession s) => Sql.Select(Sql.Project<MappedPair>(Sql.Value(id).As("Id"))).Single(s);
                MappedPair Repeated(int id, OrmSession s) => Sql.Select(Sql.Project<MappedPair>(Sql.Value(id).As("Id"), Sql.Value(id).As("Id"))).Single(s);
            }
            """;
        var pairText = SourceText.From(pairSource, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var pairTree = CSharpSyntaxTree.ParseText(pairText, path: "MappedPair.cs");
        var pairs = FluentFrontend.Analyze(basis.AddSyntaxTrees(pairTree), pairTree, pairTree.FilePath,
            Convert.ToHexStringLower(pairText.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        if (pairs.Length != 5 || pairs[2].Diagnostic?.Code != "ORMPC004" ||
            pairs.Skip(3).Any(value => value.Diagnostic?.Code != "ORMPC014"))
            throw new InvalidOperationException("A DTO projection lost its shape or alias refusal.");
        var nameField = Sql.Value("typed", SqlTypes.Text).As("Name");
        var idField = Sql.Value(7).As("Id");
        for (int i = 0; i < 2; i++)
        {
            var pair = pairs[i].Plan ?? throw new InvalidOperationException(pairs[i].Diagnostic?.Message);
            var ordinary = i == 0 ? Sql.Select(Sql.Project<Pair>(nameField, idField)) : Sql.Select(Sql.Project<Pair>(idField, nameField));
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(ordinary, profile.Profile);
                var actual = pair.Variants.Single().Templates[profile.Name];
                if (expected.Sql != actual.Sql || !expected.Result.Columns.SequenceEqual(actual.Result!.Columns) ||
                    !expected.Result.Members.SequenceEqual(actual.Result.Members))
                    throw new InvalidOperationException("A mapped DTO changed the ordinary physical order or conversion.");
            }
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
