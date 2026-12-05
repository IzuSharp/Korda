using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;

using var input = File.OpenRead(args[0]);
var source = SourceText.From(input, Encoding.UTF8, SourceHashAlgorithm.Sha256);
var tree = CSharpSyntaxTree.ParseText(source, path: args[0]);
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Distinct().Select(path => MetadataReference.CreateFromFile(path));
// Run the identical expressions in the same native binary with and without compilation.
var unit = tree.GetCompilationUnitRoot();
var consumer = unit.Members.OfType<ClassDeclarationSyntax>().Single(c => c.Identifier.ValueText == "Program");
var originalMethods = consumer.Members.OfType<MethodDeclarationSyntax>()
    .Where(m => m.Identifier.ValueText is "ConditionalFieldList" or "EmptyChoices" or "AsyncCardinality" or "Filtered" or "Replaced" or "NoRows" or "BoundRows" or "BoundAsyncRows" or "ExplicitParameter" or "LocalCapture" or "FilteredLocal" or "LocalText" or "RawReplace" or "RawThrow" or "ConditionalField" or "ConditionalValue" or "MeasureText" or "CapturePair" or "CaptureOverflow" or "CaptureConvertedText" or "CaptureInferredText" or "InferredNullLiteral" or "ReplacedJsonPredicate" or "WideScalarComparison" or "NullableRawComparison" or "NullableFieldComparison" or "RequiredRawComparison" or "LiftedBits" or "LiftedRound" or "LiftedText" or "SignedDivision" or "SignedRemainder" or "ApproximateDivision" or "NestedBinary" or "RawBinary" or "ShiftDay" or "CurrentSqlCatalog" or "ShiftCalendarMonth" or "CountPresent" or "DistinctMean" or "ReplacedSearch" or "ReadModelOperand" or "FrozenInsertNamed" or "FrozenInsertRecords" or "BoundEntryRow" or "BoundEntryMutation" or "CombinedEntryRow" or "StreamRows" or "BoundStreamRows" or "AwaitCapture" or "CustomCapture" or "RequiredPolicy" or "MissingTimePolicy" or "OwnedBinary" or "EmptyMembership" or "ExplicitPrecedence" or "FrozenExplicitScalar" or "FrozenExplicitList" or "ReplayFrozenChoice" or "ReplayFrozenItem" or "DistinctExplicitScalars")
    .Select(m => m.WithIdentifier(SyntaxFactory.Identifier("Original" + m.Identifier.ValueText)));
// Derive the fixture expectation independently from the real execution assembly loaded
// by this host. The generated native consumer itself needs no reflection.
bool runtimeGuard = typeof(Korda.Orm.Execution.OrmSession).GetMethod("MatchesCompiledProfile",
    [typeof(Korda.Orm.Execution.OrmSession), typeof(SqlProfile)]) is { IsPublic: true, IsStatic: true, ReturnType: var resultType }
    && resultType == typeof(bool);
var expectedGuard = SyntaxFactory.ParseMemberDeclaration("private static bool HasCallerSessionGuard => " +
    (runtimeGuard ? "true;" : "false;"))!;
var baseline = unit.WithMembers([consumer.WithMembers([.. originalMethods, expectedGuard])])
    .WithLeadingTrivia(SyntaxFactory.ParseLeadingTrivia("#nullable enable\n").AddRange(unit.GetLeadingTrivia()));
