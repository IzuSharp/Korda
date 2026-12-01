using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarComparisonCases
{
    private static readonly string[] Names = ["Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsDistinctFrom", "IsNotDistinctFrom"];

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; class App {\n");
        var expected = new List<Func<Query<int>>>();
        Add("sbyte", (sbyte)-2); Add("byte", (byte)2); Add("short", (short)-32); Add("ushort", (ushort)33);
        Add("uint", uint.MaxValue); Add("int", -41); Add("long", long.MinValue);
        Add("bool", true); Add("string", "one"); Add("double", -1.5); Add("decimal", 21.50m);
        source.AppendLine("int Mismatch(string s, OrmSession db) => Sql.Select(Sql.One()).Where(Sql.Value<string>(s).Eq(Sql.Value(s, SqlTypes.Text))).First(db); }");
        var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "ComparisonTypes.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var diagnostics = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (diagnostics.Length != 0) throw new InvalidOperationException(string.Join("\n", diagnostics.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        foreach (var profile in profiles)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != expected.Count + 1 || sites[^1].Diagnostic is not { Code: "ORMPC008" } mismatch ||
                !mismatch.Message.Contains("matching SQL types", StringComparison.Ordinal))
                throw new InvalidOperationException($"Nullable/required text mismatch, {profile.Name}, {sites.Length} sites: {sites[^1].Diagnostic}");
            for (int i = 0; i < expected.Count; i++)
            {
                Query<int> ordinary;
                try { ordinary = expected[i](); }
                catch (KordaOrmException error) when (error.Code == "KORM-TYPE-004")
                {
                    if (sites[i].Diagnostic is not { Code: "ORMPC008" } rejection || rejection.Message != error.Message)
                        throw new InvalidOperationException("The ordinary ordering diagnostic changed: " + sites[i].Diagnostic);
                    continue;
                }
                try { _ = SqlRenderer.Render(ordinary, profile.Profile); }
                catch (KordaOrmException error) when (error is { Code: "KORM-TYPE-004", Operation: "Sqlite.Decimal" })
                {
                    if (sites[i].Diagnostic is not { Code: "ORMPC009" } unsupported || unsupported.Message != error.Message)
                        throw new InvalidOperationException("The ordinary SQLite decimal diagnostic changed: " + sites[i].Diagnostic);
                    continue;
                }
                ScalarExpressionCases.Compare(sites[i].Plan ?? throw new InvalidOperationException(sites[i].Diagnostic?.Message), profile, ordinary);
            }
        }

        void Add<T>(string keyword, T value)
        {
            foreach (string name in Names)
            {
                foreach (bool raw in new[] { false, true })
                {
                    string right = raw ? "v" : $"Sql.Value<{keyword}>(v)";
                    source.AppendLine($"int Site{expected.Count}({keyword} v, OrmSession db) => Sql.Select(Sql.One()).Where(Sql.Value<{keyword}>(v).{name}({right})).First(db);");
                    expected.Add(() =>
                    {
                        var left = Sql.Value(value);
                        var rhs = raw ? null : Sql.Value(value);
                        return Sql.Select(Sql.One()).Where(name switch
                        {
                            "Eq" => raw ? left.Eq(value) : left.Eq(rhs!), "Ne" => raw ? left.Ne(value) : left.Ne(rhs!), "Lt" => raw ? left.Lt(value) : left.Lt(rhs!), "Le" => raw ? left.Le(value) : left.Le(rhs!),
                            "Gt" => raw ? left.Gt(value) : left.Gt(rhs!), "Ge" => raw ? left.Ge(value) : left.Ge(rhs!), "IsDistinctFrom" => raw ? left.IsDistinctFrom(value) : left.IsDistinctFrom(rhs!),
                            "IsNotDistinctFrom" => raw ? left.IsNotDistinctFrom(value) : left.IsNotDistinctFrom(rhs!), _ => throw new ArgumentOutOfRangeException(nameof(name))
                        });
                    });
                }
            }
        }
    }
}
