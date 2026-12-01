using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarConversionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, (string Sql, string Id, SqlTypeDescriptor[] Parameters)> Render)>();
        void Add<T>(string source, Field<T> field) => cases.Add((source, profile =>
        {
            var rendered = SqlRenderer.Render(Sql.Select(field), profile);
            return (rendered.Sql, rendered.Id.ToString(), rendered.Parameters.Select(p => p.Type).ToArray());
        }));
        Add("Sql.Value(3).Cast(SqlTypes.Int64)", Sql.Value(3).Cast(SqlTypes.Int64));
        Add("Sql.Cast(target: SqlTypes.Int64, value: Sql.Value(3))", Sql.Cast(target: SqlTypes.Int64, value: Sql.Value(3)));
        Add("Sql.Cast<long>(Sql.Value(3))", Sql.Cast<long>(Sql.Value(3)));
        Add("Sql.Coerce<long>(Sql.Literal(3L))", Sql.Coerce<long>(Sql.Literal(3L)));
        Add("Sql.Coerce(Sql.Value(3), SqlTypes.NullableInt32)", Sql.Coerce(Sql.Value(3), SqlTypes.NullableInt32));
        Add("Sql.Value(3).Nullable()", Sql.Value(3).Nullable());
        Add("Sql.Value(\"x\", SqlTypes.Text).NullableReference()", Sql.Value("x", SqlTypes.Text).NullableReference());
        Add("Sql.Cast<int,long>(7)", Sql.Cast<int,long>(7));
        Add("Sql.Cast(target: Sql.Value(3L), value: 7)", Sql.Cast(target: Sql.Value(3L), value: 7));
        Add("Sql.Cast(7, SqlTypes.Int64)", Sql.Cast(7, SqlTypes.Int64));
        Add("Sql.Cast(Sql.Value(2), Sql.Value(3L))", Sql.Cast(Sql.Value(2), Sql.Value(3L)));
        Add("Sql.Coerce<int,int?>(7)", Sql.Coerce<int,int?>(7));
        Add("Sql.Coerce(7L, Sql.Value(8L))", Sql.Coerce(7L, Sql.Value(8L)));
        Add("Sql.Coerce(7, SqlTypes.NullableInt32)", Sql.Coerce(7, SqlTypes.NullableInt32));
        Add("Sql.Coerce(Sql.Value(7), Sql.Value(8))", Sql.Coerce(Sql.Value(7), Sql.Value(8)));
        Add("Sql.Cast(17, Sql.Value<string>(\"ignored\"))", Sql.Cast(17, Sql.Value<string>("ignored")));
        Add("Sql.TryCast(\"42\", SqlTypes.Text, SqlTypes.NullableInt64)", Sql.TryCast("42", SqlTypes.Text, SqlTypes.NullableInt64));
        Add("Sql.Value(7).Cast(SqlTypes.Int64).GetCastField().AsField(SqlTypes.Int32)", Sql.Value(7).Cast(SqlTypes.Int64).GetCastField().AsField(SqlTypes.Int32));
        Add("Sql.Cast(target: Sql.Value(2).Cast(SqlTypes.Int64).GetCastType(), value: Sql.Value(3))", Sql.Cast(target: Sql.Value(2).Cast(SqlTypes.Int64).GetCastType(), value: Sql.Value(3)));
        Add("Sql.Value(7).Cast(SqlTypes.Int64).WithCastField(Sql.Value(11))", Sql.Value(7).Cast(SqlTypes.Int64).WithCastField(Sql.Value(11)));
        Add("Sql.Value(7).Cast(SqlTypes.Int64).WithCastType(SqlTypes.Int16)", Sql.Value(7).Cast(SqlTypes.Int64).WithCastType(SqlTypes.Int16));
        Add("Sql.Value(3).Nullable().WithCastType(SqlTypes.NullableInt32)", Sql.Value(3).Nullable().WithCastType(SqlTypes.NullableInt32));
        Add("Sql.Value(3).Nullable().WithCastField(Sql.Value(8))", Sql.Value(3).Nullable().WithCastField(Sql.Value(8)));
        Add("Sql.TryCast(Sql.Value(\"42\"), SqlTypes.NullableInt32)", Sql.TryCast(Sql.Value("42"), SqlTypes.NullableInt32));

        var methods = cases.Select((test,i) => $"object Q{i}(OrmSession s) => Sql.Select({test.Source}).First(s);");
        const string negatives = """
            object Narrow(OrmSession s) => Sql.Select(Sql.Coerce(Sql.Value(3).Nullable(), SqlTypes.Int32)).First(s);
            object ChangingDescriptor(OrmSession s, SqlType<long> type) => Sql.Select(Sql.Value(3).Cast(type)).First(s);
            object BrokenWitness(OrmSession s) => Sql.Select(Sql.Cast(value: Sql.One(), target: Sql.Value("x", SqlTypes.Text).Cast(SqlTypes.Int64))).First(s);
            object NonCast(OrmSession s) => Sql.Select(Sql.Value(3).Cast(Sql.One().GetCastType())).First(s);
            object InvalidReplacement(OrmSession s) => Sql.Select(Sql.Value(3).Cast(SqlTypes.Int64).WithCastField(Sql.Value("bad", SqlTypes.Text))).First(s);
            object Erased(OrmSession s, IField field) => Sql.Select(Sql.Cast<int>(field)).First(s);
            """;
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" +
            string.Join("\n", methods) + negatives + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "ScalarConversions.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count + 6 || !sites.Skip(cases.Count).Select(s => s.Diagnostic?.Code)
            .SequenceEqual(["ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC004"]))
            throw new InvalidOperationException("Scalar conversion diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        var required = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [profiles.Single(p => p.Profile.Family == DatabaseFamily.Sqlite)], catalog.Bindings, catalog.Matches, default);
        if (required[cases.Count - 1].Diagnostic?.Code != "ORMPC009" || required[cases.Count - 1].RejectedProfiles.Single().Reason != "cast.try")
            throw new InvalidOperationException("A required SQLite TRY_CAST must retain its dialect diagnostic.");
        foreach (var (site, test) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(test.Source + ": " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var templates = plan.Variants.Single().Templates;
                try
                {
                    var expected = test.Render(profile.Profile);
                    if (!templates.TryGetValue(profile.Name, out var frozen) || expected.Sql != frozen.Sql ||
                        expected.Id != frozen.TemplateId.ToString() || !expected.Parameters.SequenceEqual(frozen.Parameters.Select(p => p.Type)))
                        throw new InvalidOperationException("Conversion template differs for " + profile.Name + ": " + test.Source);
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                {
                    if (templates.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException("Unavailable conversion was admitted for " + profile.Name);
                }
            }
        }
    }
}
