using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralJoinCases
{
    internal static void VerifyGrouping(CSharpCompilation compilation, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class DynamicGrouping
            {
                int RuntimeKeys(IReadOnlyCollection<IGroupField> keys, OrmSession s) =>
                    GroupingOperations.GroupBy(Sql.Select(Sql.One()), keys).First(s);
                int RuntimeSets(IField[][] sets, OrmSession s) =>
                    GroupingOperations.GroupBy(Sql.Select(Sql.One()), new IGroupField[] { Sql.GroupingSets(sets) }).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DynamicGrouping.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2 || sites.Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("A caller-owned grouping collection lost its dynamic proof boundary under " + policy);
        }
        VerifyCases(compilation, profiles, [
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Exists(GroupingOperations.GroupBy(
                Sql.Select(Sql.Count()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) })))),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => GroupingOperations.AddGroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => GroupingOperations.GroupByDistinct(Sql.Select(Sql.One()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), (System.Collections.Generic.IReadOnlyCollection<IGroupField>)new IGroupField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => GroupingOperations.AddGroupBy(Sql.Select(Sql.One()).From(left), (System.Collections.Generic.IReadOnlyCollection<IGroupField>)new IGroupField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => GroupingOperations.GroupByDistinct(Sql.Select(Sql.One()).From(left), (System.Collections.Generic.IReadOnlyCollection<IGroupField>)new IGroupField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => GroupingOperations.WithGroupBy(Sql.Select(Sql.One()).From(left), GroupingOperations.GetGroupBy(GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) })))),
            Case((left, right) => GroupingOperations.WithGroupByDistinct(GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) }), GroupingOperations.GetGroupByDistinct(GroupingOperations.GroupByDistinct(Sql.Select(Sql.One()).From(left), new IGroupField[] { left.Column("id", SqlTypes.Int32) })))),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.Rollup(new IField[] { left.Column("id", SqlTypes.Int32) }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.Rollup(new IFieldOrRow[] { Sql.Row(left.Column("id", SqlTypes.Int32), left.Column("v", SqlTypes.Int32)) }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.Cube(new IField[] { left.Column("id", SqlTypes.Int32) }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.Cube(new IFieldOrRow[] { Sql.Row(left.Column("id", SqlTypes.Int32), left.Column("v", SqlTypes.Int32)) }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.EmptyGroupingSet() })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.Grouping(left.Column("id", SqlTypes.Int32))).From(left), new IGroupField[] { Sql.Rollup(new IField[] { left.Column("id", SqlTypes.Int32) }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.GroupingSets(new IField[] { left.Column("id", SqlTypes.Int32), left.Column("v", SqlTypes.Int32) }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.GroupingSets(new IField[][] { new IField[] { left.Column("id", SqlTypes.Int32) }, new IField[] { }, new IField[] { } }) })),
            Case((left, right) => GroupingOperations.GroupBy(Sql.Select(Sql.One()).From(left), new IGroupField[] { Sql.GroupingSets(new System.Collections.Generic.IReadOnlyCollection<IField>[] { new IField[] { left.Column("id", SqlTypes.Int32), left.Column("v", SqlTypes.Int32) }, new IField[] { } }) })),
        ], "query.grouping");
    }
}
