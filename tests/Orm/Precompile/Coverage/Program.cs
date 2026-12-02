using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Korda.Orm;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Execution;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args is ["--write-vendor-profiles", var vendorOutput])
{
    MathProfileCases.WriteConfiguration(vendorOutput, VendorProfileCases.Profiles(), "have_compress");
    return;
}
if (args is ["--write-math-profiles", var output])
{
    MathProfileCases.WriteConfiguration(output);
    return;
}
if (args.Length is not (4 or 5)) throw new ArgumentException("Expected staged catalogue, corpus case path, profile selectors and row-field sources.");
var directory = args[0];
var catalog = CatalogLoader.Load(directory);
using var fixture = JsonDocument.Parse(File.ReadAllBytes(args[1]));
var test = fixture.RootElement;
var expression = test.GetProperty("Source").GetString();
var source = $$"""
    using Korda.Orm;
    using Korda.Orm.Execution;
    class Consumer {
        int Read(OrmSession session) => {{expression}};
        int Named(OrmSession session) => QueryExecutionExtensions.First(session: session, query: Sql.Select(field: Sql.One()));
        int Capture(OrmSession session, int value) => Sql.Select(Sql.Value(type: SqlTypes.Int32, value: value)).First(session);
        int ReadFirstOrDefault(OrmSession session, Query<int> query) => query.FirstOrDefault(session);
        int ReadSingle(OrmSession session, Query<int> query) => query.Single(session);
        int ReadSingleOrDefault(OrmSession session, Query<int> query) => query.SingleOrDefault(session);
        System.Threading.Tasks.Task<int> FirstAsync(OrmSession s, Query<int> q) => q.FirstAsync(s);
        System.Threading.Tasks.Task<int> FirstOrDefaultAsync(OrmSession s, Query<int> q) => q.FirstOrDefaultAsync(s);
        System.Threading.Tasks.Task<int> SingleAsync(OrmSession s, Query<int> q) =>
            QueryExecutionExtensions.SingleAsync(cancellationToken: default, query: q, session: s);
        System.Threading.Tasks.Task<int> SingleOrDefaultAsync(OrmSession s, Query<int> q) => q.SingleOrDefaultAsync(s, default);
        System.Threading.Tasks.Task<int> BoundAsync(OrmSession s, BoundCommand<int> cmd) => cmd.SingleAsync(s);
        int BoundFirstOrDefault(OrmSession session, BoundCommand<int> command) => command.FirstOrDefault(session);
        int BoundSingle(OrmSession session, BoundCommand<int> command) => command.Single(session);
        int BoundSingleOrDefault(OrmSession session, BoundCommand<int> command) => command.SingleOrDefault(session);
        System.Collections.Generic.List<int> ReadList(OrmSession s, Query<int> q) => q.ToList(s);
        System.Threading.Tasks.Task<System.Collections.Generic.List<int>> ReadListAsync(OrmSession s, Query<int> q) => q.ToListAsync(s, default);
        System.Collections.Generic.List<int> BoundList(OrmSession s, BoundCommand<int> command) => command.ToList(s);
        System.Threading.Tasks.Task<System.Collections.Generic.List<int>> BoundListAsync(OrmSession s, BoundCommand<int> command) => command.ToListAsync(s);
        int ExecuteDdl(OrmSession session, DdlCommand ddl) => ddl.Execute(session);
        int ExecuteMutation(OrmSession session, Mutation mutation) => mutation.Execute(session);
        int ExecuteStatement(OrmSession session, SqlStatement statement) => statement.Execute(session);
        int BoundMappedSingle(OrmSession session, BoundCommand<int> command, CompiledMapping<int> mapping) => command.Single(session, mapping);
        int Foreign() => One();
        int One() => 2;
    }
    """;
