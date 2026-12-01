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
            samples.Add((setup, $"Sql.MergeInto(table).Columns({columns}).Key(c1).Values({string.Join(",", ordinals)})"));
        }
        const string mixed = "var table=Table.Define(Sql.Name(\"pairs\")); var id=table.Column(\"id\",SqlTypes.Int32); var tag=table.Column(\"tag\",SqlTypes.Text);";
        foreach (var collection in new [] { "new IField[]{id,tag}", "(System.Collections.Generic.IEnumerable<IField>)new IField[]{id,tag}" })
            foreach (var stage in new [] { $"Sql.MergeInto(table,{collection})", $"Sql.MergeInto(table).Columns({collection})" })
                samples.Add((mixed, stage + ".Key(id).Select(Sql.Select(Sql.Literal(7),Sql.Literal(\"label\",SqlTypes.Text)))"));
        AddStandardMerge(samples);
        VerifyTemplates(basis, profiles, "KeyedTargets", samples, postgresOnly: true);
    }

    internal static void VerifyTemplates(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string name,
        List<(string Setup, string Command)> samples, bool postgresOnly, params (string Source, string Diagnostic)[] negatives) =>
        VerifyTemplates(basis, profiles, name, samples, postgresOnly, false, negatives);

    internal static void VerifyAvailableTemplates(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string name,
        List<(string Setup, string Command)> samples, params (string Source, string Diagnostic)[] negatives) =>
        VerifyTemplates(basis, profiles, name, samples, false, true, negatives);

    private static void VerifyTemplates(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string name,
        List<(string Setup, string Command)> samples, bool postgresOnly, bool allowOrdinaryRejection, (string Source, string Diagnostic)[] negatives)
    {
        var code = string.Join("\n", samples.Select((s,i) =>
            $"static int Q{i}(OrmSession session) {{ {s.Setup} return {s.Command}.Execute(session); }}\n" +
            $"public static Mutation Original{i}() {{ {s.Setup} return {s.Command}; }}"));
        code += string.Join("\n", negatives.Select(n => n.Source));
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class " + name + " {" + code + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath(name + ".cs"));
        var compilation = basis.WithAssemblyName(name + "Oracle").AddSyntaxTrees(tree);
        using var image = new MemoryStream();
        var emission = compilation.Emit(image);
        if (!emission.Success) throw new InvalidOperationException(string.Join("\n", emission.Diagnostics));
        image.Position = 0;
        var original = AssemblyLoadContext.Default.LoadFromStream(image).GetType(name)!;
        var catalog = MethodBindingCatalog.Core;
        var analysis = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (analysis.Length != samples.Count + negatives.Length ||
            !analysis.Skip(samples.Count).Select(s => s.Diagnostic?.Code).SequenceEqual(negatives.Select(n => n.Diagnostic)))
            throw new InvalidOperationException(name + " rejected " + string.Join(",", analysis.Skip(samples.Count).Select(s => s.Diagnostic?.Code)));
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < samples.Count; i++)
        {
            var command = (Mutation)original.GetMethod("Original" + i)!.Invoke(null,null)!;
            var plan = analysis[i].Plan ?? throw new InvalidOperationException(samples[i].Command + ": " + analysis[i].Diagnostic?.Message);
            var templates = plan.Variants.Single().Templates;
            foreach (var profile in profiles)
            {
                if (postgresOnly && profile.Profile.Family != DatabaseFamily.PostgreSql)
                {
                    if (templates.ContainsKey(profile.Name) || !analysis[i].RejectedProfiles.Any(r => r.Candidate.Name == profile.Name))
                        throw new InvalidOperationException(samples[i].Command);
                }
                else
                {
                    try
                    {
                        var ordinary = SqlRenderer.Render(command, profile.Profile);
                        if (!templates.TryGetValue(profile.Name, out var template) || template.TemplateId != ordinary.Id || template.Sql != ordinary.Sql)
                            throw new InvalidOperationException(profile.Name + " " + samples[i].Command);
                    }
                    catch (KordaOrmException failure) when (allowOrdinaryRejection && failure.Code is "KORM-DIALECT-001" or "KORM-DIALECT-004")
                    {
                        if (templates.ContainsKey(profile.Name) || !analysis[i].RejectedProfiles.Any(r =>
                            r.Candidate.Name == profile.Name && r.Reason == failure.Operation))
                            throw new InvalidOperationException(profile.Name + " did not preserve " + failure.Operation + " for " + samples[i].Command);
                    }
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation,plan,out var replacement,out var reason) || replacement is null)
                throw new InvalidOperationException(reason);
            replacements.Add(replacement);
        }
        _ = RewriteVerifier.Apply(compilation,replacements);
    }

    private static void AddStandardMerge(List<(string Setup, string Command)> samples)
    {
        const string setup = """
            var table = Table.Define(Sql.Name("pairs"));
            var source = Table.Define(Sql.Name("incoming"));
            var id = table.Column("id",SqlTypes.Int32); var other=source.Column("id",SqlTypes.Int32);
            var prefix = Sql.With("names","n").As(Sql.Select(Sql.Literal(1)));
            """;
        const string match = "Sql.MergeInto(table).Using(source).On(id.Eq(other))";
        const string empty = ".WhenMatched().ThenDoNothing()";
        for (int degree = 1; degree <= 22; degree++)
        {
            var ordinals = Enumerable.Range(1,degree).ToArray();
            string declarations = setup + string.Join(" ",ordinals.Select(i => $"var c{i}=table.Column(\"c{i}\",SqlTypes.Int32);"));
            string columns = string.Join(",",ordinals.Select(i => "c"+i));
            string values = string.Join(",",ordinals.Select(i => $"Sql.Literal({i})"));
            samples.Add((declarations, match + $".WhenNotMatchedThenInsert({columns}).Values({values})"));
            samples.Add((declarations, match + $".WhenNotMatchedThenInsert({columns}).Values({string.Join(",", ordinals)})"));
            samples.Add((declarations, match + $".WhenNotMatchedByTarget().ThenInsert({columns}).Values({values})"));
        }
        foreach (string cols in new [] { "new IField[]{id}", "(System.Collections.Generic.IEnumerable<IField>)new IField[]{id}" })
        {
            samples.Add((setup, match + $".WhenNotMatchedThenInsert({cols}).Values(new IField[]{{Sql.Literal(2)}})"));
            samples.Add((setup, match + $".WhenNotMatchedByTarget().ThenInsert({cols}).Values(new IField[]{{Sql.Literal(2)}})"));
        }
        samples.Add((setup,"prefix.MergeInto(table).Using(source).On(Sql.True()).WhenMatchedThenDelete()"));
        samples.Add((setup,"Sql.MergeInto(table).Using(source).On(new[]{Sql.True(),Sql.False()})"+empty));
        samples.Add((setup,match + ".WhenNotMatchedByTarget().ThenInsertDefaultValues()"));
        samples.Add((setup,match + ".WhenNotMatchedByTarget().ThenDoNothing()"));
        samples.Add((setup,match + ".WhenNotMatchedBySource().ThenDelete()"));
        samples.Add((setup,match+".WhenMatchedThenUpdate().Set(Sql.Set(id,other))"));
        samples.Add((setup,match+".WhenMatched().ThenUpdate(new[]{Sql.Set(id, other)})"));
        samples.Add((setup,match+".WhenNotMatchedByTarget().ThenInsert().Set(id,other)"));
        samples.Add((setup,match+".WhenNotMatchedThenInsert().Set(new[]{Sql.Set(id,other)})"));
        const string withTag = setup + "var tag=table.Column(\"tag\",SqlTypes.Text);";
        samples.Add((withTag,match+".WhenMatched().ThenUpdate().Set(id,other).Set(tag,Sql.Literal(\"changed\",SqlTypes.Text))"));
        samples.Add((withTag,match+".WhenMatchedThenUpdate().Set(id,other).Set(new[]{Sql.Set(tag,Sql.Literal(\"changed\",SqlTypes.Text))})"));
        foreach (string condition in new [] { "Sql.True()", "Sql.Literal(true)", "Sql.Literal((bool?)null)" })
        {
            samples.Add((setup, "Sql.MergeInto(table).Using(source).On(" + condition + ")" + empty));
            foreach(string predicate in new[]{"And","Or","AndNot","OrNot"})
                samples.Add((setup, match+"."+predicate+"("+condition+")"+empty));
            samples.Add((setup,match+".WhenMatched("+condition+").ThenDoNothing()"));
            samples.Add((setup,match+".WhenNotMatchedByTarget("+condition+").ThenDoNothing()"));
            samples.Add((setup,match+".WhenNotMatchedBySource("+condition+").ThenDelete()"));
            samples.Add((setup,match+".WhenMatched().ThenDelete().Where("+condition+")"));
            samples.Add((setup,match+".WhenMatchedThenUpdate().Set(id,other).DeleteWhere("+condition+")"));
        }
    }
}
