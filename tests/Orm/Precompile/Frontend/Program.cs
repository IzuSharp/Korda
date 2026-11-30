using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Execution;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

const string source = """
    using System;
    using System.Linq.Expressions;
    using Korda.Orm;
    using Korda.Orm.Execution;
    class App {
        [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["lite"])]
        int Live(OrmSession session) => Sql.Select(Sql.One()).First(session);
        int Named(OrmSession session) => QueryExecutionExtensions.First(session: session, query: Sql.Select(Sql.One()));
        int Other(OrmSession session) => new Foreign().First(session);
        int Local(Query<int> query, OrmSession session) => query.First(session);
        Expression<Func<int>> Quoted(OrmSession session) => () => Sql.Select(Sql.One()).First(session);
        [SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "manual")]
        int Off(OrmSession session) => Sql.Select(Sql.One()).First(session);
        [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["lite", "lite"])]
        int BadProfile(OrmSession session) => Sql.Select(Sql.One()).First(session);
        class Foreign { public int First(OrmSession session) => 9; }
    }
    """;
var tree = CSharpSyntaxTree.ParseText(SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256), path: "queries.cs");
var tpa = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
var references = tpa.Concat(new[] { typeof(Query<>), typeof(Sql), typeof(OrmSession), typeof(SqlRenderer) }
    .Select(t => t.Assembly.Location)).Distinct().Select(p => MetadataReference.CreateFromFile(p));
var compilation = CSharpCompilation.Create("Application", [tree], references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
if (errors.Any()) throw new Exception(string.Join("\n", errors));
var model = compilation.GetSemanticModel(tree);
var first = QueryLocator.Find(model, default).First();
var select = (IInvocationOperation)first.Arguments[0].Value;
var one = (IInvocationOperation)select.Arguments[0].Value;
MethodBinding Row(IInvocationOperation op, string id)
{
    var method = KnownMethodMatcher.Definition(op.TargetMethod);
    return new(id, method.GetDocumentationCommentId()!, method.ContainingAssembly.Identity, method.Arity,
        ReceiverRole.None, [], id, id, id, id, id);
}
var rows = new[] { Row(first, "execution.first"), Row(select, "select.projection"), Row(one, "atom.a02.one") };
ImmutableArray<ProfileCandidate> profiles = [new("lite", SqliteProfile.Create(), "fixture"),
    new("pg", PostgreSqlProfile.Create(), "fixture"), new("my", MySqlProfile.Create(0), "fixture"),
    new("ma", MariaDbProfile.Create(0), "fixture")];
ImmutableArray<FrontendSite> Analyze(IEnumerable<MethodBinding> bindings, SqlPrecompilePolicy policy) =>
    FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(tree.GetText().GetChecksum().AsSpan()),
        policy, profiles, bindings, (method, binding) => new[] { first, select, one }.Any(call =>
            SymbolEqualityComparer.Default.Equals(KnownMethodMatcher.Definition(call.TargetMethod), method) &&
            method.GetDocumentationCommentId() == binding.DocumentationId), default);
void Check(bool value, string reason)
{
    if (!value) throw new InvalidOperationException(reason);
}
var suite = args.SingleOrDefault() ?? "all";
var sites = Analyze(rows, SqlPrecompilePolicy.Auto);
if (suite is "all" or "binding")
{
    Check(sites.Length == 6, "Unrelated lookalike should be ignored.");
    Check(sites[0].Plan?.ProfileCandidates is [{ Name: "lite" }], "Nearest named profile subset was lost.");
    Check(sites[2].Diagnostic?.Code == "ORMPC003", "Unproved local must not produce a plan.");
    Check(sites[3].Diagnostic?.Code == "ORMPC013", "Quoted source would change observably.");
    Check(sites[4] is { Site.Policy: SqlPrecompilePolicy.Off, Diagnostic: null, Plan: null }, "Explicit Off was ignored.");
    Check(sites[5].Diagnostic is { Code: "ORMPC006", Severity: ProtocolSeverity.Error }, "Duplicate profiles must fail.");
    var optional = Analyze(rows[..2], SqlPrecompilePolicy.Auto)[0].Diagnostic;
    Check(optional is { Code: "ORMPC002", Severity: ProtocolSeverity.Info } &&
        optional.OperationId == rows[2].DocumentationId && source.Substring(optional.Source!.Start, optional.Source.Length) == "Sql.One()",
        "Missing binding must identify the first unbound source expression.");
    Check(Analyze(rows[..2], SqlPrecompilePolicy.Require)[0].Diagnostic?.Severity == ProtocolSeverity.Error,
        "Auto annotation must not weaken build Require.");
    Check(Analyze([.. rows, rows[2]], SqlPrecompilePolicy.Auto)[0].Diagnostic?.Code == "ORMPC026",
        "Duplicate catalogue binding must fail Auto.");
}
if (suite is "all" or "evaluation")
{
    var plan = sites[1].Plan!;
    Check(plan.EvaluationSteps is [{ Kind: EvaluationStepKind.TerminalArgument } arg,
        { Kind: EvaluationStepKind.Binding, Dependencies: [0] }] && source.Substring(arg.SourceSpan.Start, arg.SourceSpan.Length) == "session",
        "Named session argument or method-body boundary moved.");
    Check(plan.BindingBoundaries.Single().Operation.ParameterOrdinals.SequenceEqual([1, 0]), "Named argument order changed.");
}
if (suite is "all" or "semantics")
{
    foreach (var profile in profiles)
    {
        var expected = SqlRenderer.Render(Sql.Select(Sql.One()), profile.Profile);
        var actual = sites[1].Plan!.Variants.Single().Templates[profile.Name];
        Check(actual.TemplateId == expected.Id && actual.Sql == expected.Sql && actual.Parameters.SequenceEqual(expected.Parameters) &&
            actual.Result!.Columns.SequenceEqual(expected.Result.Columns) && actual.Result.Members.SequenceEqual(expected.Result.Members), "Shared renderer divergence on " + profile.Name);
    }
    Check(ClrIdentityBuilder.FromSymbol(first.Type!, compilation) == ClrTypeIdentity.FromRuntime(typeof(int)), "Portable Int32 identity differs.");
}

Console.WriteLine("Passed frontend host checks for suite " + suite + ".");
