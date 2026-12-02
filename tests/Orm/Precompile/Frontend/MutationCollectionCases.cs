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

internal static class MutationCollectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string tables = """var t=Table.Define(Sql.Name("write_rows"),[new TableKeyDefinition(["id"],true,true)]);var id=t.Column("id",SqlTypes.Int32);var v=t.Column("v",SqlTypes.Int32);var src=Table.Define(Sql.Name("write_source"));""";
        var inputs = new (string Expression, int Rows)[]
        {
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values(new object?[]{read(0),read(1)}).AsInsert()""", 1),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values<int>((ICollection<int>)new int[]{read(0),read(1)})""", 1),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values(a)""", 1),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).ValuesOfRecords(new DynamicRecord[]{a,b})""", 2),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).ValuesOfRecords((IEnumerable<DynamicRecord>)new DynamicRecord[]{a,b}).AsInsert()""", 2),
            ("""Sql.MergeInto(t).Columns(new IField[]{id,v}).Key(id).Values(new object?[]{read(0),read(1)})""", 1),
            ("""Sql.MergeInto(t).Columns(new IField[]{id,v}).Key(id).Values<int>((ICollection<int>)new int[]{read(0),read(1)})""", 1),
            ("""((KeyedMergeColumns)Sql.MergeInto(t).Columns(new IField[]{id,v}).Key(id)).Values<int>((ICollection<int>)new int[]{read(0),read(1)})""", 1),
            ("""Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget().ThenInsert(new IField[]{id,v}).Values(new object?[]{read(0),read(1)})""", 1),
            ("""Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget().ThenInsert(new IField[]{id,v}).Values<int>((ICollection<int>)new int[]{read(0),read(1)})""", 1),
            ("""((MergeInsertValues)Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget().ThenInsert(new IField[]{id,v})).Values<int>((ICollection<int>)new int[]{read(0),read(1)})""", 1),
        };
        var methods = inputs.Select((item, index) => $"int Site{index}(OrmSession s, Func<int,int> read, DynamicRecord a, DynamicRecord b) {{ {tables} return {item.Expression}.Execute(s); }}");
        string source = "using System; using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution; class WriteRows {" +
            string.Join("\n", methods) +
            "int Open(OrmSession s,ICollection<int> cells) { " + tables + " return Sql.InsertInto(t).Columns(new IField[]{id,v}).Values<int>(cells).Execute(s); } }";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("WriteRows.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != inputs.Length + 1 || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("Open user-defined collection must retain ordinary enumeration.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, input) in sites.Zip(inputs))
        {
            var plan = site.Plan ?? throw new InvalidDataException(input.Expression + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            if (plan.Captures.Length != input.Rows * 2 || plan.Captures.Any(c => c.Descriptor != SqlTypes.Int32.Descriptor) ||
                !plan.Variants.Single().Templates.Any())
                throw new InvalidDataException("The ordered input cells did not retain their individual Int32 slots: " + input.Expression);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        try { RewriteVerifier.Apply(compilation, edits); }
        catch (RebindException e) { throw new InvalidDataException(e.Diagnostic.ToString(), e); }
    }
}
