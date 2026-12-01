using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SessionLocalCases
{
    internal static void Verify(CSharpCompilation original, MethodBindingCatalog catalog, bool runtimeGuard)
    {
        const string makeProfile = "var profile = SqliteProfile.Create(); ";
        const string makeSession = "var session = OrmSession.Borrow(connection, profile, services); ";
        const string terminal = "return Sql.Select(Sql.One()).First(session);";
        string[] bodies =
        [
            makeProfile + makeSession + "profile = other; " + terminal,
            makeProfile + makeSession + "session = incoming; " + terminal,
            makeProfile + makeSession + "Alias(ref profile); " + terminal,
            makeProfile + makeSession + "Assign(out session, incoming); " + terminal,
            makeProfile + makeSession + "Observe(session); " + terminal,
            makeProfile + makeSession + "session.DisposeAsync().GetAwaiter().GetResult(); " + terminal,
            makeProfile + makeSession + "ref var alias = ref profile; alias = other; " + terminal,
            makeProfile + makeSession + "void Change() => profile = other; Change(); " + terminal,
            makeProfile + makeSession + "int Shadow(SqlProfile profile) => Sql.Select(Sql.One()).First(session); return Shadow(other);",
            "var profile = other; " + makeSession + terminal,
            makeProfile + "var session = incoming; " + terminal,
            makeProfile + makeSession + "if (flag) { " + terminal + " } return 0;",
            makeProfile + makeSession + "goto Use; Use: " + terminal
        ];
        foreach (string body in bodies)
        {
            string code = $$"""
                using Korda.Orm;
                using Korda.Orm.Execution;
                using System.Data.Common;
                static class Proof {
                    static void Alias(ref SqlProfile profile) { }
                    static void Observe(OrmSession value) { }
                    static void Assign(out OrmSession target, OrmSession other) => target = other;
                    public static int Read(DbConnection connection, ProviderServices services, SqlProfile other, OrmSession incoming, bool flag)
                    { {{body}} }
                }
                """;
            var source = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("Proof.cs"));
            var compilation = original.RemoveAllSyntaxTrees().AddSyntaxTrees(tree)
                .WithOptions(original.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary));
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new Exception(error.ToString());
            foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
            {
                var result = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                    policy, [new("sqlite", SqliteProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default).Single();
                if (result.Plan is not { } plan) throw new Exception($"Session proof did not reach emission: {body}");
                bool emitted = CompiledSiteEmitter.TryEmit(compilation, plan, out _, out var reason);
                if (emitted != runtimeGuard || !emitted && string.IsNullOrEmpty(reason))
                    throw new Exception($"Unexpected dispatch for caller-owned session: {body}");
            }
        }
    }
}
