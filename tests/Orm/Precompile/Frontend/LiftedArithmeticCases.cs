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

internal static class LiftedArithmeticCases
{
    private sealed record Operand(string Keyword, IField Field, SlotId Slot);
    private sealed record Example(string Method, string Result, Operand Left, Operand? Right, bool Raw, IField Expected);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var examples = new List<Example>();
        Family("short", SqlTypes.Int16, SqlTypes.NullableInt16, integral: true);
        Family("int", SqlTypes.Int32, SqlTypes.NullableInt32, integral: true);
        Family("long", SqlTypes.Int64, SqlTypes.NullableInt64, integral: true);
        Family("float", SqlTypes.Float32, SqlTypes.NullableFloat32, integral: false);
        Family("double", SqlTypes.Float64, SqlTypes.NullableFloat64, integral: false);
        Family("decimal", SqlTypes.Decimal, SqlTypes.NullableDecimal, integral: false);

        foreach (var batch in examples.Chunk(40))
        {
            var methods = batch.Select((example, i) =>
            {
                string right = example.Right is null ? "" : example.Right.Keyword + " right, ";
                string arguments = example.Right is null ? "Sql.Value(left)" :
                    (example.Raw ? "right: right" : "right: Sql.Value(right)") + ", left: Sql.Value(left)";
                return $"{example.Result} Q{i}({example.Left.Keyword} left, {right}OrmSession session) => " +
                    $"Sql.Select(NumericFields.{example.Method}({arguments})).Single(session);";
            });
            var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Cases {" +
                string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("LiftedArithmetic.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var catalog = MethodBindingCatalog.Core;
            var analyses = FluentFrontend.Analyze(compilation, tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
                [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (analyses.Length != batch.Length) throw new Exception("A numeric overload was not located.");
            var edits = new List<SiteReplacement>();
            foreach (var (site, example) in analyses.Zip(batch))
            {
                foreach (var profile in profiles) Compare(site, profile, example);
                if (site.Plan is { } plan)
                {
                    if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
                    edits.Add(edit);
                }
                else if (site.Diagnostic?.Code != "ORMPC009") throw new Exception(site.Diagnostic?.Message);
            }
            RewriteVerifier.Apply(compilation, edits);
        }

        static Operand Field<T>(string keyword, SqlType<T> type)
        {
            var parameter = Sql.Param("operand", type);
            return new(keyword, Sql.Value(parameter), parameter.Id);
        }

        void Family<T>(string keyword, SqlType<T> type, SqlType<T?> nullable, bool integral) where T : struct
        {
            Operand[] lefts = [Field(keyword, type), Field(keyword + "?", nullable)];
            Operand[] rights = [Field(keyword, type), Field(keyword + "?", nullable)];
            string[] binary = integral ? ["Add", "Subtract", "Multiply", "IntegerDivide", "Modulo"] :
                ["Add", "Subtract", "Multiply", "Divide"];
            foreach (var left in lefts)
            {
                foreach (string unary in new[] { "Negate", "Abs" }) Register(unary, left, null);
                foreach (var right in rights)
                foreach (string name in binary) Register(name, left, right);
            }
        }

        void Register(string name, Operand left, Operand? right)
        {
            object[] fields = right is null ? [left.Field] : [left.Field, right.Field];
            var ordinary = typeof(NumericFields).GetMethod(name, [.. fields.Select(f => f.GetType())])
                ?? throw new Exception("The expected numeric overload is absent: " + name);
            var expected = (IField)ordinary.Invoke(null, fields)!;
            string result = expected switch
            {
                Field<long> => "long", Field<long?> => "long?", Field<double> => "double", Field<double?> => "double?",
                Field<decimal> => "decimal", Field<decimal?> => "decimal?", _ => throw new Exception("Unexpected promotion.")
            };
            examples.Add(new(name, result, left, right, false, expected));
            if (right is not null) examples.Add(new(name, result, left, right, true, expected));
        }
    }

    private static void Compare(FrontendSite site, ProfileCandidate profile, Example example)
    {
        try
        {
            switch (example.Expected)
            {
                case Field<long> f: Check(f); break;
                case Field<long?> f: Check(f); break;
                case Field<double> f: Check(f); break;
                case Field<double?> f: Check(f); break;
                case Field<decimal> f: Check(f); break;
                case Field<decimal?> f: Check(f); break;
            }
        }
        catch (KordaOrmException e) when (e.Code is "KORM-TYPE-004" or "KORM-DIALECT-001")
        {
            if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == e.Operation))
                throw new Exception($"The compiled {example.Method} lost the ordinary refusal on {profile.Name}.", e);
        }

        void Check<T>(Field<T> field)
        {
            var plan = site.Plan ?? throw new Exception($"{example.Method}({example.Left.Keyword}, {example.Right?.Keyword}): {site.Diagnostic?.Message}");
            var query = Sql.Select(field);
            var expected = SqlRenderer.Render(query, profile.Profile);
            ScalarExpressionCases.Compare(plan, profile, query);
            var layout = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)];
            var sources = layout.OccurrenceTokenMap.Select(m => plan.Captures[m.SourceId].Expression.Syntax.ToString());
            if (!expected.Parameters.Select(p => p.Slot == example.Left.Slot ? "left" : "right").SequenceEqual(sources))
                throw new Exception("The arithmetic bind order differs from the ordinary field order.");
        }
    }
}
