using System.Collections.Immutable;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class RowSubqueryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] comparisons = ["Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsDistinctFrom", "IsNotDistinctFrom"];
        for (int degree = 1; degree <= 22; degree++)
        {
            var fields = string.Join(", ", Enumerable.Range(0, degree).Select(i => $"Sql.Value(values[{i}])"));
            var receiver = $"Sql.Row({fields})";
            var sourceQuery = degree == 1 ? $"Sql.Select(Sql.Project<Row<int>>({fields}))" : $"Sql.Select({fields})";
            var query = sourceQuery + ".Where(Sql.True())";
            var distinct = degree == 1 ? sourceQuery : $"Sql.SelectDistinct({fields})";
            var membership = degree == 1 ? $"Sql.Select({fields}).Where(Sql.True())" : query;
            var distinctMembership = degree == 1 ? $"Sql.SelectDistinct({fields})" : distinct;
            var conditions = new List<string> { $"{receiver}.In({membership})", $"{receiver}.NotIn({distinctMembership})" };
            foreach (var comparison in comparisons)
            {
                conditions.Add($"{receiver}.{comparison}({query})");
                conditions.Add($"ExtendedRowOperations.Compare(right: {distinct}, comparison: ComparisonKind.{comparison}, left: {receiver})");
                if (comparison is "IsDistinctFrom" or "IsNotDistinctFrom") continue;
                foreach (var quantifier in new[] { "Any", "All" })
                {
                    conditions.Add($"{receiver}.{comparison}(Sql.{quantifier}({query}))");
                    conditions.Add($"ExtendedRowOperations.Compare(right: Sql.{quantifier}({distinct}), left: {receiver}, comparison: ComparisonKind.{comparison})");
                }
            }
            VerifyCases(basis, profiles, $"RowSubquery{degree}", degree, conditions);
        }
    }

    internal static void VerifyCases(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles,
        string fixture, int valueCount, List<string> conditions, string? recordMethod = null, bool directQuery = false)
    {
        var code = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; public static class Cases {\n");
        if (recordMethod is not null) code.AppendLine(recordMethod);
        for (int i = 0; i < conditions.Count; i++)
        {
            string expression = directQuery ? conditions[i] : $"Sql.Select(Sql.One()).Where({conditions[i]})";
            code.AppendLine($"public static Query<int> Make{i}(int[] values) => {expression};");
            code.AppendLine($"public static int Read{i}(int[] values, OrmSession s) => {expression}.FirstOrDefault(s);");
        }
        code.AppendLine("}");
        var source = SourceText.From(code.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: $"{fixture}.cs");
        var compilation = basis.WithAssemblyName(recordMethod is null ? fixture : "Korda.Orm.Query.Tests").AddSyntaxTrees(tree);
        using var image = new MemoryStream();
        var emit = compilation.Emit(image);
        if (!emit.Success) throw new InvalidOperationException(string.Join("\n", emit.Diagnostics));
        image.Position = 0;
        var context = new AssemblyLoadContext(fixture, isCollectible: true);
        try
        {
            var ordinary = context.LoadFromStream(image).GetType("Cases")!;
            var catalog = MethodBindingCatalog.Core;
            var values = Enumerable.Range(1, valueCount).ToArray();
            foreach (var profile in profiles)
            {
                var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                    SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
                if (sites.Length != conditions.Count) throw new InvalidOperationException("The row inventory lost a call.");
                for (int i = 0; i < sites.Length; i++)
                {
                    long firstSlot = Sql.Param("first", SqlTypes.Int32).Id.Value + 1;
                    Query<int> result;
                    try { result = ordinary.GetMethod("Make" + i)!.CreateDelegate<Func<int[], Query<int>>>()(values); }
                    catch (Exception error) when (error is KordaOrmException || error is ArgumentException && error.Data["KordaCode"] is string)
                    {
                        if (sites[i].Plan is not null || sites[i].Diagnostic is not { Code: "ORMPC008" } diagnostic ||
                            diagnostic.Message != error.Message)
                            throw new InvalidOperationException($"{fixture}/{i} changed ordinary query validation: {sites[i].Diagnostic}");
                        continue;
                    }
                    RenderedTemplate<int> rendered;
                    try { rendered = SqlRenderer.Render(result, profile.Profile); }
                    catch (KordaOrmException error)
                    {
                        if (sites[i].Plan is not null || sites[i].Diagnostic?.Message != error.Message)
                            throw new InvalidOperationException($"Row {fixture} {conditions[i]} did not preserve {error.Message} ({sites[i].Diagnostic})");
                        continue;
                    }
                    var plan = sites[i].Plan ?? throw new InvalidOperationException($"{fixture}/{i}/{profile.Name}: {sites[i].Diagnostic}");
                    ScalarExpressionCases.Compare(plan, profile, result);
                    var tokens = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap;
                    if (!tokens.Select(t => (long)t.SourceId).SequenceEqual(rendered.Parameters.Select(p => p.Slot.Value - firstSlot)))
                        throw new InvalidOperationException("The row subquery reordered C# captures and SQL occurrences.");
                }
            }
        }
        finally { context.Unload(); }
    }
}