var tree = CSharpSyntaxTree.ParseText(source);
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Distinct().Select(p => MetadataReference.CreateFromFile(p));
var compilation = CSharpCompilation.Create("Independent", [tree], references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
Check(errors.Length == 0, string.Join("\n", errors.AsEnumerable()));
if (args is [_, _, "insert-models", var insertModels])
{
    DegreeSourceCases.Verify(insertModels, "insert-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "insert-inputs", var insertInputs])
{
    DegreeSourceCases.Verify(insertInputs, "insert-inputs.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "write-sets", var writeSets])
{
    DegreeSourceCases.Verify(writeSets, "write-sets.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "declared-fragments", var declaredFragments])
{
    DegreeSourceCases.Verify(declaredFragments, "declared-fragment-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "text-functions", var textFunctions])
{
    DegreeSourceCases.Verify(textFunctions, "text-function-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "operator-models", var operatorModels])
{
    DegreeSourceCases.Verify(operatorModels, "operator-model-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "declared-values", var declaredValues])
{
    DegreeSourceCases.VerifyDeclaredValues(declaredValues, compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "write-limits", var writeLimits])
{
    DegreeSourceCases.Verify(writeLimits, "write-limits.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "insert-arbiters", var insertArbiters])
{
    DegreeSourceCases.Verify(insertArbiters, "insert-arbiters.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "write-relations", var writeRelations])
{
    DegreeSourceCases.Verify(writeRelations, "write-relations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "returning-sources", var returningSources])
{
    DegreeSourceCases.Verify(returningSources, "returning-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "update-row-degrees", var updateRowDegrees])
{
    DegreeSourceCases.Verify(updateRowDegrees, "update-row-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "write-predicates", var writePredicates])
{
    DegreeSourceCases.Verify(writePredicates, "write-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "merge-key-only", var mergeKeyOnly])
{
    DegreeSourceCases.Verify(mergeKeyOnly, "merge-key-only.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "merge-models", var mergeModels])
{
    DegreeSourceCases.Verify(mergeModels, "merge-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "merge-assignments", var mergeAssignments])
{
    DegreeSourceCases.Verify(mergeAssignments, "merge-assignments.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "merge-predicates", var mergePredicates])
{
    DegreeSourceCases.Verify(mergePredicates, "merge-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "merge-degrees", var mergeDegrees])
{
    DegreeSourceCases.Verify(mergeDegrees, "merge-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "order-metadata", var orderMetadata])
{
    DegreeSourceCases.Verify(orderMetadata, "order-metadata.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "vendor-binary-sources", var binarySources])
{
    DegreeSourceCases.Verify(binarySources, "vendor-binary-sources.json", compilation.RemoveAllSyntaxTrees(), catalog, selectedProfiles: VendorProfileCases.Profiles());
    return;
}
if (args is [_, _, "numeric-scalars", var numericScalars])
{
    DegreeSourceCases.Verify(numericScalars, "numeric-scalar-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "numeric-fields", var numericSources])
{
    DegreeSourceCases.Verify(numericSources, "numeric-field-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "sort-keys", var sortKeys])
{
    DegreeSourceCases.Verify(sortKeys, "sort-keys.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "compound-sources", var compoundSources])
{
    DegreeSourceCases.Verify(compoundSources, "compound-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "page-declarations", var pageDeclarations])
{
    DegreeSourceCases.Verify(pageDeclarations, "page-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "order-declarations", var orderDeclarations])
{
    DegreeSourceCases.Verify(orderDeclarations, "order-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "series-declarations", var seriesDeclarations])
{
    DegreeSourceCases.Verify(seriesDeclarations, "series-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "seek-declarations", var seekDeclarations])
{
    DegreeSourceCases.Verify(seekDeclarations, "seek-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "locator-sources", var locatorSources])
{
    DegreeSourceCases.Verify(locatorSources, "locator-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "result-function-sources", var resultFunctions])
{
    DegreeSourceCases.VerifyResultFunctions(resultFunctions, compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "table-function-sources", var tableFunctions])
{
    DegreeSourceCases.Verify(tableFunctions, "table-function-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "filtered-table-sources", var tableFilters])
{
    DegreeSourceCases.Verify(tableFilters, "filtered-table-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "with-query-sources", var withQueries])
{
    DegreeSourceCases.Verify(withQueries, "with-query-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "explicit-setting-sources", var settingSources])
{
    DegreeSourceCases.Verify(settingSources, "explicit-setting-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "routine-control-sources", var routineControls])
{
    DegreeSourceCases.Verify(routineControls, "routine-control-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "value-relation-sources", var valueRelations])
{
    DegreeSourceCases.Verify(valueRelations, "value-relation-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "sample-declarations", var samples])
{
    DegreeSourceCases.Verify(samples, "sample-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "table-alias-hint-sources", var aliasHints])
{
    DegreeSourceCases.Verify(aliasHints, "table-alias-hint-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "grouping-sources", var groupingSources])
{
    DegreeSourceCases.Verify(groupingSources, "grouping-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "with-mutation-sources", var withMutations])
{
    DegreeSourceCases.Verify(withMutations, "with-mutation-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "insert-degrees", var insertDegrees])
{
    DegreeSourceCases.Verify(insertDegrees, "insert-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "select-filters", var selectFilters])
{
    DegreeSourceCases.Verify(selectFilters, "select-filters.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "join-models", var joinModels])
{
    DegreeSourceCases.Verify(joinModels, "join-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "join-division", var division])
{
    DegreeSourceCases.Verify(division, "join-division.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "join-keys", var keys])
{
    DegreeSourceCases.Verify(keys, "join-keys.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "join-predicates", var joinPredicates])
{
    DegreeSourceCases.Verify(joinPredicates, "join-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "qualified-joins", var joins])
{
    DegreeSourceCases.Verify(joins, "qualified-joins.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "aggregate-factories", var factories])
{
    DegreeSourceCases.Verify(factories, "aggregate-factories.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "document-models", var documentModels])
{
    DegreeSourceCases.Verify(documentModels, "document-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "document-functions", var documentFunctions])
{
    DegreeSourceCases.Verify(documentFunctions, "document-functions.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "document-operands", var documentOperands])
{
    DegreeSourceCases.Verify(documentOperands, "document-operands.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "analytic-sources", var analyticDirectory])
{
    foreach (string family in new[] { "e00", "e10" })
        DegreeSourceCases.Verify(analyticDirectory, family + "-analytic-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "window-frame-sources", var windows])
{
    DegreeSourceCases.Verify(windows, "window-frame-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "aggregate-sources", var aggregates])
{
    DegreeSourceCases.Verify(aggregates, "aggregate-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "field-predicates", var predicates])
{
    DegreeSourceCases.Verify(predicates, "field-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
    DegreeSourceCases.Verify(predicates, "unique-constraints.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "scalar-selects", var scalarSelects])
{
    DegreeSourceCases.Verify(scalarSelects, "scalar-select.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "select-degrees", var selectDegrees])
{
    DegreeSourceCases.Verify(selectDegrees, "select-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "cte-queries", var cteQueries])
{
    DegreeSourceCases.Verify(cteQueries, "cte-prefix-queries.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "relational-metadata", var relationalMetadata])
{
    DegreeSourceCases.Verify(relationalMetadata, "relational-metadata.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "array-xml-declarations", var arrayXml])
{
    DegreeSourceCases.Verify(arrayXml, "array-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    DegreeSourceCases.Verify(arrayXml, "xml-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "index-view-ddl-sources", var indexViews])
{
    foreach (string family in new[] { "d04", "d05" })
        DegreeSourceCases.Verify(indexViews, family + "-index-view-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "comment-grant-sources", var commentGrants])
{
    foreach (string family in new[] { "d08", "d09" })
        DegreeSourceCases.Verify(commentGrants, family + "-comment-grant-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "sequence-constraint-sources", var sequenceConstraints])
{
    foreach (string name in new[] { "sequence-sources.json", "constraint-sources.json", "implicit-key-sources.json" })
        DegreeSourceCases.Verify(sequenceConstraints, name, compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "object-ddl-sources", var objectDdl])
{
    foreach (string family in new[] { "d02", "d03" })
        DegreeSourceCases.Verify(objectDdl, family + "-object-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "table-ddl-sources", var tableDdl])
{
    DegreeSourceCases.Verify(tableDdl, "table-ddl-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}

if (args is [_, _, "condition-sources", var conditionSources])
{
    DegreeSourceCases.Verify(conditionSources, "condition-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "pattern-and-case", var patternCaseSources])
{
    DegreeSourceCases.Verify(patternCaseSources, "pattern-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    DegreeSourceCases.Verify(patternCaseSources, "case-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "value-cast-sources", var valueCastSources])
{
    DegreeSourceCases.Verify(valueCastSources, "value-cast-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "field-metadata", var fieldMetadata])
{
    DegreeSourceCases.Verify(fieldMetadata, "field-metadata.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "cte-degrees", var cteDegrees])
{
    DegreeSourceCases.Verify(cteDegrees, "cte-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
if (args is [_, _, "foreign-keys", var foreignKeyCases])
{
    ForeignKeyDegreeCases.Verify(foreignKeyCases, compilation.RemoveAllSyntaxTrees(), catalog);
    return;
}
PublicInventory.Verify(compilation, directory);
if (args.Length == 5)
{
    var language = compilation.References.Single(r => compilation.GetAssemblyOrModuleSymbol(r)?.Name == "Korda.Orm.Language");
    var expanded = compilation.ReplaceReference(language, MetadataReference.CreateFromFile(Path.GetFullPath(args[4])));
    try
    {
        PublicInventory.Verify(expanded, directory);
        throw new Exception("A newly emitted overload in the real Language assembly passed source-family coverage.");
    }
    catch (InvalidDataException e) when (e.Message.Contains("M:Korda.Orm.Sql.One(System.Int32)", StringComparison.Ordinal)) { }
}
FixedRowFieldCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.Comparison);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.Range);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.Subquery);
ScalarOperatorCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.Membership);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.VariableRange);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.VariableComparison);
FixedRowPredicateCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog, FixedRowPredicateCases.Kind.VariableMembership);
RowConstructionCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
DocumentSourceCases.Verify(Path.Combine(args[3], "document-tables"), compilation.RemoveAllSyntaxTrees(), catalog);
NestedRowMappingCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
TableLikeSourceCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
SelectRecordBoundCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "field-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "document-operands.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "document-functions.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "document-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "aggregate-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "aggregate-factories.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "unique-constraints.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "scalar-select.json", compilation.RemoveAllSyntaxTrees(), catalog);
SerializedSourceCases.Verify(Path.Combine(args[3], "serialized"), compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "select-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "seek-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "order-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "page-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "compound-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "order-metadata.json", compilation.RemoveAllSyntaxTrees(), catalog);
MathProfileCases.WriteConfiguration(Path.Combine(args[3], "vendor-profiles.json"), VendorProfileCases.Profiles(), "have_compress");
DegreeSourceCases.Verify(args[3], "vendor-binary-sources.json", compilation.RemoveAllSyntaxTrees(), catalog, selectedProfiles: VendorProfileCases.Profiles());
DegreeSourceCases.Verify(args[3], "numeric-scalar-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "numeric-field-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "sort-keys.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "with-mutation-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "grouping-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "with-query-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "series-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "routine-control-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "explicit-setting-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "value-relation-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "table-alias-hint-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "sample-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "filtered-table-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "locator-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.VerifyResultFunctions(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "table-function-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "insert-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "merge-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "merge-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "merge-assignments.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "merge-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "write-predicates.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "update-row-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "returning-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "write-relations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "insert-arbiters.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "insert-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "insert-inputs.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "write-sets.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "write-limits.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "merge-key-only.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "cte-prefix-queries.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "relational-metadata.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "pattern-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "condition-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
foreach (string family in new[] { "e00", "e10" })
    DegreeSourceCases.Verify(args[3], family + "-analytic-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "declared-fragment-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "text-function-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "operator-model-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "window-frame-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.VerifyDeclaredValues(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "array-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "xml-declarations.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "table-ddl-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
foreach (string family in new[] { "d02", "d03" })
    DegreeSourceCases.Verify(args[3], family + "-object-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
foreach (string family in new[] { "d04", "d05" })
    DegreeSourceCases.Verify(args[3], family + "-index-view-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
foreach (string family in new[] { "d08", "d09" })
    DegreeSourceCases.Verify(args[3], family + "-comment-grant-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
foreach (string name in new[] { "sequence-sources.json", "constraint-sources.json", "implicit-key-sources.json" })
    DegreeSourceCases.Verify(args[3], name, compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "case-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "value-cast-sources.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "field-metadata.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(args[3], "cte-degrees.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(Path.Combine(args[3], "join-models"), "join-models.json", compilation.RemoveAllSyntaxTrees(), catalog);
DegreeSourceCases.Verify(Path.Combine(args[3], "select-filters"), "select-filters.json", compilation.RemoveAllSyntaxTrees(), catalog);
ForeignKeyDegreeCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
NestedCollectionCases.Verify(Path.Combine(args[3], "multisets"), compilation.RemoveAllSyntaxTrees(), catalog);
RowPredicateSourceCases.Verify(args[3], compilation.RemoveAllSyntaxTrees(), catalog);
ScalarOperatorCases.Verify(Path.Combine(args[3], "math"), compilation.RemoveAllSyntaxTrees(), catalog, sqliteMath: true);
foreach (var (id, operation) in new[]
{
    ("M:Korda.Orm.SqlRenderer.Render(Korda.Orm.SqlStatement,Korda.Orm.SqlProfile,Korda.Orm.RenderShape)", "execution.render"),
    ("M:Korda.Orm.SqlRenderer.Render(Korda.Orm.Mutation,Korda.Orm.SqlProfile,Korda.Orm.RenderShape)", "execution.render"),
    ("M:Korda.Orm.SqlRenderer.RenderAndBind(Korda.Orm.Mutation,Korda.Orm.SqlProfile,Korda.Orm.ParameterValues)", "execution.render-and-bind"),
    ("M:Korda.Orm.RenderedMutationTemplate.Bind(Korda.Orm.ParameterValues)", "execution.bind"),
    ("M:Korda.Orm.Execution.MutationExecutionExtensions.Execute(Korda.Orm.BoundMutation,Korda.Orm.Execution.OrmSession)", "execution.execute"),
    ("M:Korda.Orm.Execution.MutationExecutionExtensions.ExecuteAsync(Korda.Orm.BoundMutation,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)", "execution.execute-async"),
    ("M:Korda.Orm.SqlRenderer.Render``1(Korda.Orm.Query{``0},Korda.Orm.SqlProfile,Korda.Orm.RenderShape)", "execution.render"),
    ("M:Korda.Orm.SqlRenderer.RenderAndBind``1(Korda.Orm.Query{``0},Korda.Orm.SqlProfile,Korda.Orm.ParameterValues)", "execution.render-and-bind"),
    ("M:Korda.Orm.TemplateBindingExtensions.Bind``1(Korda.Orm.RenderedTemplate{``0},Korda.Orm.ParameterValues)", "execution.bind"),
    ("M:Korda.Orm.Execution.QueryExecutionExtensions.First``1(Korda.Orm.BoundCommand{``0},Korda.Orm.Execution.OrmSession)", "execution.first"),
    ("M:Korda.Orm.Sql.Param``1(System.String,Korda.Orm.SqlType{``0})", "atom.a02.param"),
    ("M:Korda.Orm.Sql.Value``1(Korda.Orm.Param{``0})", "atom.a02.value")
})
{
    var symbol = DocumentationCommentId.GetSymbolsForDeclarationId(id, compilation).OfType<IMethodSymbol>().Single();
    var row = catalog.Bindings.Single(binding => catalog.Matches(symbol, binding));
    Check(row.OperationId == operation, "Incorrect explicit scalar execution binding for " + id);
}
ScalarBindingCases.Verify(compilation, catalog);
FixedBoundaryCases.Verify(compilation, Path.GetDirectoryName(args[1])!, catalog);
FrameEvaluationCases.Verify(compilation, Path.GetDirectoryName(args[1])!, catalog);
QuantifiedTruthCases.Verify(compilation, Path.GetDirectoryName(args[1])!, catalog);
BookAuthorLoweringCases.Verify(compilation, Path.GetDirectoryName(args[1])!, catalog);
ProfileBoundaryCases.Verify(compilation, catalog);
UnavailableSyntaxCases.Verify(compilation, catalog);
var model = compilation.GetSemanticModel(tree);
var expected = test.GetProperty("Operations").EnumerateArray().Select(e => e.GetString()!).ToHashSet();
foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
{
    var seen = new HashSet<string>();
    foreach (var call in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
    {
        var symbol = (IMethodSymbol)model.GetSymbolInfo(call).Symbol!;
        var binding = catalog.Bindings.SingleOrDefault(b => catalog.Matches(symbol, b));
        if (method.Identifier.ValueText == "Foreign")
            Check(binding is null, "A foreign method was accepted");
        else
        {
            seen.Add(binding?.OperationId ?? throw new Exception("Unbound public operation " + symbol));
            if (method.Identifier.ValueText.StartsWith("Bound", StringComparison.Ordinal))
                Check(binding.EvaluationRecipeId == "terminal.bound-command", "A bound receiver selected the query ABI");
            var commandReceiver = method.Identifier.ValueText switch
            {
                "ExecuteDdl" => "DdlCommand",
                "ExecuteMutation" => "Mutation",
                "ExecuteStatement" => "Statement",
                _ => null
            };
            if (commandReceiver is not null)
                Check(binding.OperationId == "execution.execute" && binding.ReceiverRole.ToString() == commandReceiver,
                    $"The original Execute receiver {symbol} selected {binding.ReceiverRole} instead of {commandReceiver}.");
            if (binding.OperationId == "atom.a02.value")
            {
                var operation = (Microsoft.CodeAnalysis.Operations.IInvocationOperation)model.GetOperation(call)!;
                var actual = operation.Arguments.Select(arg => binding.ParameterRoles[arg.Parameter!.Ordinal].Role);
                Check(actual.SequenceEqual([Korda.Orm.Compiler.Model.ArgumentRole.SqlTypeReference,
                    Korda.Orm.Compiler.Model.ArgumentRole.RuntimeValue]), "Named capture reordered into declaration order");
            }
        }
    }
    if (method.Identifier.ValueText is "Read" or "Named")
        Check(seen.SetEquals(expected), "Static, reduced or named operation mismatch");
    string? endpoint = method.Identifier.ValueText switch
    {
        "BoundFirstOrDefault" or "ReadFirstOrDefault" => "execution.first-or-default", "BoundSingle" or "BoundMappedSingle" or "ReadSingle" => "execution.single",
        "BoundSingleOrDefault" or "ReadSingleOrDefault" => "execution.single-or-default",
        "ReadList" or "BoundList" => "execution.to-list", "ReadListAsync" or "BoundListAsync" => "execution.to-list-async",
        "FirstAsync" => "execution.first-async", "FirstOrDefaultAsync" => "execution.first-or-default-async",
        "BoundAsync" or "SingleAsync" => "execution.single-async", "SingleOrDefaultAsync" => "execution.single-or-default-async", _ => null
    };
    if (endpoint is not null) Check(seen.SetEquals([endpoint]), "Wrong cardinality endpoint: " + endpoint);
    if (method.Identifier.ValueText == "Capture")
        Check(seen.SetEquals(["atom.a02.value", "select.projection", "execution.first"]), "Missing typed capture recipe");
}

using var captures = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(args[1])!, "IntegerCaptures.json")));
IntegerCaptureCases.VerifySource(captures.RootElement, compilation, catalog);
var result = test.GetProperty("Result");
foreach (var key in args[2].Split(','))
{
    var profile = key switch
    {
        "postgres18" => PostgreSqlProfile.Create(), "sqlite" => SqliteProfile.Create(),
        "mysql84" => MySqlProfile.Create(0), "mariadb118" => MariaDbProfile.Create(0),
        _ => throw new ArgumentException("Unknown profile " + key)
    };
    IntegerCaptureCases.Verify(captures.RootElement, key, profile);
    var template = SqlRenderer.Render(Sql.Select(Sql.One()), profile);
    Check(template.Sql == test.GetProperty("Profiles").GetProperty(key).GetString(), $"{key} SQL: {template.Sql}");
    Check(template.Parameters.IsEmpty && template.ListParameters.IsEmpty, "Constant generated a bind slot");
    var column = template.Result.Columns.Single();
    Check(column.Alias == result.GetProperty("Alias").GetString() && column.Type.Id.Value == result.GetProperty("SqlType").GetString()
        && column.Type.Nullability.ToString() == result.GetProperty("Nullability").GetString(), "Wrong scalar result");
}

var bytes = File.ReadAllBytes(Path.Combine(directory, "method-bindings.json"));
JsonObject Bindings() => JsonNode.Parse(bytes)!.AsObject();
var duplicate = Bindings();
var rows = duplicate["Bindings"]!.AsArray();
rows.Add(rows[0]!.DeepClone());
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(duplicate.ToJsonString())), "duplicate symbol");
var bad = Bindings();
bad["Bindings"]![0]!["GenericArity"] = -1;
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(bad.ToJsonString())), "negative arity");
var getControlName = rows.Single(row =>
    (string?)row!["DocumentationId"] == "M:Korda.Orm.ControlStatementModel.GetName(Korda.Orm.SqlStatement)")!.DeepClone();
var controlNames = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(getControlName) };
getControlName["ReceiverOperations"]![0]!["OperationId"] = "r02.model.savepoint.name";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(controlNames.ToJsonString())), "release and savepoint control receiver mix-up");

var constraintFields = rows.Single(row => (string?)row!["DocumentationId"] ==
    "M:Korda.Orm.DdlModel.GetFields(Korda.Orm.SqlConstraint)")!.DeepClone();
var constraintRoutes = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(constraintFields) };
constraintFields["ReceiverOperations"]![0]!["OperationId"] = "model.d07.uniquekey.GetFields";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(constraintRoutes.ToJsonString())), "constraint receiver mix-up");

var ddlFlag = rows.Single(row => (string?)row!["DocumentationId"] ==
    "M:Korda.Orm.DdlModel.WithIfExists``1(Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Drop,``0},System.Boolean)")!.DeepClone();
var ddlFlagRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(ddlFlag) };
ddlFlag["ReceiverOperations"]![0]!["OperationId"] = ddlFlag["ReceiverOperations"]![1]!["OperationId"]!.DeepClone();
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(ddlFlagRows.ToJsonString())), "a DROP model cannot claim another DDL object's operation");
ddlFlag.AsObject().Remove("ReceiverOperations");
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(ddlFlagRows.ToJsonString())), "a generic DDL model requires all reviewed receivers");

var aggregateOrder = rows.First(row => (string?)row!["DeclaringType"] == "Korda.Orm.AggregateModifierOperations" &&
    (string?)row["MethodName"] == "OrderBy")!.DeepClone();
var orderRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(aggregateOrder) };
aggregateOrder["ReceiverOperations"]![2]!["AvailabilityId"] = "aggregate.modifier.orderBy";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(orderRows.ToJsonString())), "the ordered aggregate requires the combined-aggregate availability");

var sequenceOptionsRow = rows.Single(row => (string?)row!["DeclaringType"] == "Korda.Orm.SqlSequence`1" && (string?)row["MethodName"] == "WithOptions")!.DeepClone();
var optionRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(sequenceOptionsRow) };
sequenceOptionsRow["ReceiverOperations"]![0]!["OperationId"] = sequenceOptionsRow["ReceiverOperations"]![1]!["OperationId"]!.DeepClone();
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(optionRows.ToJsonString())), "a sequence DDL target cannot claim a metadata use");

foreach (string id in new[] { "M:Korda.Orm.SqlNamedDeclaration.GetName", "M:Korda.Orm.TableAliases.GetAliased(Korda.Orm.TableLike)" })
{
    var metadata = rows.Single(item => (string?)item!["DocumentationId"] == id)!.DeepClone();
    var metadataRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(metadata) };
    metadata["SourceAliases"]![0] = "metadata.named.model-name";
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(metadataRows.ToJsonString())), "a name operation requires its exact pinned source alias");
    metadata.AsObject().Remove("SourceAliases");
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(metadataRows.ToJsonString())), "a name operation requires its exact pinned source alias");
}
foreach (string id in new[] {
    "M:Korda.Orm.RelationalOperations.OrderBy(Korda.Orm.WindowSpec,Korda.Orm.SortField[])",
    "M:Korda.Orm.RelationalOperations.PartitionBy(Korda.Orm.WindowSpec,Korda.Orm.IField[])" })
{
    var member = rows.Single(item => (string?)item!["DocumentationId"] == id)!.DeepClone();
    var document = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(member) };
    member["SourceAliases"]![0] = "window.frame";
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(document.ToJsonString())), "a specification replacement cannot claim a frame mutation");
    member.AsObject().Remove("SourceAliases");
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(document.ToJsonString())), "a specification method requires its model alias");
}
foreach (var carrier in new[] { "QuantifiedQuery", "QuantifiedArray" })
{
    var id = $"M:Korda.Orm.ExtendedRowOperations.Eq``1(Korda.Orm.Field{{``0}},Korda.Orm.{carrier}{{``0}})";
    var comparator = rows.Single(item => (string?)item!["DocumentationId"] == id)!.DeepClone();
    var mutated = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(comparator) };
    comparator["SourceAliases"]![0] = "atom.a05.any";
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(mutated.ToJsonString())), "a quantified comparison cannot claim the quantifier factory");
}

foreach (string sourceMethod in new[] {
    "M:Korda.Orm.Sql.InsertInto(Korda.Orm.Table,Korda.Orm.IField[])",
    "M:Korda.Orm.InsertConflictOptions.OnDuplicateKeyIgnore(System.Boolean)",
    "M:Korda.Orm.InsertConflictOptions.OnDuplicateKeyUpdate(System.Boolean)" })
{
    var declaration = rows.Single(row => (string?)row!["DocumentationId"] == sourceMethod)!.DeepClone();
    var invalid = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(declaration) };
    declaration["SourceAliases"]![0] = "insert.defaults";
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(invalid.ToJsonString())), "an INSERT target or conflict action cannot authorize a default row source");
}

var converse = rows.Single(row => (string?)row!["DocumentationId"] ==
    "M:Korda.Orm.ExtendedRowOperations.Converse(Korda.Orm.Condition)")!.DeepClone();
var converseRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(converse) };
converse["SourceAliases"]![1] = "model.n01.rowisnull.read-field";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(converseRows.ToJsonString())), "a comparison converse cannot claim a null predicate operand");
converse.AsObject().Remove("SourceAliases");
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(converseRows.ToJsonString())), "a shared comparison converse must account for both scalar and row receivers");

var collectionFields = rows.Single(row => (string?)row!["DocumentationId"] ==
    "M:Korda.Orm.AggregateModel.GetAggregateFields``1(Korda.Orm.Field{``0})")!.DeepClone();
var collectionRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(collectionFields) };
collectionFields["SourceAliases"]![1] = "model.n01.multisetagg.replace-fields";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(collectionRows.ToJsonString())), "an aggregate field getter cannot replace a collection's fields");

var recordOrigin = rows.Single(row => (string?)row!["DocumentationId"] == "M:Korda.Orm.SqlTableRecord`1.get_Table")!.DeepClone();
var originRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(recordOrigin) };
recordOrigin["SourceAliases"]![0] = "model.n04.udtrecord.read-udt";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(originRows.ToJsonString())), "a table record cannot claim the UDT source");
recordOrigin.AsObject().Remove("SourceAliases");
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(originRows.ToJsonString())), "a qualified record cannot lose its shared source");

foreach (string target in new[] { "System.String,System.String[]", "Korda.Orm.SqlName,Korda.Orm.SqlName[]", "Korda.Orm.Table" })
{
    var referenceId = "M:Korda.Orm.DdlOperations.References``1(Korda.Orm.SqlForeignKey{``0}," + target + ")";
    var reference = rows.Single(row => (string?)row!["DocumentationId"] == referenceId)!.DeepClone();
    var referenceRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(reference) };
    var aliases = reference["SourceAliases"]!.AsArray();
    aliases[20] = aliases[19]!.DeepClone();
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(referenceRows.ToJsonString())), "degree 22 cannot claim degree 21");
    reference.AsObject().Remove("SourceAliases");
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(referenceRows.ToJsonString())), "shared references require every fixed-degree source");
}

var qualifierRow = rows.Single(row => (string?)row!["DocumentationId"] == "M:Korda.Orm.SqlCompositePath.get_Qualifier")!.DeepClone();
var qualifierRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(qualifierRow) };
qualifierRow["ReceiverOperations"]![0]!["OperationId"] = qualifierRow["ReceiverOperations"]![1]!["OperationId"]!.DeepClone();
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(qualifierRows.ToJsonString())), "composite member qualifier cannot claim the table field");

var xmlDocument = rows.Single(row => (string?)row!["MethodName"] == "GetXmlDocumentField")!.DeepClone();
var xmlRows = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(xmlDocument) };
xmlDocument["ReceiverOperations"]![1]!["OperationId"] = xmlDocument["ReceiverOperations"]![0]!["OperationId"]!.DeepClone();
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(xmlRows.ToJsonString())), "negated XML test cannot claim the positive test operation");

var accessRow = rows.Single(row => (string?)row!["MethodName"] == "GetJsonGetElementAsTextIndex")!.DeepClone();
var jsonAccess = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(accessRow) };
accessRow["ReceiverOperations"]![1]!["AvailabilityId"] = accessRow["ReceiverOperations"]![0]!["AvailabilityId"]!.DeepClone();
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(jsonAccess.ToJsonString())), "JSONB operand cannot inherit the JSON availability");
accessRow.AsObject().Remove("ReceiverOperations");
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(jsonAccess.ToJsonString())), "missing JSON operand receiver routes");

var jsonOutcome = rows.Single(r => (string?)r!["MethodName"] == "GetJsonReturning")!.DeepClone();
var outcomeTable = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(jsonOutcome) };
jsonOutcome["ReceiverOperations"]!.AsArray().RemoveAt(4);
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(outcomeTable.ToJsonString())), "missing JSON object aggregate RETURNING receiver");
jsonOutcome.AsObject().Remove("ReceiverOperations");
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(outcomeTable.ToJsonString())), "shared JSON RETURNING cannot use a direct operation");

var jsonChange = rows.Single(r => (string?)r!["MethodName"] == "WithJsonReplaceValue")!.DeepClone();
var changeTable = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(jsonChange) };
jsonChange["ReceiverOperations"]![1]!["OperationId"] = "model.e13.jsonreplace.replace-value";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(changeTable.ToJsonString())), "JSONB replacement requires its original registry operation");

var wrapper = rows.Single(r => (string?)r!["MethodName"] == "WithConditionalWrapper")!.DeepClone();
var wrapperTable = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(wrapper) };
wrapper["ReceiverOperations"]![1]!["AvailabilityId"] = "document.json-query";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(wrapperTable.ToJsonString())), "A JSONB wrapper must select its own query availability");

var jsonNull = rows.Single(row => (string?)row!["MethodName"] == "WithJsonNullOption")!.DeepClone();
var jsonNullTable = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(jsonNull) };
jsonNull["ReceiverOperations"]!.AsArray().RemoveAt(2);
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(jsonNullTable.ToJsonString())), "JSON array subqueries require their own null-option route");

var jsonPolarity = rows.Single(row => (string?)row!["MethodName"] == "GetIsJsonField")!.DeepClone();
var polarityTable = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(jsonPolarity) };
jsonPolarity["ReceiverOperations"]![1]!["OperationId"] = "model.e13.isjson.read-field";
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(polarityTable.ToJsonString())), "The negated JSON predicate requires its own operand identity.");

var resultPolicy = rows.Single(row => (string?)row!["DocumentationId"] == JsonOutcomeBinding.ReturningId)!.DeepClone();
var resultPolicies = new JsonObject { ["FormatVersion"] = 1, ["Bindings"] = new JsonArray(resultPolicy) };
resultPolicy["ReceiverOperations"]!.AsArray().RemoveAt(3);
Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(resultPolicies.ToJsonString())), "JSON RETURNING must preserve the array query receiver.");

var first = tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
    .First(call => call.Expression.ToString().EndsWith(".First", StringComparison.Ordinal));
var firstSymbol = (IMethodSymbol)model.GetSymbolInfo(first).Symbol!;
string? firstId = (firstSymbol.ReducedFrom ?? firstSymbol).OriginalDefinition.GetDocumentationCommentId();
foreach (Action<JsonObject> corrupt in new Action<JsonObject>[] {
    row => row["ReceiverOperations"]!.AsArray().RemoveAt(2),
    row => row["ReceiverOperations"]![1]!["ReceiverKind"] = "delete",
    row => row["ReceiverOperations"]![2]!["OperationId"] = "returning.insert.fixed",
    row => row["ReceiverOperations"]![1]!["AvailabilityId"] = "returning.delete.fixed",
    row => row["OperationId"] = "returning.insert.fixed",
    row => row.Remove("ReceiverOperations"),
    row => row["ReturnType"] = "System.Void" })
{
    var metadata = Bindings();
    var fixedDegree = metadata["Bindings"]!.AsArray().Single(row => row!["ReceiverOperations"] != null && (int)row["GenericArity"]! == 22)!.AsObject();
    corrupt(fixedDegree);
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(metadata.ToJsonString())), "malformed fixed RETURNING receiver metadata");
}
foreach (Action<JsonObject> corrupt in new Action<JsonObject>[] {
    row => row["ReceiverOperations"]![0]!["AvailabilityId"] = "default",
    row => row["ReceiverOperations"]![1]!["ReceiverKind"] = "Cidr",
    row => row["EvaluationRecipeId"] = "parameter.reference",
    row => row["ParameterRoles"]![0]!["Role"] = "SqlChild" })
{
    var metadata = Bindings();
    var declared = metadata["Bindings"]!.AsArray().Single(row =>
        (string?)row!["EvaluationRecipeId"] == "postgres.declaration.capture")!.AsObject();
    corrupt(declared);
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(metadata.ToJsonString())), "malformed PostgreSQL declared capture metadata");
}
foreach (string method in new[] { "Set", "To" })
{
    var metadata = Bindings();
    var ddl = metadata["Bindings"]!.AsArray().First(row => (string?)row!["ReceiverRole"] == "DdlBuilder" &&
        (string?)row["MethodName"] == method && row["ReceiverOperations"] is JsonArray)!;
    ddl["ReceiverOperations"]!.AsArray().RemoveAt(0);
    Reject(() => MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(metadata.ToJsonString())), "missing DDL " + method + " receiver");
}
var wrong = Bindings();
wrong["Bindings"]!.AsArray().Single(row => (string?)row!["DocumentationId"] == firstId)!["ReturnType"] = "System.Void";
var altered = MethodBindingCatalog.Read(Encoding.UTF8.GetBytes(wrong.ToJsonString()));
Check(!altered.Bindings.Any(b => altered.Matches(firstSymbol, b)), "Return-type substitution satisfied the ABI");

Tamper("catalog.json", data => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("0.4.0", "0.4.1")));
Tamper("catalog.json", data => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("\"Kind\":", "\"Kind\": \"package\",\n  \"Kind\":")));
Tamper("catalog.json", data => Replace(data, "\"FormatVersion\": 1", "\"FormatVersion\": 2"));
Tamper("catalog.json", data => Replace(data, "\"RulesVersion\": \"0.3.0\"", "\"RulesVersion\": \"0.3.1\""));
Tamper("catalog.json", data => Replace(data, "\"Kind\":", "\"FutureField\": false, \"Kind\":"));
Tamper("catalog.json", data =>
{
    using var manifest = JsonDocument.Parse(data);
    string hash = manifest.RootElement.GetProperty("SourceCatalogHash").GetString()!;
    return Replace(data, hash, new string('2', 64));
});
Tamper("profiles/sqlite-3.45.json", data => Replace(data, "\"json\": \"required\"", "\"json\": \"disabled\""));
Tamper("profiles/sqlite-3.45.json", data => Replace(data, "qualify.window-filter", "qualify.unregistered-filter"));
Tamper("profiles/mysql-8.4.json", data => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("8.4.0", "8.5.0")));
Tamper("method-bindings.json", _ => bytes[..^1]);
Tamper("coverage-manifest.json", data => data[..^1]);
Console.WriteLine($"Verified {catalog.Bindings.Length} published method bindings, package integrity and selected profile renderings.");

static byte[] Replace(byte[] input, string before, string after) =>
    Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(input).Replace(before, after, StringComparison.Ordinal));

void Tamper(string path, Func<byte[], byte[]> change)
{
    var file = Path.Combine(directory, path);
    var original = File.ReadAllBytes(file);
    try
    {
        var corrupt = change(original);
        Check(!original.AsSpan().SequenceEqual(corrupt), $"Fixture did not mutate {path}");
        File.WriteAllBytes(file, corrupt);
        Reject(() => CatalogLoader.Load(directory), path);
    }
    finally { File.WriteAllBytes(file, original); }
}

static void Reject(Action action, string caseId)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code == "ORMPC026") { return; }
    throw new Exception("Accepted invalid " + caseId);
}

static void Check(bool condition, string error)
{
    if (!condition) throw new Exception(error);
}
