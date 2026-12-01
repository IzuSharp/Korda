using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class TextMeasureCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = Sql.Param("source", SqlTypes.Text);
        var search = Sql.Param("search", SqlTypes.Text);
        var a = Sql.Value(source);
        var b = Sql.Value(search);
        (string Name, int Arity, Field<int> Field)[] measures = [
            ("CharLength", 1, Sql.CharLength(a)), ("Length", 1, Sql.Length(a)), ("Ascii", 1, Sql.Ascii(a)),
            ("BitLength", 1, Sql.BitLength(a)), ("OctetLength", 1, Sql.OctetLength(a)), ("Position", 2, Sql.Position(a, b))
        ];
        var calls = measures.SelectMany(row => Enumerable.Range(0, 1 << row.Arity).Select(mask => (row, mask))).ToArray();
        var code = "using Korda.Orm; using Korda.Orm.Execution; class Measures {" + string.Join("\n", calls.Select((call, i) =>
            $"int Q{i}(string s, OrmSession session) => Sql.Select(Sql.{call.row.Name}(" +
            string.Join(", ", Enumerable.Range(0, call.row.Arity).Select(p => (call.mask & (1 << p)) == 0 ? "Sql.Value(s)" : "s")) +
            ")).First(session);")) + "}";
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "TextMeasures.cs");
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != calls.Length) throw new InvalidOperationException("Missing text measurement overload.");
        foreach (var (site, (row, mask)) in sites.Zip(calls))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            int[] captureOrder = [.. Enumerable.Range(0, row.Arity).OrderBy(p => (mask & (1 << p)) != 0)];
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(Sql.Select(row.Field), profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                var layout = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)];
                var ordinals = expected.Parameters.Select(p => Array.IndexOf(captureOrder, p.Slot == source.Id ? 0 :
                    p.Slot == search.Id ? 1 : throw new InvalidOperationException("Unknown source slot.")));
                if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id || actual.Result!.Columns.Single().Type != SqlTypes.Int32.Descriptor ||
                    !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds) ||
                    !layout.OccurrenceTokenMap.Select(p => p.SourceId).SequenceEqual(ordinals))
                    throw new InvalidOperationException($"Text measurement or parameter order changed on {profile.Name}: {row.Name}/{mask}.");
            }
        }
    }
}
