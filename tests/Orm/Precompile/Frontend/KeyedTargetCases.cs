using System.Collections.Immutable;
using System.Runtime.Loader;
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

internal static class KeyedTargetCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var samples = new List<(string Setup, string Command)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            var ordinals = Enumerable.Range(1, degree).ToArray();
            string setup = "var table = Table.Define(Sql.Name(\"pairs\"));" + string.Join(" ", ordinals.Select(i =>
                $"var c{i}=table.Column(\"c{i}\",SqlTypes.Int32);"));
            string columns = string.Join(",", ordinals.Select(i => "c" + i));
            string values = string.Join(",", ordinals.Select(i => $"Sql.Literal({i})"));
            samples.Add((setup, $"Sql.MergeInto(table,{columns}).Key(c1).Values({values})"));
            samples.Add((setup, $"Sql.MergeInto(table).Columns({columns}).Key(c1).Values({values})"));
        }
        const string mixed = "var table=Table.Define(Sql.Name(\"pairs\")); var id=table.Column(\"id\",SqlTypes.Int32); var tag=table.Column(\"tag\",SqlTypes.Text);";
        foreach (var collection in new [] { "new IField[]{id,tag}", "(System.Collections.Generic.IEnumerable<IField>)new IField[]{id,tag}" })
            foreach (var stage in new [] { $"Sql.MergeInto(table,{collection})", $"Sql.MergeInto(table).Columns({collection})" })
                samples.Add((mixed, stage + ".Key(id).Select(Sql.Select(Sql.Literal(7),Sql.Literal(\"label\",SqlTypes.Text)))"));
        var code = string.Join("\n", samples.Select((s,i) =>
            $"static int Q{i}(OrmSession session) {{ {s.Setup} return {s.Command}.Execute(session); }}\n" +
            $"public static KeyedMerge Original{i}() {{ {s.Setup} return {s.Command}; }}"));
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class KeyedTargets {" + code + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("KeyedTargets.cs"));
        var compilation = basis.WithAssemblyName("KeyedTargetOracle").AddSyntaxTrees(tree);
        using var image = new MemoryStream();
        var emission = compilation.Emit(image);
        if (!emission.Success) throw new InvalidOperationException(string.Join("\n", emission.Diagnostics));
        image.Position = 0;
        var original = AssemblyLoadContext.Default.LoadFromStream(image).GetType("KeyedTargets")!;
        var catalog = MethodBindingCatalog.Core;
        var analysis = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (analysis.Length != samples.Count) throw new InvalidOperationException("A keyed target overload was omitted.");
        var replacements = new List<SiteReplacement>();
        var postgres = profiles.Single(p => p.Profile.Family == DatabaseFamily.PostgreSql);
        for (int i = 0; i < samples.Count; i++)
        {
            var command = (KeyedMerge)original.GetMethod("Original" + i)!.Invoke(null,null)!;
            var plan = analysis[i].Plan ?? throw new InvalidOperationException(samples[i].Command + ": " + analysis[i].Diagnostic?.Message);
            var actual = plan.Variants.Single().Templates.Single();
            if (actual.Key != postgres.Name || actual.Value.TemplateId != SqlRenderer.Render(command,postgres.Profile).Id ||
                analysis[i].RejectedProfiles.Length != 3) throw new InvalidOperationException(samples[i].Command);
            if (!CompiledSiteEmitter.TryEmit(compilation,plan,out var replacement,out var reason) || replacement is null)
                throw new InvalidOperationException(reason);
            replacements.Add(replacement);
        }
        _ = RewriteVerifier.Apply(compilation,replacements);
    }
}
