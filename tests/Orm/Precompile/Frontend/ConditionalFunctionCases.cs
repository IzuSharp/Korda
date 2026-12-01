using System.Collections.Immutable;
using System.Text;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ConditionalFunctionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, (string Sql, string Id, SqlTypeDescriptor[] Parameters)> Render)>();
        void Add<T>(Field<T> field, [CallerArgumentExpression(nameof(field))] string source = "") => cases.Add((source, profile =>
        {
            var rendered = SqlRenderer.Render(Sql.Select(field), profile);
            return (rendered.Sql, rendered.Id.ToString(), rendered.Parameters.Select(p => p.Type).ToArray());
        }));
        Add(Sql.Coalesce(new Field<int?>[] { Sql.Value((int?)null), Sql.Value((int?)7), Sql.Value((int?)9) }));
        Add(Sql.Coalesce(rest: new[]{Sql.Value(3)}, second: Sql.Value(2), first: Sql.Value(1)));
        Add(Sql.Value((int?)null).Coalesce(Sql.Value((int?)8), Sql.Value((int?)9)));
        Add(Sql.Value((int?)null).Coalesce(Sql.Value(12)));
        Add(Sql.Value<string?>((string?)null).CoalesceReference(Sql.Literal("fallback",SqlTypes.Text)));
        Add(Sql.Decode(Sql.Value((int?)null),Sql.Value((int?)null),Sql.Value(24)));
        Add(Sql.Decode(fallback: Sql.Value(4), result: Sql.Value(8), search: Sql.Literal(2), value: Sql.Literal(2)));
        Add(Sql.DecodeReference(Sql.Value(2),Sql.Value(3),Sql.Literal("match",SqlTypes.Text)));
        Add(Sql.Choose(Sql.Value(2), Sql.Value(3), Sql.Value(5)));
        Add(Sql.ChooseReference(Sql.Value(0), Sql.Literal("a", SqlTypes.Text)));
        Add(Sql.Choose<int, int?>(Sql.Value(6), SqlTypes.NullableInt32, Sql.Value(3), Sql.Value(9)));
        Add(Sql.Choose<int, int?>(Sql.Value(2), SqlTypes.NullableInt32, new Field<int>[] {}));
        Add(Sql.Choose<int, int?>(choices: new[] { Sql.Value(8) }, nullableResult: SqlTypes.NullableInt32, index: 1));
        Add(Sql.Decode(Sql.Value(2), Sql.Value(1), Sql.Value(10), new IField[] { Sql.Value(2), Sql.Value(20) }));
        Add(Sql.Value(0).Decode(Sql.Value(1), Sql.Value(10), Sql.Value(2), Sql.Value(20), Sql.Value(30)));
        Add(Sql.DecodeReference(Sql.Value(3), Sql.Value(2), Sql.Value("yes", SqlTypes.Text), new IField[] {}));
        Add(Sql.Value(3).DecodeReference(Sql.Value(2), Sql.Value("yes", SqlTypes.Text), Sql.Value("no", SqlTypes.Text)));
        Add(Sql.Value((int?)null).Coalesce(4));
        Add(Sql.Value<string?>((string?)null).CoalesceReference("fallback"));
        Add(Sql.Value(3).Coalesce(4, 5, 6));
        Add(Sql.Coalesce(type: SqlTypes.NullableInt32, rest: new int?[] { 8 }, second: (int?)6, first: null));
        Add(Sql.Value(7).Greatest(3, 9));
        Add(Sql.Greatest(SqlTypes.Int64, 2L, 7L, 6L));
        Add(Sql.Value(3).Least());
        Add(Sql.Least(SqlTypes.NullableText, "r", "p", null));
        Add(Sql.FirstNonNull<string?>(null, "other", null));
        Add(Sql.IfNull(Sql.ChooseReference(Sql.Zero(), Sql.Value("unused", SqlTypes.Text)), "ok"));
        Add(Sql.Field(Sql.Value(2).Eq(Sql.Greatest(Sql.Value(1), Sql.Value(2)))));
        Add(Sql.Greatest(Sql.Value(7)));
        Add(Sql.Greatest(Sql.Value(7), Sql.Value(11), Sql.Value(9)));
        Add(Sql.Least(Sql.Literal("z",SqlTypes.Text), new[]{Sql.Literal("a",SqlTypes.Text),Sql.Literal("m",SqlTypes.Text)}));
        Add(Sql.FirstNonNull(Sql.Value((int?)null), Sql.Value((int?)12)));
        Add(Sql.FirstNonNull(Sql.Value(6)));
        Add(Sql.Nvl(Sql.Value(1), Sql.Value(2)).WithNvlDefault(Sql.Value(3)).GetNvlDefault().AsField(SqlTypes.Int32));
        Add(Sql.Nvl(Sql.Value(1), Sql.Value(2)).WithNullFunctionValue(Sql.Value(3)).GetNullFunctionValue().AsField(SqlTypes.Int32));
        Add(Sql.One().NullIf(Sql.Two()).WithNullIfOther(Sql.Value(3)).GetNullIfOther().AsField(SqlTypes.Int32));
        Add(Sql.Iif(Sql.Unknown(), Sql.Value(1), Sql.Value(2)).WithIfTrue(Sql.Value(3)).GetIfTrue().AsField(SqlTypes.Int32));
        Add(Sql.Iif(Sql.Unknown(), Sql.Value(1), Sql.Value(2)).WithIfFalse(Sql.Value(3)).GetIfFalse().AsField(SqlTypes.Int32));
        Add(Sql.Field(Sql.Iif(Sql.False(), Sql.One(), Sql.Two()).WithIfCondition(Sql.True()).GetIfCondition()));
        Add(Sql.Nvl2(Sql.One(), Sql.Two(), Sql.One()).WithNvl2Value(Sql.Two()).GetNvl2Value().AsField(SqlTypes.Int32));
        Add(Sql.Case(Sql.One()).When<int>(Sql.One(), Sql.Two()).Else(Sql.One()).WithCaseValue(Sql.Two()).GetCaseValue().AsField(SqlTypes.Int32));
        Add(Sql.Iif(Sql.False(), Sql.One(), Sql.Two()).WithCaseElse(Sql.Value(8)).GetCaseElse()!.AsField(SqlTypes.Int32));
        Add(Sql.Iif(Sql.False(), Sql.Value((int?)1), Sql.Value((int?)2)).WithCaseElse(null));
        Add(Sql.If<int>(Sql.Unknown(), 3, 3, SqlTypes.Int32));
        Add(Sql.If<int>(Sql.Unknown(), 3, Sql.Value(3)));
        Add(Sql.If<int>(Sql.Unknown(), Sql.Value(3), 3));
        Add(Sql.If<int>(Sql.Unknown(), Sql.Value(3), Sql.Value(3)));
        Add(Sql.IfNull<int>(3, 3, SqlTypes.Int32));
        Add(Sql.IfNull<int>(3, Sql.Value(3)));
        Add(Sql.IfNull<int>(Sql.Value(3), 3));
        Add(Sql.IfNull<int>(Sql.Value(3), Sql.Value(3)));
        Add(Sql.Iif<int>(Sql.Unknown(), 3, 3, SqlTypes.Int32));
        Add(Sql.Iif<int>(Sql.Unknown(), 3, Sql.Value(3)));
        Add(Sql.Iif<int>(Sql.Unknown(), Sql.Value(3), 3));
        Add(Sql.Iif<int>(Sql.Unknown(), Sql.Value(3), Sql.Value(3)));
        Add(Sql.IsNull<int>(3, 3, SqlTypes.Int32));
        Add(Sql.IsNull<int>(3, Sql.Value(3)));
        Add(Sql.IsNull<int>(Sql.Value(3), 3));
        Add(Sql.IsNull<int>(Sql.Value(3), Sql.Value(3)));
        Add(FieldOperations.NullIf<int>(Sql.Value(3), 3));
        Add(FieldOperations.NullIf<int>(Sql.Value(3), Sql.Value(3)));
        Add(FieldOperations.NullIf<int>(Sql.Value((int?)3), Sql.Value((int?)3)));
        Add(FieldOperations.NullIf<int>(Sql.Value((int?)3), (int?)3));
        Add(FieldOperations.NullIfReference<string?>(Sql.Value<string?>("s"), "s"));
        Add(FieldOperations.NullIfReference<string?>(Sql.Value<string?>("s"), Sql.Value<string?>("s")));
        Add(Sql.NullIf<int>(3, 3));
        Add(Sql.NullIf<int>(3, Sql.Value(3)));
        Add(Sql.NullIfReference<string?>("s", "s"));
        Add(Sql.NullIfReference<string?>("s", Sql.Value<string?>("s")));
        Add(Sql.Nvl<int>(3, 3, SqlTypes.Int32));
        Add(Sql.Nvl<int>(3, Sql.Value(3)));
        Add(Sql.Nvl<int>(Sql.Value(3), 3));
        Add(Sql.Nvl<int>(Sql.Value(3), Sql.Value(3)));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), 3, 3, SqlTypes.Int32));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), 3, Sql.Value(3)));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), Sql.Value(3), 3));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), Sql.Value(3), Sql.Value(3)));
        Add(Sql.Nvl(Sql.Value<string>("s"), Sql.Value("t", SqlTypes.Text)));
        Add(Sql.If(Sql.True(), Sql.Value<string?>("s"), Sql.Value<string?>("t")));
        Add(Sql.Nvl2(Sql.Literal(false), Sql.Value(1L), 11L));
        Add(Sql.IfNull(Sql.Value(3m), 7m));
        Add(Sql.If(Sql.True(), Sql.Value(true), false));

        Add(Sql.Value((int?)int.MinValue));
        Add(Sql.Literal((int?)null));
        Add(Sql.Value((long?)long.MaxValue));
        Add(Sql.Literal((long?)-1L));
        Add(Sql.Value((double?)2.25));
        Add(Sql.Literal((double?)null));
        Add(Sql.Value((decimal?)decimal.MinValue));
        Add(Sql.Literal((decimal?)3.50m));

        var methods = cases.Select((test,i) => $"object Q{i}(OrmSession s) => Sql.Select({test.Source}).First(s);");
        const string negatives = """
            object Mismatched(OrmSession s) => Sql.Select(Sql.If(Sql.Unknown(), Sql.Value("v", SqlTypes.Text), Sql.Value<string?>("b"))).First(s);
            object WrongNullModel(OrmSession s) => Sql.Select(Sql.Nvl(Sql.One(), Sql.Two()).GetNullIfOther().AsField(SqlTypes.Int32)).First(s);
            object WrongCaseModel(OrmSession s) => Sql.Select(Sql.One().WithIfTrue(Sql.Two())).First(s);
            object UnknownList(OrmSession s, Field<int>[] fields) => Sql.Select(Sql.Coalesce(fields)).First(s);
            object TooShort(OrmSession s) => Sql.Select(Sql.Coalesce<int>(new[]{Sql.One()})).First(s);
            object ChooseType(OrmSession s, SqlType<int?> type) => Sql.Select(Sql.Choose<int, int?>(Sql.Value(3), type, Sql.One())).First(s);
            object ChooseNonNull(OrmSession s) => Sql.Select(Sql.Choose<int, int>(Sql.One(), SqlTypes.Int32, Sql.One())).First(s);
            object DecodeTail(OrmSession s) => Sql.Select(Sql.Decode(Sql.One(), Sql.One(), Sql.One(), new IField[] { Sql.Value("bad", SqlTypes.Text) })).First(s);
            object UnknownRawList(OrmSession s, int[] a) => Sql.Select(Sql.Greatest(SqlTypes.Int32, 3, a)).First(s);
            object UnknownRawType(OrmSession s, SqlType<string> type) => Sql.Select(Sql.Least(type, "a", "b")).First(s);
            object UnknownType(OrmSession s, SqlType<int> type) => Sql.Select(Sql.Iif(Sql.True(), 1, 2, type)).First(s);
            """;
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" +
            string.Join("\n", methods) + negatives + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("ConditionalFunctions.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count + 11 || !sites.Skip(cases.Count).Select(site => site.Diagnostic?.Code)
            .SequenceEqual(["ORMPC008", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC004"]))
            throw new InvalidOperationException("Unexpected conditional diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        var replacements = new List<SiteReplacement>();
        foreach (var (site, test) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(test.Source + ": " + site.Diagnostic?.Message);
            if (plan.ScalarExpression is { } scalar && ConditionalFieldRecipe.Matches(scalar.Binding) || test.Source.Contains(".Get", StringComparison.Ordinal) || test.Source.Contains(".WithCaseElse(null)", StringComparison.Ordinal))
            {
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var errorText) || replacement is null)
                    throw new InvalidOperationException(test.Source + ": " + errorText);
                replacements.Add(replacement);
            }
            foreach (var profile in profiles)
            {
                var templates = plan.Variants.Single().Templates;
                try
                {
                    var expected = test.Render(profile.Profile);
                    if (!templates.TryGetValue(profile.Name, out var frozen) || expected.Sql != frozen.Sql ||
                        expected.Id != frozen.TemplateId.ToString() || !expected.Parameters.SequenceEqual(frozen.Parameters.Select(p => p.Type)))
                        throw new InvalidOperationException("Conditional function template differs for " + profile.Name + ": " + test.Source);
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                {
                    if (templates.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException("Unavailable conditional was admitted for " + profile.Name);
                }
            }
        }
        _ = RewriteVerifier.Apply(compilation, replacements);
    }
}
