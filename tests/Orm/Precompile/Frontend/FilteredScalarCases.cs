using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class FilteredScalarCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var pairs = new (string Method, Func<Field<int>, Field<int>, Condition> Compare)[]
        {
            ("Eq", FieldOperations.Eq), ("Ne", FieldOperations.Ne), ("Lt", FieldOperations.Lt),
            ("Le", FieldOperations.Le), ("Gt", FieldOperations.Gt), ("Ge", FieldOperations.Ge)
        };
        var methods = new StringBuilder();
        foreach (var (name, _) in pairs)
            foreach (bool raw in new[] { false, true })
            {
                var right = raw ? "n" : "Sql.Value(n)";
                methods.AppendLine($"int {name}{raw}(int n, OrmSession s) => QueryOperations.Where(condition: FieldOperations.{name}(" +
                    $"right: {right}, left: Sql.Value(n)), query: Sql.Select(Sql.Value(n))).FirstOrDefault(s);");
            }
        string source = $$"""
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App
            {
                {{methods}}
                long Truth(OrmSession s) => Sql.Select(Sql.Two().Add(1)).Where(Sql.False().Or(Sql.Unknown()).Not().And(Sql.True())).SingleOrDefault(s);
                int Overwrite(int n, OrmSession s) => Sql.Select(Sql.One()).Where(Sql.One().Eq(n)).Where(Sql.True()).First(s);
                int Escape(Condition c, OrmSession s) => Sql.Select(Sql.One()).Where(c).First(s);
                int Handle(Param<int> p, OrmSession s) => Sql.Select(Sql.One()).Where(Sql.One().Eq(p)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Predicates.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 16 || sites[14].Diagnostic?.Code != "ORMPC003" ||
            sites[15].Diagnostic?.Code != "ORMPC012" || sites[15].Plan is not null)
            throw new InvalidOperationException("An escaped predicate or an external parameter without an explicit binding boundary changed classification: " +
                string.Join(", ", sites.Skip(14).Select(site => site.Diagnostic?.Code)));
        for (int i = 0; i < 14; i++)
        {
            var plan = sites[i].Plan ?? throw new InvalidOperationException(sites[i].Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                if (i == 13)
                {
                    ScalarExpressionCases.Compare(plan, profile, Sql.Select(Sql.One()).Where(Sql.One().Eq(9)).Where(Sql.True()));
                    if (plan.Captures.Length != 1 || !plan.Variants.Single().UsedCaptureOrdinals.IsEmpty)
                        throw new InvalidOperationException("A replaced WHERE must evaluate its old capture without binding it.");
                }
                else if (i == 12)
                    ScalarExpressionCases.Compare(plan, profile, Sql.Select(Sql.Two().Add(1)).Where(Sql.False().Or(Sql.Unknown()).Not().And(Sql.True())));
                else
                {
                    var right = Sql.Param<int>();
                    var left = Sql.Param<int>();
                    var field = Sql.Param<int>();
                    var q = QueryOperations.Where(condition: pairs[i / 2].Compare(Sql.Value(left), Sql.Value(right)),
                        query: Sql.Select(Sql.Value(field)));
                    ScalarExpressionCases.Compare(plan, profile, q);
                    var map = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap;
                    bool raw = i % 2 == 1;
                    var comparison = plan.ScalarExpression!.Operands[1].Binding;
                    if (comparison.ParameterRoles[1].Role != (raw ? ArgumentRole.RuntimeValue : ArgumentRole.SqlChild))
                        throw new Exception("A comparison binding assigned the wrong RHS role.");
                    // Field arguments capture as evaluated. A raw RHS is read first, then captured at comparison method entry.
                    var expected = SqlRenderer.Render(q, profile.Profile).Parameters.Select(p =>
                        p.Slot == field.Id ? 2 : p.Slot == left.Id ? (raw ? 0 : 1) : p.Slot == right.Id ? (raw ? 1 : 0) : -1);
                    if (!map.Select(o => o.SourceId).SequenceEqual(expected)) throw new Exception("WHERE occurrence provenance changed.");
                }
            }
        }
    }
}