var oracle = CSharpSyntaxTree.Create(baseline, (CSharpParseOptions)tree.Options, "OriginalAsync.g.cs", Encoding.UTF8);
var probePath = Path.Combine(Path.GetDirectoryName(args[0])!, "CaptureSequencing.cs");
var probes = CSharpSyntaxTree.ParseText(File.ReadAllText(probePath), path: probePath, encoding: Encoding.UTF8);
var entryPath = Path.Combine(Path.GetDirectoryName(args[0])!, "BoundEntries.cs");
var entries = CSharpSyntaxTree.ParseText(File.ReadAllText(entryPath), path: entryPath, encoding: Encoding.UTF8);
var streamPath = Path.Combine(Path.GetDirectoryName(args[0])!, "StreamLifetime.cs");
var streams = CSharpSyntaxTree.ParseText(File.ReadAllText(streamPath), path: streamPath, encoding: Encoding.UTF8);
var faultPath = Path.Combine(Path.GetDirectoryName(args[0])!, "FactoryFaults.cs");
var faults = CSharpSyntaxTree.ParseText(File.ReadAllText(faultPath), path: faultPath, encoding: Encoding.UTF8);
var policyPath = Path.Combine(Path.GetDirectoryName(args[0])!, "SnapshotPolicies.cs");
var policies = CSharpSyntaxTree.ParseText(File.ReadAllText(policyPath), path: policyPath, encoding: Encoding.UTF8);
var compilation = CSharpCompilation.Create("IndependentConsumer", [tree, oracle, probes, entries, streams, faults, policies], references,
    new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
var checksum = Convert.ToHexStringLower(source.GetChecksum().AsSpan());
var catalog = MethodBindingCatalog.Core;
var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, checksum, SqlPrecompilePolicy.Auto,
    [new("sqlite", SqliteProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default);
var originalModel = compilation.GetSemanticModel(tree);
var executionExtensions = compilation.GetTypeByMetadataName("Korda.Orm.Execution.QueryExecutionExtensions")
    ?? throw new Exception("The actual execution reference is missing.");
var mutationExecution = compilation.GetTypeByMetadataName("Korda.Orm.Execution.MutationExecutionExtensions")
    ?? throw new Exception("The actual mutation execution reference is missing.");
var terminalSpans = unit.DescendantNodes().OfType<InvocationExpressionSyntax>()
    .Where(invocation => originalModel.GetOperation(invocation) is IInvocationOperation call &&
        (SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, executionExtensions) ||
            SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, mutationExecution) ||
            (call.TargetMethod.Name == "AsCommand" && SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
                compilation.GetTypeByMetadataName("Korda.Orm.Execution.ExecutionCommandExtensions")))))
    .Select(invocation => invocation.Span).ToHashSet();
if (terminalSpans.Count == 0 || sites.Length != terminalSpans.Count ||
    !terminalSpans.SetEquals(sites.Select(site => site.Site.SourceSpan)))
    throw new Exception("The compiler did not locate exactly the bound execution terminals in the original consumer.");
