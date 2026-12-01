using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class IntegerLiteralCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string policy = "NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture";
        const string digits = "79228162514264337593543950337";
        static string Parse(string value) => "BigInteger.Parse(" + value + ", " + policy + ")";
        var wide = BigInteger.Parse(digits, CultureInfo.InvariantCulture);
        (string Operand, BigInteger? Expected, string? Rejection)[] cases = [
            ("new BigInteger(int.MinValue)", int.MinValue, null),
            ("new BigInteger(uint.MaxValue)", uint.MaxValue, null),
            ("new BigInteger(long.MinValue)", long.MinValue, null),
            ("new BigInteger(ulong.MaxValue)", ulong.MaxValue, null),
            (Parse("\"+" + digits + "\""), wide, null),
            (Parse("\"+000" + digits + "\""), wide, null),
            (Parse("\"-" + digits + "\""), -wide, null),
            ("(BigInteger?)null", null, null),
            (Parse("digits"), null, "ORMPC004"),
            ("argument", null, "ORMPC004"),
            (Parse("\"+1.0\""), null, "ORMPC004"),
            (Parse("\"１\""), null, "ORMPC004"),
            (Parse("\"+\""), null, "ORMPC004"),
            ("new BigInteger(42.25d)", null, "ORMPC004"),
            ("(BigInteger)123", null, "ORMPC004"),
            ("BigInteger.Parse(\"-1\", NumberStyles.Integer, CultureInfo.InvariantCulture)", null, "ORMPC004"),
            ("BigInteger.Parse(\"-1\", NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture)", null, "ORMPC004"),
            (Parse("\"" + new string('1', 65) + "\""), null, "ORMPC010")
        ];
        var methods = cases.Select((c, i) => $"object Q{i}(OrmSession session, BigInteger argument, string digits) => " +
            $"Sql.Select(Sql.Literal({c.Operand})).First(session);");
        var text = SourceText.From("using System.Numerics; using System.Globalization; using Korda.Orm; using Korda.Orm.Execution; class App {" +
            string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "IntegerLiterals.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })],
            catalog.Bindings, catalog.Matches, default, maxSqlBytes: 64);
        if (sites.Length != cases.Length) throw new InvalidOperationException("Missing integer literal sites.");
        foreach (var (sample, site) in cases.Zip(sites))
        {
            if (sample.Rejection is { } code)
            {
                if (site.Plan is not null || site.Diagnostic?.Code != code)
                    throw new InvalidOperationException($"Expected {code} for {sample.Operand}, got {site.Diagnostic?.Code}.");
                continue;
            }
            var plan = site.Plan ?? throw new InvalidOperationException($"{sample.Operand}: {site.Diagnostic?.Message}");
            var templates = plan.Variants.Single().Templates;
            if (!plan.Captures.IsEmpty) throw new InvalidOperationException("Structural integer allocated a binding.");
            foreach (var profile in profiles)
            {
                if (profile.Profile.Family == DatabaseFamily.Sqlite && (sample.Expected < long.MinValue || sample.Expected > long.MaxValue))
                {
                    if (templates.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p =>
                        p.Candidate.Name == profile.Name && p.Reason == "integer.literal.range"))
                        throw new InvalidOperationException("SQLite accepted an out-of-range structural integer.");
                    continue;
                }
                var actual = templates[profile.Name];
                var expected = sample.Expected is { } n
                    ? SqlRenderer.Render(Sql.Select(Sql.Literal(n)), profile.Profile).Id
                    : SqlRenderer.Render(Sql.Select(Sql.Literal((BigInteger?)null)), profile.Profile).Id;
                if (actual.TemplateId != expected || !actual.Parameters.IsEmpty)
                    throw new InvalidOperationException("Noncanonical integer literal on " + profile.Name);
            }
        }
    }
}
