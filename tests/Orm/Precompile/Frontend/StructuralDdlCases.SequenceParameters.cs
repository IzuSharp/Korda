using System.Collections.Immutable;
using System.Runtime.Loader;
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

internal static partial class StructuralDdlCases
{
    private static Fixture[] SequenceParameterFixtures() => [
        Case(() => Sql.CreateSequence("old_name").WithSequence(Sql.Sequence(Sql.Name("new_name"), SqlTypes.Int64)).StartWith(9L).ToCommand()),
        Case(() => Sql.AlterSequence("old_name").WithSequence(Sql.Sequence(Sql.Name("new_name"), SqlTypes.Int64)).IncrementBy(3L).ToCommand()),
        Case(() => Sql.DropSequence("old_name").WithSequence(Sql.Sequence(Sql.Name("new_name"), SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.CreateSequence(Sql.CreateSequence("source").GetSequence(SqlTypes.Int64)).StartWith(5L).ToCommand()),
        Case(() => Sql.AlterSequence(Sql.AlterSequence("new_name").GetSequence(SqlTypes.Int64)).IncrementBy(2L).ToCommand()),
        Case(() => Sql.DropSequence(Sql.DropSequence("new_name").GetSequence(SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.CreateTable("container").Column("id", SqlTypes.Int32).Index(Sql.CreateIndex("idx").On("container", new[] { "id" })).ToCommand()),
        Case(() => Sql.CreateTable("clean").Column("id", SqlTypes.Int32).WithStorage(null).ToCommand()),
        Case(() => Sql.CreateIndex("moved").On("target", new[] { "old_id" }).WithOn(new SqlIndexKey[] { SqlIndexKey.From(Sql.Name("new_id")) }).ToCommand()),
        Case(() => Sql.CreateSequence("refused").StartWith(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").StartWith(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").IncrementBy(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").IncrementBy(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").MinValue(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").MinValue(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").MaxValue(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").MaxValue(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").Cache(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.CreateSequence("refused").Cache(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").StartWith(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").StartWith(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").IncrementBy(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").IncrementBy(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").MinValue(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").MinValue(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").MaxValue(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").MaxValue(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").Cache(Sql.Param("value", SqlTypes.Int64)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").Cache(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.AlterSequence("refused").RestartWith(Sql.Param("value", SqlTypes.Int32)).ToCommand()),
        Case(() => Sql.CreateSequence("cleared").StartWith(Sql.Param("first", SqlTypes.Int64)).WithStartWith(Sql.Literal(9L)).ToCommand()),
        Case(() => Sql.CreateSequence("ordered").StartWith(Sql.Param("same", SqlTypes.Int64)).Cache(Sql.Param("same", SqlTypes.Int64)).WithStartWith(Sql.Literal(9L)).WithCache(Sql.Literal(3L)).ToCommand()),
        new Fixture("""Sql.CreateSequence("retained").StartWith(handle).WithStartWith(Sql.Literal(7L)).ToCommand()""",
            () => Sql.CreateSequence("retained").StartWith(Sql.Param("kept", SqlTypes.Int64)).WithStartWith(Sql.Literal(7L)).ToCommand(),
            """var handle = Sql.Param("kept", SqlTypes.Int64);""")
    ];

    private static void VerifySequenceAllocations(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        foreach (var profile in profiles.Where(p => p.Profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb))
        {
            var create = Sql.CreateSequence("wide_option").StartWith(Sql.Literal(-3000000000L)).ToCommand();
            var alter = Sql.AlterSequence("wide_option").RestartWith(Sql.Literal(4000000000L)).ToCommand();
            if (!SqlRenderer.Render(create, profile.Profile).Sql.EndsWith(" START WITH -3000000000", StringComparison.Ordinal) ||
                !SqlRenderer.Render(alter, profile.Profile).Sql.EndsWith(" RESTART WITH 4000000000", StringComparison.Ordinal))
                throw new Exception("Sequence options must render signed integer tokens across CLR widths.");
        }
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            public static class SequenceProbe {
                static OrmSession Stop() => throw new System.FormatException("stop after source");
                public static long Count() {
                    long before = Sql.Param("before", SqlTypes.Int32).Id.Value;
                    var existing = Sql.Param("same", SqlTypes.Int64);
                    try {
                        Sql.CreateSequence("old").StartWith(existing).IncrementBy(Sql.Param("same", SqlTypes.Int64))
                            .Cache(Sql.Param("same", SqlTypes.Int64)).WithStartWith(Sql.Literal(9L))
                            .WithIncrementBy(Sql.Literal(1L)).WithCache(Sql.Literal(3L)).ToCommand().Execute(Stop());
                    } catch (System.FormatException error) when (error.Message == "stop after source") {
                        return Sql.Param("after", SqlTypes.Int32).Id.Value - before - 1;
                    }
                    throw new System.Exception("The terminal evaluated past the throwing session argument.");
                }
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("SequenceProbe.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var site = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default).Single();
        var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
        var rewritten = RewriteVerifier.Apply(compilation, [replacement]);
        foreach (var candidate in new[] { compilation, rewritten })
        {
            var context = new AssemblyLoadContext("sequence-allocation", isCollectible: true);
            try
            {
                using var image = new MemoryStream();
                var emitted = candidate.Emit(image);
                if (!emitted.Success) throw new Exception(string.Join("\n", emitted.Diagnostics));
                image.Position = 0;
                var probe = context.LoadFromStream(image).GetType("SequenceProbe")!.GetMethod("Count")!;
                if ((long)probe.Invoke(null, null)! != 3)
                    throw new Exception("The retained handle and two inline factories must allocate three distinct slots before the session is read.");
            }
            finally { context.Unload(); }
        }
    }
}