var replacements = new List<SiteReplacement>();
var corruptTargets = new HashSet<string>(StringComparer.Ordinal);
string? invalidEmptyBinding = null;
var invalidTokens = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (var site in sites)
{
    if (site.Plan is not { } plan) throw new Exception(site.Site.Root.Syntax + " " + site.Diagnostic?.Message);
    if (!runtimeGuard && compilation.GetSemanticModel(tree).GetEnclosingSymbol(site.Site.SourceSpan.Start)?.Name is ("Unknown" or "UnknownAsync"))
    {
        if (CompiledSiteEmitter.TryEmit(compilation, plan, out _, out var reason) || string.IsNullOrEmpty(reason))
            throw new Exception("Unknown session provenance was not retained.");
        continue;
    }
    if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var miss))
        throw new Exception("Expected complete site emission: " + miss);
    if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var repeat, out _) ||
        repeat.GeneratedSource != replacement.GeneratedSource || repeat.Replacement.ToFullString() != replacement.Replacement.ToFullString())
        throw new Exception("Emission changed across identical inputs.");
    if (originalModel.GetEnclosingSymbol(site.Site.SourceSpan.Start)?.Name is "IntegrityQuery" or "IntegrityMutation")
        corruptTargets.Add(replacement.GeneratedPath);
    if (originalModel.GetEnclosingSymbol(site.Site.SourceSpan.Start)?.Name is { } method && method is "DefaultToken" or "CrossedToken")
        invalidTokens.Add(replacement.GeneratedPath, method);
    if (originalModel.GetEnclosingSymbol(site.Site.SourceSpan.Start)?.Name == "InvalidEmptyMembership")
        invalidEmptyBinding = replacement.GeneratedPath;
    replacements.Add(replacement);
    Reject(() => CompiledSiteEmitter.TryEmit(compilation, plan with { Site = site.Site with { SourceChecksum = "" } }, out _, out _));
}
var output = RewriteVerifier.Apply(compilation, replacements);
foreach (var replacement in replacements)
{
    var site = sites.Single(s => s.Site.Root.Syntax == replacement.Original);
    var expected = ((IInvocationOperation)site.Site.Root).TargetMethod.OriginalDefinition;
    var document = output.SyntaxTrees.Single(t => t.FilePath == replacement.GeneratedPath);
    var model = output.GetSemanticModel(document);
    var calls = document.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().ToArray();
    var methods = calls.Select(node => model.GetSymbolInfo(node).Symbol).OfType<IMethodSymbol>().ToArray();
    bool command = site.Plan!.IsNonQuery;
    string templateFactory = command ? "FromCompiledCommand" : "FromCompiled";
    var templates = calls.Where(node => model.GetSymbolInfo(node).Symbol is IMethodSymbol { ContainingType.Name: "SqlTemplates" } factory &&
        factory.Name == templateFactory).ToArray();
    var variants = site.Plan!.Variants;
    if (templates.Length != variants.Length) throw new Exception("The generated variant count differs from the shared model.");
    foreach (var (template, variant) in templates.Zip(variants))
    {
        var arguments = template.ArgumentList.Arguments;
        var rules = ((CollectionExpressionSyntax)arguments[command ? ^2 : ^1].Expression).Elements
            .Cast<ExpressionElementSyntax>().Select(element => (string)model.GetConstantValue(element.Expression).Value!);
        if (!rules.SequenceEqual(variant.Templates["sqlite"].AppliedRuleIds))
            throw new Exception("Restoring the compiled template lost the shared renderer's lowering rule identities.");
    }
    if (site.Plan!.ExplicitScalar is { } explicitBinding)
    {
        var layout = site.Plan.BindingBoundaries.Single().Layouts[new(0, "sqlite")];
        if (explicitBinding.Membership is { Lists: [{ Shape.Count: var length }] })
        {
            if (layout.OccurrenceTokenMap.Length != length || layout.ListShapeInputIds.Length != 1 ||
                methods.Count(method => method.Name == "GetCapturedElement") != length || methods.Count(method => method.Name == "ValidateCapturedList") != 1)
                throw new Exception("The generated list binding lost its shape or element validation.");
            continue;
        }
        int expectedOccurrences = explicitBinding.Handles.Length == 2 ? 4 : 1;
        bool distinctHandles = explicitBinding.Window is { Parameters.Length: 2 };
        int[] sources = distinctHandles ? [0, 1, 0, 1] : Enumerable.Repeat(0, expectedOccurrences).ToArray();
        if (!layout.OccurrenceTokenMap.Select(t => t.SourceId).SequenceEqual(sources) ||
            layout.OccurrenceTokenMap.Any(t => t.SourceKind != Korda.Orm.Compiler.Model.TokenSourceKind.ExplicitParameterInput) ||
            methods.Count(method => method.Name == "GetCaptured") != (distinctHandles ? 2 : 1) ||
            methods.Count(method => method.Name == expected.Name && method.ContainingType.Name == (command ? "CompiledCommand" : "CompiledQuery")) != 1 ||
            !methods.Any(method => method.Name == expected.Name && method.OriginalDefinition.GetDocumentationCommentId() == expected.GetDocumentationCommentId()))
            throw new Exception("Explicit binding lost a token identity, physical occurrence, compiled terminal or ordinary replay.");
        continue;
    }
    string compiledType = command ? "T:Korda.Orm.Execution.CompiledCommand`1" : "T:Korda.Orm.Execution.CompiledQuery`2";
    var compiled = methods.Where(method => method.ContainingType.OriginalDefinition.GetDocumentationCommentId() == compiledType).ToArray();
    var replay = methods.Single(method => SymbolEqualityComparer.Default.Equals(method.ContainingType, expected.ContainingType));
    if (compiled.Length != variants.Length || compiled.Any(m => m.Name != expected.Name) || replay.OriginalDefinition.GetDocumentationCommentId() != expected.GetDocumentationCommentId())
        throw new Exception($"The {expected.Name} site lost a compiled dispatch or replayed {replay.Name}.");
}
if (corruptTargets.Count != 2) throw new InvalidDataException("Both fault-injection sites must have a generated helper.");
if (invalidEmptyBinding is null) throw new InvalidDataException("The default empty binding needs a generated helper.");
if (invalidTokens.Count != 2) throw new InvalidDataException("The faulty tokens need both generated validators.");
foreach (var document in output.SyntaxTrees)
{
    var root = document.GetRoot();
    if (corruptTargets.Contains(document.FilePath))
    {
        // Change only the rendered template identity after successful emission and rebind.
        // A different, syntactically valid hash must still disagree with the factory.
        var id = root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
            .Single(node => node.Type.ToString() == "global::Korda.Orm.TemplateId").ArgumentList!.Arguments.Single().Expression;
        var originalId = ((LiteralExpressionSyntax)id).Token.ValueText;
        string alteredId = (originalId[0] == '0' ? "1" : "0") + originalId[1..];
        root = root.ReplaceNode(id, SyntaxFactory.LiteralExpression(SyntaxKind.StringLiteralExpression, SyntaxFactory.Literal(alteredId)));
    }
    if (document.FilePath == invalidEmptyBinding)
    {
        // Simulate a default carrier reaching the real endpoint after its explicit bind succeeded.
        var factory = root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Single(call => call.Expression.ToString() == "Args.FromValidatedBinding");
        root = root.ReplaceNode(factory, SyntaxFactory.ParseExpression("default(Args)").WithTriviaFrom(factory));
    }
    if (invalidTokens.TryGetValue(document.FilePath, out var fault))
    {
        // Pass the wrong frozen token through the real generated pure validator before provider admission.
        var validator = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m => m.Identifier.ValueText == "Validate0");
        var call = validator.DescendantNodes().OfType<InvocationExpressionSyntax>().Single();
        var captured = fault == "DefaultToken"
            ? "default(global::Korda.Orm.CapturedParameter<int>)"
            : "global::Korda.Orm.ParameterCapture.Capture(global::Korda.Orm.SqlTypes.Define<int>(" +
              "global::Korda.Orm.SqlTypes.Int32.Descriptor with { Id = new global::Korda.Orm.SqlTypeId(\"other-int\") }), 7)";
        root = root.ReplaceNode(call.ArgumentList.Arguments[0], SyntaxFactory.Argument(SyntaxFactory.ParseExpression(captured)));
    }
    File.WriteAllText(Path.Combine(args[1], Path.GetFileName(document.FilePath)), root.ToFullString());
}

