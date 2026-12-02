using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SnapshotPolicyCases
{
    internal static void Verify(CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            internal static class Policies
            {
                internal static int Known(OrmSession session, Func<int,int> copy) =>
                    Sql.Select(Sql.Value(7, SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy))).Single(session);
                internal static int Unknown(OrmSession session, SqlTypeDescriptor descriptor, Func<int,int> copy) =>
                    Sql.Select(Sql.Value(7, SqlTypes.Define<int>(descriptor, copy))).Single(session);
                internal static int UnknownHandle(OrmSession session, SqlTypeDescriptor descriptor, Func<int,int> copy)
                {
                    var p = Sql.Param("value", SqlTypes.Define<int>(descriptor, copy));
                    return SqlRenderer.Render(Sql.Select(Sql.Value(p)), SqliteProfile.Create()).Bind(ParameterValues.Empty.With(p, 7)).First(session);
                }
                internal static bool? UnknownList(OrmSession session, SqlTypeDescriptor descriptor, Func<int,int> copy)
                {
                    var p = Sql.ListParam("list", SqlTypes.Define<int>(descriptor, copy));
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().In(p))), SqliteProfile.Create(), RenderShape.Empty.WithList(p, 1))
                        .Bind(ParameterValues.Empty.WithList(p, new[] { 7 })).First(session);
                }
                internal static long Inherited(OrmSession session, Func<int,int> copy) =>
                    Sql.Select(Sql.Value(7, SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy)).Add(3)).Single(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Policies.cs"));
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree)
            .WithOptions(basis.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary));
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [new("sqlite", SqliteProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default)
            .Where(s => s.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.Execution.QueryExecutionExtensions.", StringComparison.Ordinal)).ToArray();
        if (sites.Length != 5 || sites[0].Plan is null || sites.Skip(1).Any(s => s.Plan is not null || s.Diagnostic is null))
            throw new InvalidDataException("Unexpected snapshot policy disposition: " + string.Join("; ", sites.Select(s =>
                $"{s.Site.Root.Syntax}: {(s.Plan is null ? s.Diagnostic?.Code : "compiled")}")));
    }
}
