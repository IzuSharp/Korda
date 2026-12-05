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
        int Captured(Func<long> read, OrmSession session) => Sql.Select(Sql.Value(checked((int)read()), SqlTypes.Int32)).First(session);
        int Reordered(Func<int> read, Func<OrmSession> open) => QueryExecutionExtensions.First(session: open(),
            query: Sql.Select(Sql.Value(type: SqlTypes.Int32, value: read())));
        int Opaque(int value, SqlType<int> type, OrmSession session) => Sql.Select(Sql.Value(value, type)).First(session);
        object Render(Query<int> query, SqlProfile profile) => SqlRenderer.Render(query, profile);
        object Bind(RenderedTemplate<int> template, ParameterValues values) => template.Bind(values);
        object RenderBind(Query<int> query, SqlProfile profile) => SqlRenderer.RenderAndBind(query, profile);
        object Command(BoundCommand<int> cmd) => cmd.AsCommand();
        object Cardinality(Query<int> query, OrmSession session) => query.SingleAsync(session);
        int Nested(OrmSession inner, OrmSession outer) =>
            Sql.Select(Sql.Value(Sql.Select(Sql.One()).First(inner), SqlTypes.Int32)).First(outer);
        Query<int> Make() => Sql.Select(Sql.One());
        int Factory(OrmSession session) => Make().First(session);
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
var valueCall = tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
    .Select(call => model.GetOperation(call)).OfType<IInvocationOperation>().First(op => op.TargetMethod.Name == "Value");
var rows = new[] { Row(first, "execution.first"), Row(select, "select.projection"), Row(one, "atom.a02.one"), Row(valueCall, "atom.a02.value") };
ImmutableArray<ProfileCandidate> profiles = [new("lite", SqliteProfile.Create(), "fixture"),
    new("pg", PostgreSqlProfile.Create(), "fixture"), new("my", MySqlProfile.Create(0), "fixture"),
    new("ma", MariaDbProfile.Create(0), "fixture")];
ImmutableArray<FrontendSite> Analyze(IEnumerable<MethodBinding> bindings, SqlPrecompilePolicy policy, ImmutableArray<string>? defaults = null) =>
    FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(tree.GetText().GetChecksum().AsSpan()),
        policy, profiles, bindings, (method, binding) => new[] { first, select, one, valueCall }.Any(call =>
            SymbolEqualityComparer.Default.Equals(KnownMethodMatcher.Definition(call.TargetMethod), method) &&
            method.GetDocumentationCommentId() == binding.DocumentationId), default, defaults);