var control = sites.First(s => s.Plan?.Variants.Length == 1).Plan!;
var variantControl = control.Variants.Single();
var profileControl = control.ProfileCandidates.First();
var templateControl = variantControl.Templates[profileControl.Name];
var layoutControl = control.BindingBoundaries.Single().Layouts[new(variantControl.VariantIndex, profileControl.Name)];
var crossedId = new TemplateId((templateControl.TemplateId.Value[0] == '0' ? "1" : "0") + templateControl.TemplateId.Value[1..]);
try
{
    ParameterFactoryEmitter.IdentityGuard(0, templateControl with { TemplateId = crossedId }, layoutControl);
    throw new InvalidOperationException("A valid but crossed template identity reached code generation.");
}
catch (Korda.Orm.Precompile.Protocol.ProtocolException error) when (error.Code == "ORMPC022") { }

var first = replacements[0];
Reject(() => RewriteVerifier.Apply(compilation, [first, first]));
var second = replacements.First(other => other.Original != first.Original);
try
{
    RewriteVerifier.Apply(compilation, [first, second with { GeneratedPath = first.GeneratedPath }]);
    throw new InvalidOperationException("Two distinct sites were allowed to claim one generated document.");
}
catch (RebindException error) when (error.Code == "ORMPC023" && error.Diagnostic.Location.IsInSource) { }
Reject(() => RewriteVerifier.Apply(compilation, [first with { GeneratedSource = first.GeneratedSource + "#error invalid" }]));
CheckOverloadChange();
ExplicitBindingCases.Verify(compilation, catalog);
SessionLocalCases.Verify(compilation, catalog, runtimeGuard);
CallerSessionAbiCases.Verify(compilation);
SnapshotPolicyCases.Verify(compilation, catalog);
FrozenListChoiceCases.Verify(compilation, catalog);

void CheckOverloadChange()
{
    const string overloads = "class C { static int A() => 1; static int B() => 1; static int M(int x) => 1; static int M(long x) => 2; static int F() => M(A()); }";
    var original = CSharpSyntaxTree.ParseText(overloads, path: Path.GetFullPath("overloads.cs"));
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
