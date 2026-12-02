using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class RowOperandReadCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; using System.Collections.Generic; public class Calls {\n");
        var fields = "new IField[] { Sql.Value(left), Sql.Value(right) }";
        var operands = new List<string>
        {
            "Sql.Row(Sql.Value(left), Sql.Value(right)).IsNull().GetNullTestRow()",
            "Sql.Row(Sql.Value(left), Sql.Value(right)).IsNotNull().GetNullTestRow()"
        };
        foreach (var name in new[] { "MultisetAgg", "MultisetAggDistinct" })
            foreach (var args in new[] { "Sql.Value(left), Sql.Value(right)", fields, "(IEnumerable<IField>)" + fields })
                operands.Add($"Sql.{name}({args}).GetRow()");
        operands.Add("Sql.Multiset(Sql.Select(Sql.Value(left), Sql.Value(right)).Where(Sql.False())).GetMultisetSource().Fields");
        operands.Add("Sql.RowField(Sql.Row(Sql.Value(left), Sql.Value(right))).GetRow()");
        operands.Add("Sql.RowField(Sql.Row(new IField[] { Sql.Value(left), Sql.Value(right) })).GetRow()");
        for (int i = 0; i < operands.Count; i++)
            source.AppendLine($"int Good{i}(int left, int right, OrmSession s) => Sql.Select({operands[i]}.Field({i % 2}, SqlTypes.Int32)).Single(s);");
        source.AppendLine($"int Outside(int left, int right, OrmSession s) => Sql.Select({operands[1]}.Field(2, SqlTypes.Int32)).Single(s);");
        source.AppendLine($"string Wrong(int left, int right, OrmSession s) => Sql.Select({operands[2]}.Field(0, SqlTypes.Text)).Single(s);");
        source.AppendLine($"int Unknown(int i, int left, int right, OrmSession s) => Sql.Select({operands[3]}.Field(i, SqlTypes.Int32)).Single(s);");
        source.AppendLine($"int Opaque(SqlType<int> t, int left, int right, OrmSession s) => Sql.Select({operands[4]}.Field(0, t)).Single(s);");
        source.AppendLine("int Source(SqlRowOperand row, OrmSession s) => Sql.Select(row.Field(0, SqlTypes.Int32)).Single(s); }");
        var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "RowOperands.cs");
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != operands.Count + 5 ||
            !sites.Skip(operands.Count).Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC003"]))
            throw new InvalidOperationException("Row model access lost a bound, exact descriptor or ownership diagnostic.");
        for (int i = 0; i < operands.Count; i++)
        {
            var plan = sites[i].Plan ?? throw new InvalidOperationException(sites[i].Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var template = plan.Variants.Single().Templates[profile.Name];
                var ordinary = SqlRenderer.Render(Sql.Select(Sql.Value(i % 2 == 0 ? 13 : 17)), profile.Profile);
                if (plan.Captures.Length != 2 || template.TemplateId != ordinary.Id || template.Sql != ordinary.Sql ||
                    plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap is not [{ SourceId: var id }] || id != i % 2)
                    throw new InvalidOperationException("Selecting a row-model expression changed the captured source or physical parameter layout.");
            }
        }
    }
}