void Check(bool value, string reason)
{
    if (!value) throw new InvalidOperationException(reason);
}
var suite = args.FirstOrDefault() ?? "all";
FamilyRenderParity.Begin(suite);
if (args.Length == 2) DocumentPathPolicyFixture.Verify(compilation.RemoveAllSyntaxTrees(), profiles, args[1]);
if (suite is "all" or "retained-values") RetainedValuesCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
var sites = Analyze(rows, SqlPrecompilePolicy.Auto);
if (suite is "all" or "semantics" or "catalog-extensions") ExtensionProtocolCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite == "dto-projections")
{
    DtoProjectionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    NestedProjectionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
}
if (suite == "schema-contract") SchemaCases.Run(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite == "ddl-declarations") StructuralDdlCases.VerifyDeclarations(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "ddl-model") StructuralDdlCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "binding")
{
    Check(sites.Length == 17, "Unrelated lookalike should be ignored.");
    ReusableTemplateCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    MethodIdentityCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    VariadicPredicateCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    TextualMembershipCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    StreamFrameCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ScopedPolicyCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ContextBoundaryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    OrderedDtoCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ReboundQueryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    FiniteQueryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    var emptyDefaults = Analyze(rows, SqlPrecompilePolicy.Auto, []);
    Check(emptyDefaults[0].Plan?.ProfileCandidates is [{ Name: "lite" }] &&
        emptyDefaults[1].Diagnostic is { Code: "ORMPC027", Severity: ProtocolSeverity.Info },
        "An explicit selection must work with empty defaults; an unselected site must report its miss.");
    Check(Analyze(rows, SqlPrecompilePolicy.Require, [])[1].Diagnostic is { Code: "ORMPC027", Severity: ProtocolSeverity.Error },
        "An unselected required site needs at least one default.");
    Check(sites.Skip(9).Take(5).All(s => s.Diagnostic is { Code: "ORMPC002", OperationId: not null }),
        "Unbound render, bind, command construction and cardinality sites must retain their identity.");
    Check(sites.Skip(14).Take(2).All(s => s is { Plan: null, Diagnostic.Code: "ORMPC020", Diagnostic.Severity: ProtocolSeverity.Info }) &&
        Analyze(rows, SqlPrecompilePolicy.Require).Skip(14).Take(2).All(s => s.Diagnostic?.Severity == ProtocolSeverity.Error),
        "Nested query receiver/value regions must stay original until one complete rewrite is proved.");
    Check(sites[16].Diagnostic?.Code == "ORMPC003", "A business factory is an unproved query origin.");
    var foreignRow = rows[2] with { DeclaringAssembly = new AssemblyIdentity("OtherProduct") };
    Check(Analyze([.. rows, foreignRow], SqlPrecompilePolicy.Auto)[0].Plan is not null,
        "Documentation IDs from different assemblies must not collide in the catalogue.");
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
    LocalQueryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    BufferedTerminalCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    CardinalityCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    var captured = sites[6].Plan!;
    var captureInputs = captured.EvaluationGroups.Single().Inputs;
    Check(captured.EvaluationSteps.Select(s => s.Kind).SequenceEqual([EvaluationStepKind.Value, EvaluationStepKind.Value,
        EvaluationStepKind.Capture, EvaluationStepKind.TerminalArgument, EvaluationStepKind.Binding]), "The snapshot moved.");
    Check(source.Substring(captureInputs[0].SourceSpan.Start, captureInputs[0].SourceSpan.Length) == "checked((int)read())",
        "Checked conversion source was lost.");
    Check(sites[7].Plan!.EvaluationSteps[0].Kind == EvaluationStepKind.TerminalArgument &&
        sites[7].Plan!.EvaluationGroups.Single().Inputs.Select(i => i.ParameterOrdinal).SequenceEqual([1, 0]),
        "Static named arguments moved across their original operation.");
    Check(sites[8].Diagnostic?.Code == "ORMPC012", "Opaque descriptor getter must remain at runtime.");
    Check(plan.BindingBoundaries.Single().Operation.ParameterOrdinals.SequenceEqual([1, 0]), "Named argument order changed.");
}
if (suite is "all" or "semantics" or "documents")
{
    ArrayQueryCases.VerifyAdvancedJson(compilation.RemoveAllSyntaxTrees(), profiles);
    DocumentFieldCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyDocumentOutcomeModels(compilation.RemoveAllSyntaxTrees(), profiles);
}

if (suite is "all" or "semantics" or "record-origins")
    ArrayQueryCases.VerifyRecordOrigins(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "query-fields")
    StructuralJoinCases.VerifyQueryFields(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "joins")
    StructuralJoinCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "filters")
    StructuralJoinCases.VerifyFilters(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "grouping")
    StructuralJoinCases.VerifyGrouping(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "sources")
    StructuralJoinCases.VerifySources(compilation.RemoveAllSyntaxTrees(), profiles);

if (suite is "all" or "semantics" or "select-models")
    StructuralJoinCases.VerifySelections(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "routines")
    RoutineMetadataCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "record-values")
    RelationColumnCases.VerifyRecords(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "relation-columns")
    RelationColumnCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "declared-fragments") DeclaredFragmentCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "function-outputs")
    TableFunctionOutputCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "typed-atoms") StructuralDdlCases.VerifyTypedAtoms(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "extended-literals" or "typed-atoms" or "parameter-atoms") ExtendedLiteralCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "insert-text") ScalarFunctionCases.VerifyInsertText(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "array-values") ArrayQueryCases.VerifyArrayValues(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "parameter-atoms") ParameterHandleCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite == "parameter-atoms") ExplicitListCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "frozen-atoms") ArrayQueryCases.VerifyCheckedAtoms(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "converted-atoms") ArrayQueryCases.VerifyConvertedAtoms(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite == "bit-positions") ScalarFunctionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles, bitPositionsOnly: true);
