using System.Collections.Immutable;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class NestedProjectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; using System.Collections.Immutable;\n");
        var queries = new List<string>();
        for (int degree = 1; degree <= 22; degree++)
        {
            string row = "Row<" + string.Join(", ", Enumerable.Repeat("int", degree)) + ">";
            source.AppendLine($"public sealed record Batch{degree}([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<{row}> Items);");
            // Named arguments evaluate from right to left here, while the SQL row retains its declared field order.
            var fields = string.Join(", ", Enumerable.Range(1, degree).Reverse().Select(i => $"f{i}: Sql.Value(values[{i - 1}])"));
            foreach (var aggregate in new[] { "MultisetAgg", "MultisetAggDistinct" })
                queries.Add($"Sql.Select(Sql.Project<Batch{degree}>(Sql.{aggregate}({fields}).As(\"Items\")))");
        }
        source.AppendLine("public static class NestedCases {");
        for (int i = 0; i < queries.Count; i++)
        {
            string query = queries[i];
            source.AppendLine($"public static object Read{i}(int[] values, OrmSession s) => {query}.Single(s);");
            source.AppendLine($"public static (TemplateId, string, ResultShape, ImmutableArray<ParameterOccurrence>) Make{i}(int[] values, SqlProfile p) {{");
            source.AppendLine($"var t = SqlRenderer.Render({query}, p); return (t.Id, t.Sql, t.Result, t.Parameters); }}");
        }
        source.AppendLine("}");
        var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "NestedProjection.cs");
        var compilation = basis.WithAssemblyName("NestedProjection").AddSyntaxTrees(tree);
        using var image = new MemoryStream();
        var emit = compilation.Emit(image);
        if (!emit.Success) throw new InvalidOperationException(string.Join("\n", emit.Diagnostics));
        image.Position = 0;
        var context = new AssemblyLoadContext(nameof(NestedProjectionCases), isCollectible: true);
        try
        {
            var runtime = context.LoadFromStream(image).GetType("NestedCases")!;
            var catalog = MethodBindingCatalog.Core;
            var values = Enumerable.Range(1, 22).ToArray();
            foreach (var profile in profiles)
            {
                var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                    SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
                if (sites.Length != queries.Count) throw new InvalidOperationException("The fixed collection overload inventory changed.");
                for (int i = 0; i < sites.Length; i++)
                {
                    var ordinary = runtime.GetMethod("Make" + i)!.CreateDelegate<Func<int[], SqlProfile,
                        (TemplateId, string, ResultShape, ImmutableArray<ParameterOccurrence>)>>();
                    long firstSlot = Sql.Param("before", SqlTypes.Int32).Id.Value + 1;
                    (TemplateId id, string sql, ResultShape result, ImmutableArray<ParameterOccurrence> parameters) expected;
                    try { expected = ordinary(values, profile.Profile); }
                    catch (KordaOrmException failure)
                    {
                        if (sites[i].Plan is not null || sites[i].Diagnostic?.Message != failure.Message)
                            throw new InvalidOperationException($"Nested degree {i / 2 + 1}/{profile.Name} changed {failure.Message}.");
                        continue;
                    }
                    var plan = sites[i].Plan ?? throw new InvalidOperationException($"{profile.Name}/{queries[i]}: {sites[i].Diagnostic}");
                    var actual = plan.Variants.Single().Templates[profile.Name];
                    var nested = actual.Result?.Members.Single().Nested;
                    var expectedNested = expected.result.Members.Single().Nested!;
                    if (actual.TemplateId != expected.id || actual.Sql != expected.sql || nested is null ||
                        !actual.Result!.Columns.SequenceEqual(expected.result.Columns) ||
                        nested.Id != expectedNested.Id || nested.MappingId != expectedNested.MappingId || nested.Budget != expectedNested.Budget ||
                        !nested.RowColumns.SequenceEqual(expectedNested.RowColumns) || !nested.RowMembers.SequenceEqual(expectedNested.RowMembers) ||
                        !nested.JsonMembers.SequenceEqual(expectedNested.JsonMembers) || nested.RowColumns.Length != i / 2 + 1 ||
                        !plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap.Select(t => (long)t.SourceId)
                            .SequenceEqual(expected.parameters.Select(p => p.Slot.Value - firstSlot)))
                        throw new InvalidOperationException($"Nested degree {i / 2 + 1}/{profile.Name} changed the ordinary typed layout or capture order.");
                }
            }
        }
        finally { context.Unload(); }
    }
}
