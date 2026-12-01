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

internal static class PromotedArithmeticCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var methods = new List<string>();
        var checks = new List<Action<FrontendSite, ProfileCandidate>>();
        Add<int, long>(SqlTypes.Int32, "int", "long", NumericFields.Add, NumericFields.Subtract, NumericFields.Multiply, NumericFields.Abs, NumericFields.Negate);
        Add<long, long>(SqlTypes.Int64, "long", "long", NumericFields.Add, NumericFields.Subtract, NumericFields.Multiply, NumericFields.Abs, NumericFields.Negate);
        Add<double, double>(SqlTypes.Float64, "double", "double", NumericFields.Add, NumericFields.Subtract, NumericFields.Multiply, NumericFields.Abs, NumericFields.Negate);
        Add<decimal, decimal>(SqlTypes.Decimal, "decimal", "decimal", NumericFields.Add, NumericFields.Subtract, NumericFields.Multiply, NumericFields.Abs, NumericFields.Negate);

        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Arithmetic {" + string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("PromotedArithmetic.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != methods.Count) throw new Exception("Missing arithmetic source sites.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, check) in sites.Zip(checks))
        {
            var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
            foreach (var profile in profiles) check(site, profile);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            edits.Add(replacement);
        }
        RewriteVerifier.Apply(compilation, edits);

        var sqlite = profiles.Single(p => p.Profile.Family == DatabaseFamily.Sqlite);
        var required = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [sqlite with { Opportunistic = false }], catalog.Bindings, catalog.Matches, default);
        foreach (var (site, method) in required.Zip(methods))
        {
            if (method.StartsWith("decimal ", StringComparison.Ordinal) ?
                site.Diagnostic?.Code != "ORMPC009" || site.RejectedProfiles is not [{ Reason: "Sqlite.Decimal" }] : site.Plan is null)
                throw new Exception($"Required SQLite target did not retain the arithmetic capability decision for {method}.");
        }

        void Add<T, TResult>(SqlType<T> type, string input, string output,
            Func<Field<T>, Field<T>, Field<TResult>> add, Func<Field<T>, Field<T>, Field<TResult>> subtract,
            Func<Field<T>, Field<T>, Field<TResult>> multiply, Func<Field<T>, Field<TResult>> abs, Func<Field<T>, Field<TResult>> negate)
        {
            var left = Sql.Param("left", type);
            var right = Sql.Param("right", type);
            var first = Sql.Value(left);
            var second = Sql.Value(right);
            Binary("Add", add(first, second));
            Binary("Subtract", subtract(first, second));
            Binary("Multiply", multiply(first, second));
            Register("Abs(Sql.Value(left))", abs(first));
            Register("Negate(Sql.Value(left))", negate(first));

            void Binary(string name, Field<TResult> field)
            {
                Register(name + "(right: right, left: Sql.Value(left))", field);
                Register(name + "(right: Sql.Value(right), left: Sql.Value(left))", field);
            }

            void Register(string call, Field<TResult> field)
            {
                methods.Add($"{output} Q{methods.Count}({input} left, {input} right, System.Data.Common.DbConnection db, ProviderServices svc, int limit) => " +
                    $"Sql.Select(NumericFields.{call}).Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), svc));");
                checks.Add((site, profile) =>
                {
                    var query = Sql.Select(field);
                    RenderedTemplate<TResult> ordinary;
                    try { ordinary = SqlRenderer.Render(query, profile.Profile); }
                    catch (KordaOrmException error) when (error is { Code: "KORM-TYPE-004", Operation: "Sqlite.Decimal" })
                    {
                        if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == error.Operation))
                            throw new Exception($"Missing {input} {call} rejection on {profile.Name}.", error);
                        return;
                    }
                    var plan = site.Plan!;
                    ScalarExpressionCases.Compare(plan, profile, query);
                    var expected = ordinary.Parameters.Select(p => p.Slot == left.Id ? "left" : "right");
                    var sources = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap;
                    if (!sources.Select(m => plan.Captures[m.SourceId].Expression.Syntax.ToString()).SequenceEqual(expected))
                        throw new Exception($"Wrong ordered {input} operands for {call} on {profile.Name}.");
                });
            }
        }
    }
}
