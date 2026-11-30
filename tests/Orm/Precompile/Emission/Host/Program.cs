using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

using var input = File.OpenRead(args[0]);
var source = SourceText.From(input, Encoding.UTF8, SourceHashAlgorithm.Sha256);
var tree = CSharpSyntaxTree.ParseText(source, path: args[0]);
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Distinct().Select(path => MetadataReference.CreateFromFile(path));
var compilation = CSharpCompilation.Create("IndependentConsumer", [tree], references,
    new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
var model = compilation.GetSemanticModel(tree);
var call = tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Single(node =>
    node.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "First" });
var terminal = (IInvocationOperation)model.GetOperation(call)!;
var sha = Convert.ToHexStringLower(source.GetChecksum().AsSpan());
var docId = terminal.TargetMethod.OriginalDefinition.GetDocumentationCommentId()!;
var site = new QuerySite(sha, args[0], sha, call.Span, docId, terminal.Type!, SqlPrecompilePolicy.Auto, terminal);
var profile = SqliteProfile.Create();
var query = Sql.Select(Sql.One());
var template = SqlRenderer.Render(query, profile);
var rendered = new RenderedPlan(template.Id, template.Sql, template.Profile, template.Parameters,
    template.ListParameters, template.Result);
var templates = ImmutableDictionary<string, RenderedPlan>.Empty.Add("sqlite", rendered);
var replay = new CaptureReplayPlan(docId, ["Korda.Orm.Sql.One", "Korda.Orm.Sql.Select"], [], [], [], [], [], [], "int32");
// Start-stage model fixture: the emitter consumes the renderer result. The SQL root is
// frontend-owned and inaccessible to this non-friend of Contracts.
var variant = new VariantPlan([], 0, null!, [], templates);
var plan = new CompiledSitePlan(site, [], [], [], [], [], [variant], "Args_" + sha, template.Result, "int32",
    [], [new("sqlite", profile, "fixture")], replay, "Entry_" + sha);
if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var siteOutput, out var miss))
    throw new Exception("Expected complete site emission: " + miss);
var output = RewriteVerifier.Apply(compilation, [siteOutput]);
foreach (var document in output.SyntaxTrees)
    File.WriteAllText(Path.Combine(args[1], Path.GetFileName(document.FilePath)), document.GetRoot().ToFullString());

Reject(() => RewriteVerifier.Apply(compilation, [siteOutput, siteOutput]));
Reject(() => RewriteVerifier.Apply(compilation, [siteOutput with { GeneratedSource = siteOutput.GeneratedSource + "#error invalid" }]));
Reject(() => CompiledSiteEmitter.TryEmit(compilation, plan with { Site = site with { SourceChecksum = "" } }, out _, out _));
CheckOverloadChange();

void CheckOverloadChange()
{
    const string overloads = "class C { static int A() => 1; static int B() => 1; static int M(int x) => 1; static int M(long x) => 2; static int F() => M(A()); }";
    var original = CSharpSyntaxTree.ParseText(overloads, path: "overloads.cs");
    var test = compilation.RemoveAllSyntaxTrees().AddSyntaxTrees(original)
        .WithOptions(compilation.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary));
    var target = original.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Single(i => i.ToString() == "A()");
    var changed = SyntaxFactory.ParseExpression("global::System.Convert.ToInt64(1)");
    Reject(() => RewriteVerifier.Apply(test, [new(target, (InvocationExpressionSyntax)changed, "helper.g.cs", "")]));
}

static void Reject(Action action)
{
    try { action(); }
    catch (InvalidOperationException e) when (e.Message.StartsWith("ORMPC017:", StringComparison.Ordinal)) { return; }
    throw new InvalidOperationException("Invalid generated output was accepted.");
}
