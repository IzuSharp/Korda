using System.Collections.Immutable;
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

internal static class RoutineMetadataCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string input = """Sql.In("input", SqlTypes.Int32)""";
        const string inOut = """Sql.InOut(Sql.Name("schema", "mixed"), SqlTypes.Int64)""";
        const string output = """Sql.Out("output", SqlTypes.Text)""";
        const string generated = """new RoutineParameterMetadata(null, SqlTypes.Int32.Descriptor, RoutineParameterMode.Input, true, true)""";
        const string routine = $"new RoutineMetadata([{input}.Metadata, {inOut}.Metadata, {output}.Metadata], [0, 1], [1], 2)";
        (string Expr, object Value)[] cases =
        [
            (input + ".Name.Last()", "input"),
            ("""Sql.In(Sql.Name("schema", "other"), SqlTypes.Int32).Type.IsNumeric()""", true),
            ("""(int)Sql.InOut("arg", SqlTypes.Int64).Mode""", (int)RoutineParameterMode.InputOutput),
            ("""Sql.Out(Sql.Name("schema", "out"), SqlTypes.Text).IsDefaulted""", false),
            (inOut + ".IsUnnamed", false),
            (output + ".Metadata.Name!.Last()", "output"),
            (inOut + ".Metadata.Type.Id.Value", "int64"),
            ($"(int){input}.Metadata.Mode", (int)RoutineParameterMode.Input),
            (generated + ".IsDefaulted", true),
            (generated + ".IsUnnamed", true),
            (routine + ".Parameters.Length", 3),
            (routine + ".InParameters[1].Name!.Last()", "mixed"),
            ($"(int){routine}.OutParameters[0].Mode", (int)RoutineParameterMode.InputOutput),
            (routine + ".ReturnParameter!.Name!.Last()", "output")
        ];
        string source = "#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class App {\n" +
            string.Join('\n', cases.Select((c, i) => $"{Keyword(c.Value)} R{i}(OrmSession s) => Sql.Select(Sql.Literal({c.Expr})).Single(s);")) +
            """
                string Local(OrmSession s)
                {
                    var arg = Sql.InOut("local", SqlTypes.Int32);
                    return Sql.Select(Sql.Literal(arg.Name.Last())).Single(s);
                }
                bool Dynamic(string name, OrmSession s) => Sql.Select(Sql.Literal(Sql.In(name, SqlTypes.Int32).IsUnnamed)).Single(s);
                int Invalid(OrmSession s) => Sql.Select(Sql.Literal(new RoutineMetadata([Sql.In("x", SqlTypes.Int32).Metadata], [3], [], null).Parameters.Length)).Single(s);
                bool Stored(RoutineParameter<int> arg, OrmSession s) => Sql.Select(Sql.Literal(arg.IsDefaulted)).Single(s);
                bool Reassigned(OrmSession s)
                {
                    var arg = Sql.In("first", SqlTypes.Int32);
                    arg = Sql.Out("second", SqlTypes.Int32);
                    return Sql.Select(Sql.Literal(arg.IsDefaulted)).Single(s);
                }
                int Spread(RoutineParameterMetadata[] items, OrmSession s)
                    => Sql.Select(Sql.Literal(new RoutineMetadata([.. items], [], [], null).Parameters.Length)).Single(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RoutineMetadata.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);

        cases = [.. cases, ("retained parameter name", "local")];
        if (sites.Length != cases.Length + 5 || !sites.Skip(cases.Length).Select(s => s.Diagnostic?.Code)
                .SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC004"]))
            throw new InvalidOperationException("Unexpected routine diagnostics: " + string.Join(", ", sites.Select(s => s.Diagnostic?.Code ?? "compiled")));
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < cases.Length; i++)
        {
            var plan = sites[i].Plan ?? throw new InvalidOperationException($"{cases[i].Expr}: {sites[i].Diagnostic?.Message}");
            foreach (var profile in profiles)
            {
                var actual = plan.Variants.Single().Templates[profile.Name];
                string expected = cases[i].Value switch
                {
                    bool b => SqlRenderer.Render(Sql.Select(Sql.Literal(b)), profile.Profile).Sql,
                    int n => SqlRenderer.Render(Sql.Select(Sql.Literal(n)), profile.Profile).Sql,
                    string t => SqlRenderer.Render(Sql.Select(Sql.Literal(t)), profile.Profile).Sql,
                    _ => throw new InvalidOperationException()
                };
                if (!actual.Parameters.IsEmpty || actual.Sql != expected) throw new InvalidOperationException(cases[i].Expr + " " + actual.Sql);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var miss)) throw new InvalidOperationException(miss);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);

        static string Keyword(object value) => value switch { bool => "bool", int => "int", string => "string", _ => throw new InvalidOperationException() };
    }
}