if (suite is "all" or "semantics" or "series")
    GenerateSeriesCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "sampling")
    TableSamplingCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "locks")
    StructuralJoinCases.VerifyLocks(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "subqueries")
    StructuralJoinCases.VerifySubqueries(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "delta-images")
    DeltaImageCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "cte-queries")
{
    var basis = compilation.RemoveAllSyntaxTrees();
    StructuralJoinCases.VerifyCteQueries(basis, profiles);
    FixedCteProjectionCases.Verify(basis, profiles);
}
if (suite is "all" or "semantics" or "write-sources")
    WriteSourceCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "returning-models")
    ReturningModelCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "mutation-collections")
    MutationCollectionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "assignment-inputs")
    MutationAssignmentInputCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "command-entries")
    BoundCommandEntryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "explicit-mutations")
{
    ExplicitMutationCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    BoundNoInputCommandCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
}
if (suite is "all" or "semantics" or "mutation-limits")
    MutationLimitCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "mutation-identity")
    MutationIdentityCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "locators")
    PhysicalLocatorCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
if (suite is "all" or "semantics" or "percentiles")
    PercentileCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);

if (suite is "all" or "semantics" or "postgres")
{
    PostgresDeclarationCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    PostgresRangePredicateCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyAdvancedRanges(compilation.RemoveAllSyntaxTrees(), profiles);
    PostgresFactoryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    PortableDomainCarrierCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    OptionalNetworkCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    RegisteredNetworkCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ReferenceDomainCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    DeclaredLabelCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    QualifiedExtensionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    PostgresEnumCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    PostgresDomainStoreCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
}
if (suite is "all" or "semantics" or "session-control")
{
    StaticBlockCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    SessionControlCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ExplicitSettingCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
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
    foreach (var profile in profiles)
    {
        var plan = sites[6].Plan!;
        var actual = plan.Variants.Single().Templates[profile.Name];
        var expected = SqlRenderer.Render(Sql.Select(Sql.Value(437, SqlTypes.Int32)), profile.Profile);
        var occurrence = actual.Parameters.Single();
        Check(actual.Sql == expected.Sql && actual.TemplateId == expected.Id &&
            occurrence with { Slot = expected.Parameters[0].Slot } == expected.Parameters[0] &&
            plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap is
            [{ OccurrenceOrdinal: 0, SourceKind: TokenSourceKind.CaptureSlot, SourceId: 0, ElementIndex: -1 }],
            "Captured SQL/parameter provenance changed on " + profile.Name);
    }
    FilteredScalarCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ScalarComparisonCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ScalarExpressionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    StaticDdlCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    DeclaredCommandCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    TextMeasureCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    VariableRowCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    RowComparisonCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    RowSubqueryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    OrderedCursorCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    WindowQueryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyDocumentConstructors(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyDocumentTables(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyScalarComparisons(compilation.RemoveAllSyntaxTrees(), profiles);
ExplicitListCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifySetAggregates(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyAggregateSeparators(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyDocumentAccess(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyXml(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyComposite(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyTemporal(compilation.RemoveAllSyntaxTrees(), profiles);
ArrayQueryCases.VerifyRoutines(compilation.RemoveAllSyntaxTrees(), profiles);
ArrayQueryCases.VerifyOperators(compilation.RemoveAllSyntaxTrees(), profiles);
WindowQueryCases.VerifyTextParameters(compilation.RemoveAllSyntaxTrees(), profiles);
ArrayQueryCases.VerifyCaseModels(compilation.RemoveAllSyntaxTrees(), profiles);
WindowQueryCases.VerifyConditionalParameters(compilation.RemoveAllSyntaxTrees(), profiles);
ArrayQueryCases.VerifyTextPatterns(compilation.RemoveAllSyntaxTrees(), profiles);
ArrayQueryCases.VerifyModelCollections(compilation.RemoveAllSyntaxTrees(), profiles);
    ArrayQueryCases.VerifyDocumentInputs(compilation.RemoveAllSyntaxTrees(), profiles);
    ScalarFunctionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    PromotedArithmeticCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    LiftedArithmeticCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    WindowQueryCases.VerifyDeclaredArithmetic(compilation.RemoveAllSyntaxTrees(), profiles);
    ScalarValueCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    DtoProjectionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    NestedProjectionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    RowOperandReadCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ConditionalProjectionCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    ScalarLiteralCases.Verify(compilation.RemoveAllSyntaxTrees(), profiles);
    SchemaCases.Run(compilation.RemoveAllSyntaxTrees(), profiles);
    ClrIdentityCases.Verify(compilation.RemoveAllSyntaxTrees());
}

FamilyRenderParity.Verify();
Console.WriteLine("Passed frontend host checks for suite " + suite + ".");
