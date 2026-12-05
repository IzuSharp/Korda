using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralJoinCases
{
    private sealed record Fixture(string Expression, Func<Table, Table, Query<int>> Ordinary);

    private static Fixture Case(Func<Table, Table, Query<int>> build, [CallerArgumentExpression(nameof(build))] string expression = "") =>
        new(expression[(expression.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), build);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        Refusals(basis, profiles);
        VerifySchemaFields(basis, profiles);
        VerifyCases(basis, profiles, Cases(), "relation.closed-join");
    }

    internal static void VerifySources(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System.Collections.Generic;
            class UnprovedSources
            {
                int RuntimeName(OrmSession session, string alias) =>
                    Sql.Select(Sql.One()).From(TableAliases.As(Table.Define(Sql.Name("data")), alias)).First(session);
                int UnprovedTables(OrmSession session, IEnumerable<TableLike> tables) =>
                    SelectRelations.From(Sql.Select(Sql.One()), tables).First(session);
                int UnknownRows(OrmSession session, RowExpression<int>[] entries) =>
                    Sql.Select(Sql.One()).From(Sql.Values(entries)).First(session);
                int Empty(OrmSession session) =>
                    Sql.Select(Sql.One()).From(Sql.Values(new RowExpression<int>[] { })).First(session);
                int DifferentColumnTypes(OrmSession session) =>
                    Sql.Select(Sql.One()).From(Sql.Values(Sql.Row(new IField[] { Sql.One() }),
                        Sql.Row(new IField[] { Sql.Literal("other type") }))).First(session);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("UnprovedSources.cs"));
        var catalog = MethodBindingCatalog.Core;
        var compilation = basis.AddSyntaxTrees(tree);
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 5 || sites.Any(site => site.Plan is not null) || policy == SqlPrecompilePolicy.Require &&
                !sites.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008"]))
                throw new InvalidDataException($"Unproved table, empty VALUES, or incompatible row disposition changed under {policy}: " +
                    string.Join(", ", sites.Select(site => site.Diagnostic?.Code)));
        }
        VerifyCases(basis, profiles, SourceCases(), "relation.closed-source");
    }

    internal static void VerifyFilters(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System.Collections.Generic;
            class FilterFailures
            {
                int RuntimeConnective(OrmSession session, ConditionOperator connective) =>
                    SelectFilters.AddConditions(Sql.Select(Sql.One()), connective, Sql.True()).Single(session);
                int UserList(OrmSession session, IEnumerable<Condition> terms) =>
                    SelectFilters.Where(Sql.Select(Sql.One()), terms).Single(session);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DynamicFilters.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 2 || sites.Any(site => site.Diagnostic?.Code != "ORMPC004"))
            throw new InvalidDataException("A runtime connective or user enumerable was accepted as a closed filter.");
        VerifyCases(basis, profiles, FilterCases(), "query.closed-filter");
    }

    private static void VerifyCases(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, Fixture[] cases, string rule)
    {
        var catalog = MethodBindingCatalog.Core;
        var required = catalog.Bindings.Where(b => b.ResultRuleId == rule).Select(b => b.DocumentationId).ToHashSet();
        var covered = new HashSet<string>();
        foreach (var batch in cases.Chunk(25))
        {
            var methods = batch.Select((f, i) =>
                $"int Site{i}(OrmSession session) {{ var left = Table.Define(Sql.Name(\"left_rows\")); var right = Table.Define(Sql.Name(\"right_rows\")); return {f.Expression}.First(session); }}");
            var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Joins {" + string.Join("\n", methods) + "}",
                Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ClosedJoins.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var model = compilation.GetSemanticModel(tree);
            var errors = model.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0) throw new Exception(string.Join("\n", errors.Select(e => e.ToString())));
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != batch.Length) throw new InvalidDataException("A joined query terminal did not bind.");
            var edits = new List<SiteReplacement>();
            foreach (var (site, fixture) in sites.Zip(batch))
            {
                var ordinary = fixture.Ordinary(Table.Define(Sql.Name("left_rows")), Table.Define(Sql.Name("right_rows")));
                int available = 0;
                foreach (var profile in profiles)
                {
                    try
                    {
                        var expected = SqlRenderer.Render(ordinary, profile.Profile);
                        if (site.Plan is not { } plan)
                            throw new InvalidDataException($"{fixture.Expression}: {site.Diagnostic?.Code} {site.Diagnostic?.Message}");
                        var actual = plan.Variants.Single().Templates[profile.Name];
                        if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id || !actual.Parameters.IsEmpty ||
                            !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds) || actual.Result is null ||
                            !actual.Result.Columns.SequenceEqual(expected.Result.Columns) || !actual.Result.Members.SequenceEqual(expected.Result.Members))
                            throw new InvalidDataException($"Join template differs on {profile.Name}: {fixture.Expression} ({actual.TemplateId} / {expected.Id}; {actual.Sql} / {expected.Sql}).");
                        FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Result, expected.Parameters, expected.ListParameters);
                        available++;
                    }
                    catch (KordaOrmException error) when (error.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                    {
                        if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == error.Operation))
                            throw new InvalidDataException($"Missing {profile.Name} refusal for {fixture.Expression}: {error.Operation}", error);
                    }
                }
                if (available == 0) throw new InvalidDataException("Fixture has no executable profile: " + fixture.Expression);
                foreach (var call in site.Site.Root.Syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol method &&
                        (method.ReducedFrom ?? method).OriginalDefinition.GetDocumentationCommentId() is { } id)
                        covered.Add(id);
                foreach (var read in site.Site.Root.Syntax.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
                    if (model.GetSymbolInfo(read).Symbol is IPropertySymbol { GetMethod: { } getter } &&
                        getter.OriginalDefinition.GetDocumentationCommentId() is { } id)
                        covered.Add(id);
                if (!CompiledSiteEmitter.TryEmit(compilation, site.Plan!, out var edit, out var reason)) throw new InvalidDataException(reason);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
        required.ExceptWith(covered);
        if (required.Count != 0) throw new InvalidDataException("Missing executed join overloads: " + string.Join(", ", required.Order()));
    }

    private static void Refusals(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class UnprovedJoins
            {
                int RuntimeTarget(OrmSession s, string name) => JoinOperations.InnerJoin(
                    Sql.Select(Sql.One()).From(Table.Define(Sql.Name("left_rows"))), Sql.Name(name)).On(Sql.True()).First(s);
                int RuntimePredicate(OrmSession s, bool value)
                {
                    var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows"));
                    return JoinOperations.LeftJoin(Sql.Select(Sql.One()).From(left), right).On(Sql.Value(value)).First(s);
                }
                int WrongEndpoint(OrmSession s)
                {
                    var child = Table.Define(Sql.Name("child")); var parent = Table.Define(Sql.Name("parent"));
                    var other = Table.Define(Sql.Name("parent"));
                    return JoinOperations.InnerJoin(Sql.Select(Sql.One()).From(child), new JoinPath(other,
                        Sql.ForeignKey(child.Column("parent_id", SqlTypes.Int32)).References(parent, parent.Column("id", SqlTypes.Int32)))).First(s);
                }
                int Ambiguous(OrmSession s)
                {
                    var child = Table.Define(Sql.Name("child")); var parent = Table.Define(Sql.Name("parent"));
                    return ExtendedRelationalOperations.JoinOnKey(Sql.Select(Sql.One()).From(child), parent,
                        Sql.ForeignKey(child.Column("first", SqlTypes.Int32)).References(parent, parent.Column("id", SqlTypes.Int32)),
                        Sql.ForeignKey(child.Column("second", SqlTypes.Int32)).References(parent, parent.Column("id", SqlTypes.Int32))).First(s);
                }
                int Unqualified(OrmSession s)
                {
                    var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows"));
                    return Sql.Select(Sql.One()).From(JoinOperations.CrossJoin(left, right).WithOn(Sql.True())).First(s);
                }
                int WrongScope(OrmSession s)
                {
                    var left = Table.Define(Sql.Name("left_rows")); var right = Table.Define(Sql.Name("right_rows"));
                    var other = Table.Define(Sql.Name("right_rows"));
                    return JoinOperations.InnerJoin(Sql.Select(Sql.One()).From(left), right)
                        .Using(Sql.JoinColumns(left.Column("id",SqlTypes.Int32), other.Column("id",SqlTypes.Int32))).First(s);
                }
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("UnprovedJoins.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (!sites.Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008"]))
            throw new InvalidDataException("Changed dynamic or cross-relation join refusals: " + string.Join(", ", sites.Select(s => s.Diagnostic?.Code)));
    }
}
