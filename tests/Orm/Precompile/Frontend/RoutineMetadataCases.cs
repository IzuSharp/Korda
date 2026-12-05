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
        var ordinaryInput = Sql.In("input", SqlTypes.Int32);
        var ordinaryInOut = Sql.InOut(Sql.Name("schema", "mixed"), SqlTypes.Int64);
        var ordinaryOutput = Sql.Out("output", SqlTypes.Text);
        var ordinaryGenerated = new RoutineParameterMetadata(null, SqlTypes.Int32.Descriptor, RoutineParameterMode.Input, true, true);
        var ordinaryRoutine = new RoutineMetadata([ordinaryInput.Metadata, ordinaryInOut.Metadata, ordinaryOutput.Metadata], [0, 1], [1], 2);
        (string Expr, object Value)[] cases =
        [
            Case(input + ".Name.Last()", ordinaryInput.Name.Last(), "input"),
            Case("""Sql.In(Sql.Name("schema", "other"), SqlTypes.Int32).Type.IsNumeric()""",
                Sql.In(Sql.Name("schema", "other"), SqlTypes.Int32).Type.IsNumeric(), true),
            Case("""(int)Sql.InOut("arg", SqlTypes.Int64).Mode""", (int)Sql.InOut("arg", SqlTypes.Int64).Mode, (int)RoutineParameterMode.InputOutput),
            Case("""Sql.Out(Sql.Name("schema", "out"), SqlTypes.Text).IsDefaulted""", Sql.Out(Sql.Name("schema", "out"), SqlTypes.Text).IsDefaulted, false),
            Case(inOut + ".IsUnnamed", ordinaryInOut.IsUnnamed, false),
            Case(output + ".Metadata.Name!.Last()", ordinaryOutput.Metadata.Name!.Last(), "output"),
            Case(inOut + ".Metadata.Type.Id.Value", ordinaryInOut.Metadata.Type.Id.Value, "int64"),
            Case($"(int){input}.Metadata.Mode", (int)ordinaryInput.Metadata.Mode, (int)RoutineParameterMode.Input),
            Case(generated + ".IsDefaulted", ordinaryGenerated.IsDefaulted, true),
            Case(generated + ".IsUnnamed", ordinaryGenerated.IsUnnamed, true),
            Case(routine + ".Parameters.Length", ordinaryRoutine.Parameters.Length, 3),
            Case(routine + ".InParameters[1].Name!.Last()", ordinaryRoutine.InParameters[1].Name!.Last(), "mixed"),
            Case($"(int){routine}.OutParameters[0].Mode", (int)ordinaryRoutine.OutParameters[0].Mode, (int)RoutineParameterMode.InputOutput),
            Case(routine + ".ReturnParameter!.Name!.Last()", ordinaryRoutine.ReturnParameter!.Name!.Last(), "output")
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

        cases = [.. cases, Case("retained parameter name", Sql.InOut("local", SqlTypes.Int32).Name.Last(), "local")];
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
                switch (cases[i].Value)
                {
                    case bool b: Compare(Sql.Select(Sql.Literal(b))); break;
                    case int n: Compare(Sql.Select(Sql.Literal(n))); break;
                    case string t: Compare(Sql.Select(Sql.Literal(t))); break;
                    default: throw new InvalidOperationException();
                }

                void Compare<T>(Query<T> query)
                {
                    var expected = SqlRenderer.Render(query, profile.Profile);
                    FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Result, expected.Parameters, expected.ListParameters);
                    if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql ||
                        !actual.Parameters.IsEmpty || !actual.ListParameters.IsEmpty || actual.Result is null ||
                        !actual.Result.Columns.SequenceEqual(expected.Result.Columns) || !actual.Result.Members.SequenceEqual(expected.Result.Members))
                        throw new InvalidOperationException($"Routine metadata differs on {profile.Name} for {cases[i].Expr} ({actual.TemplateId.Value}, expected {expected.Id.Value}).");
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var miss)) throw new InvalidOperationException(miss);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);

        static (string Expr, object Value) Case<T>(string expression, T value, T expected) where T : notnull
        {
            if (!EqualityComparer<T>.Default.Equals(value, expected)) throw new InvalidOperationException(expression);
            return (expression, value);
        }

        static string Keyword(object value) => value switch { bool => "bool", int => "int", string => "string", _ => throw new InvalidOperationException() };
    }
}
