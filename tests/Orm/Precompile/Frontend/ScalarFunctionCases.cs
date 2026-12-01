using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarFunctionCases
{
    private sealed record Shape(string Name, string Arguments, IField Field);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var indices = new Dictionary<SlotId, int>();
        Field<T>[] Fields<T>(SqlType<T> type) => Enumerable.Range(0, 4).Select(index =>
        {
            var parameter = Sql.Param("p" + index, type);
            indices.Add(parameter.Id, index);
            return Sql.Value(parameter);
        }).ToArray();
        var texts = Fields(SqlTypes.Text);
        var integers = Fields(SqlTypes.Int32);
        var doubles = Fields(SqlTypes.Float64);
        Shape[] shapes = [
            new("Abs", "d", Sql.Abs(doubles[0])),
            new("Ceil", "d", Sql.Ceil(doubles[0])),
            new("Floor", "d", Sql.Floor(doubles[0])),
            new("Minus", "d", Sql.Minus(doubles[0])),
            new("Neg", "d", Sql.Neg(doubles[0])),
            new("Round", "d", Sql.Round(doubles[0])),
            new("Round", "di", Sql.Round(doubles[0], integers[1])),
            new("Trunc", "d", Sql.Trunc(doubles[0])),
            new("Trunc", "di", Sql.Trunc(doubles[0], integers[1])),
            new("Digits", "i", Sql.Digits(integers[0])),
            new("Left", "si", Sql.Left(texts[0], integers[1])),
            new("Lpad", "si", Sql.Lpad(texts[0], integers[1])),
            new("Lpad", "sis", Sql.Lpad(texts[0], integers[1], texts[2])),
            new("Md5", "s", Sql.Md5(texts[0])),
            new("Mid", "si", Sql.Mid(texts[0], integers[1])),
            new("Mid", "sii", Sql.Mid(texts[0], integers[1], integers[2])),
            new("Overlay", "ssi", Sql.Overlay(texts[0], texts[1], integers[2])),
            new("Overlay", "ssii", Sql.Overlay(texts[0], texts[1], integers[2], integers[3])),
            new("RegexpReplaceAll", "sss", Sql.RegexpReplaceAll(texts[0], texts[1], texts[2])),
            new("RegexpReplaceFirst", "sss", Sql.RegexpReplaceFirst(texts[0], texts[1], texts[2])),
            new("Repeat", "si", Sql.Repeat(texts[0], integers[1])),
            new("Right", "si", Sql.Right(texts[0], integers[1])),
            new("Rpad", "si", Sql.Rpad(texts[0], integers[1])),
            new("Rpad", "sis", Sql.Rpad(texts[0], integers[1], texts[2])),
            new("SplitPart", "ssi", Sql.SplitPart(texts[0], texts[1], integers[2])),
            new("Substring", "si", Sql.Substring(texts[0], integers[1])),
            new("Substring", "sii", Sql.Substring(texts[0], integers[1], integers[2])),
            new("SubstringIndex", "ssi", Sql.SubstringIndex(texts[0], texts[1], integers[2])),
            new("ToHex", "i", Sql.ToHex(integers[0])),
            new("Translate", "sss", Sql.Translate(texts[0], texts[1], texts[2])),
        ];
        var calls = shapes.SelectMany(shape => Enumerable.Range(0, 1 << shape.Arguments.Length)
            .Select(mask => (Shape: shape, Mask: mask))).ToArray();
        string Keyword(char kind) => kind switch { 's' => "string", 'i' => "int", 'd' => "double", _ => throw new InvalidOperationException() };
        var methods = calls.Select((call, index) =>
        {
            var parameters = call.Shape.Arguments.Select((kind, i) => Keyword(kind) + " p" + i);
            var arguments = call.Shape.Arguments.Select((_, i) => (call.Mask & (1 << i)) == 0 ? $"Sql.Value(p{i})" : $"p{i}");
            string result = call.Shape.Field is Field<double> ? "double" : "string";
            return $"{result} Q{index}({string.Join(", ", parameters)}, System.Data.Common.DbConnection db, ProviderServices services, int limit) => Sql.Select(Sql.{call.Shape.Name}({string.Join(", ", arguments)})).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));";
        });
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Cases {" + string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ScalarFunctions.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != calls.Length) throw new Exception("A scalar overload was not analyzed.");
        var replacements = new List<SiteReplacement>();
        foreach (var (site, call) in sites.Zip(calls))
        {
            foreach (var profile in profiles)
            {
                try
                {
                    if (call.Shape.Field is Field<double> numeric) Compare(SqlRenderer.Render(Sql.Select(numeric), profile.Profile));
                    else Compare(SqlRenderer.Render(Sql.Select((Field<string>)call.Shape.Field), profile.Profile));
                }
                catch (KordaOrmException error) when (error.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                {
                    if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == error.Operation))
                        throw new Exception($"Missing profile rejection for {call.Shape.Name}/{call.Mask}: {profile.Name}.", error);
                }

                void Compare<T>(RenderedTemplate<T> expected)
                {
                    var plan = site.Plan ?? throw new Exception($"{call.Shape.Name}/{call.Mask}: {site.Diagnostic?.Message}");
                    var actual = plan.Variants.Single().Templates[profile.Name];
                    var layout = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)];
                    var expectedSources = expected.Parameters.Select(p => "p" + indices[p.Slot]);
                    var actualSources = layout.OccurrenceTokenMap.Select(m => plan.Captures[m.SourceId].Expression.Syntax.ToString());
                    if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id || !actual.Result!.Columns.SequenceEqual(expected.Result.Columns) ||
                        !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds) || !actualSources.SequenceEqual(expectedSources))
                        throw new Exception($"Scalar SQL, output type or parameter source changed for {call.Shape.Name}/{call.Mask} on {profile.Name}.");
                }
            }
            if (site.Plan is { } accepted)
            {
                if (!CompiledSiteEmitter.TryEmit(compilation, accepted, out var replacement, out var reason)) throw new Exception(reason);
                replacements.Add(replacement);
            }
            else if (site.Diagnostic?.Code != "ORMPC009") throw new Exception($"Unexpected scalar miss for {call.Shape.Name}: {site.Diagnostic?.Message}");
        }
        RewriteVerifier.Apply(compilation, replacements);
    }
}
