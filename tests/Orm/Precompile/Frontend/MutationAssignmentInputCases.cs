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

internal static class MutationAssignmentInputCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string tables = """var t=Table.Define(Sql.Name("set_rows"),[new TableKeyDefinition(["id"],true,true)]);var id=t.Column("id",SqlTypes.Int32);var v=t.Column("v",SqlTypes.Int32);var src=Table.Define(Sql.Name("set_source"));""";
        var inputs = new (string Sql, int Captures)[]
        {
            ("""Sql.InsertInto(t).Set(new Dictionary<IField,object?>{[id]=read(0),[v]=read(1)}).AsInsert()""", 2),
            ("""Sql.InsertInto(t).Set(id,read(0)).Set(v,read(1)).AsInsert()""", 2),
            ("""Sql.InsertInto(t).Set(id,read(0)).Set(new Dictionary<IField,object?>{{v,read(1)}}).AsInsert()""", 2),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values(new IField[]{Sql.Literal(7),Sql.Literal(1)}).AsInsert().OnConflict(id).BeginUpdate().Set(new Dictionary<IField,object?>{{v,read(1)}}).AsInsert()""", 1),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values(new IField[]{Sql.Literal(7),Sql.Literal(1)}).AsInsert().OnConflict(id).BeginUpdate().Set(v,read(1)).AsInsert()""", 1),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values(new IField[]{Sql.Literal(7),Sql.Literal(1)}).AsInsert().OnConflict(id).ConflictOptions().OnDuplicateKeyUpdate(true).AddValuesForUpdate(new Dictionary<IField,object?>{{v,read(1)}}).AsInsert()""", 1),
            ("""Sql.InsertInto(t).Columns(new IField[]{id,v}).Values(new IField[]{Sql.Literal(7),Sql.Literal(1)}).AsInsert().OnConflict(id).ConflictOptions().OnDuplicateKeyUpdate(true).AddValueForUpdate(v,read(1)).AsInsert()""", 1),
            ("""Sql.Update(t).Set(new Dictionary<IField,object?>{{v,read(1)}}).AllRows()""", 1),
            ("""Sql.Update(t).Set(new Assignment[]{Sql.Set(v,read(1))}).AllRows()""", 1),
            ("""Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget().ThenInsert().Set(new Dictionary<IField,object?>{[id]=read(0),[v]=read(1)})""", 2),
            ("""Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget().ThenInsert().Set(id,read(0)).Set(v,read(1))""", 2),
            ("""Sql.MergeInto(t).Using(src).On(Sql.False()).WhenNotMatchedByTarget().ThenInsert().Set(id,read(0)).Set(new Dictionary<IField,object?>{{v,read(1)}})""", 2),
            ("""Sql.InsertInto(t).Set(new Dictionary<IField,object?>{{id,Sql.Literal(7)},{v,read(1)}}).AsInsert()""", 1),
        };
        var methods = inputs.Select((item, i) => $"int Site{i}(OrmSession s, Func<int,int> read) {{ {tables} return {item.Sql}.Execute(s); }}");
        string source = "using System; using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution; class SetInputs {" +
            string.Join("\n", methods) +
            "int Open(OrmSession s,IReadOnlyDictionary<IField,object?> map) {" + tables + "return Sql.Update(t).Set(map).AllRows().Execute(s);}" +
            "int Duplicated(OrmSession s) {" + tables + "return Sql.InsertInto(t).Set(new Dictionary<IField,object?>{{v,1},{v,2}}).AsInsert().Execute(s);}}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("AssignmentInputs.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != inputs.Length + 2 || sites.Skip(inputs.Length).Any(s => s.Diagnostic?.Code != "ORMPC004"))
            throw new InvalidDataException("The caller's dictionary enumeration and duplicate key exceptions must remain observable: " + string.Join(" | ", sites.Select(s => s.Site.Root.Syntax.ToString() + "=" + s.Diagnostic?.Code)));
        var edits = new List<SiteReplacement>();
        foreach (var (site, input) in sites.Zip(inputs))
        {
            var plan = site.Plan ?? throw new InvalidDataException(input.Sql + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            if (plan.Captures.Length != input.Captures || plan.Captures.Any(c => c.Descriptor != SqlTypes.Int32.Descriptor))
                throw new InvalidDataException("Expected one typed slot per raw assignment: " + input.Sql);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(input.Sql + " " + reason);
            edits.Add(edit);
        }
        try { RewriteVerifier.Apply(compilation, edits); }
        catch (RebindException e) { throw new InvalidDataException(e.Diagnostic.ToString(), e); }
    }
}
