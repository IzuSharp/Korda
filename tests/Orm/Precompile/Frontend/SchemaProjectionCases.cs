using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SchemaProjectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> inputs,
        ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            using Example.Archive;
            class Queries {
                long Read(OrmSession s) => Sql.Select(Tables.Archive.Id).From(Tables.Archive.Table).First(s);
                long Named(Func<OrmSession> open) => QueryExecutionExtensions.First(session: open(), query:
                    QueryOperations.From(table: Tables.Archive.Table, query: Sql.Select(field: Tables.Archive.Id)));
                long Unknown(Example.Archive.TableRefs.Archive input, OrmSession s) => Sql.Select(input.Id).From(Tables.Archive.Table).First(s);
                long WrongRelation(Table source, OrmSession s) => Sql.Select(Tables.Archive.Id).From(source).First(s);
                long WrongOverload(OrmSession s) => Sql.Select(Tables.Archive.Id).From(new SqlName(["Archive"])).First(s);
            }
            """;
        string program = inputs.IsEmpty ? "extern alias alternate;\n" + source + """

            class DistinctModels {
                long Mixed(OrmSession s) => Sql.Select(Tables.Archive.Id).From(alternate::Example.Archive.Tables.Archive.Table).First(s);
            }
            """ : source;
        var text = SourceText.From(program, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Queries.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new Exception(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var schemas = CompiledSchemaReader.Read(compilation, references, inputs, default);
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default, schemas: schemas);
        if (sites.Length != (inputs.IsEmpty ? 6 : 5) || sites.Skip(2).Take(2).Any(s => s.Diagnostic?.Code != "ORMPC003") ||
            sites[4].Diagnostic?.Code != "ORMPC002" || inputs.IsEmpty && sites[5].Diagnostic?.Code != "ORMPC003" ||
            sites.Skip(2).Any(s => s.Plan is not null))
            throw new Exception("An unverified receiver, FROM overload or differently owned source was accepted.");
        var declaration = Table.Define(new SqlName(["Archive"]));
        var id = declaration.Column("Id", SqlTypes.Int64);
        var expected = Sql.Select(id).From(declaration.WithColumns(id));
        for (int i = 0; i < 2; i++)
        {
            var site = sites[i].Plan ?? throw new Exception(sites[i].Diagnostic?.Message);
            foreach (var profile in profiles) ScalarExpressionCases.Compare(site, profile, expected);
            var spans = site.EvaluationSteps.Where(s => s.Kind == EvaluationStepKind.SchemaBarrier)
                .Select(s => text.ToString(s.SourceSpan));
            string[] order = i == 0 ? ["Tables.Archive.Id", "Tables.Archive.Table"] : ["Tables.Archive.Table", "Tables.Archive.Id"];
            if (!spans.SequenceEqual(order) || site.EvaluationSteps[i == 0 ? 2 : 0].Kind != EvaluationStepKind.TerminalArgument)
                throw new Exception("A generated schema getter crossed another original evaluation boundary.");
        }
    }
}
