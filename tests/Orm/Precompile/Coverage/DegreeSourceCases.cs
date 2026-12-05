using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

internal static class DegreeSourceCases
{
    private sealed record Case(string Group, string Method, string Source, string Symbol, bool? Recursive, bool Appended,
        bool? Distinct, string? SelectedOperation, bool NoSupportedProfile, int MaterializedRecordProducers,
        string? Scenario, bool RenderAndBind, string? ExpectedDiagnostic, bool ReversedOperands);

    internal static void VerifyDeclaredValues(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var pair = new SqlFunctionSignature<int>(Sql.Name("korda_fixture_pair"), SqlTypes.Int32, "fixture.pair",
            RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor, SqlTypes.Int32.Descriptor);
        var count = new SqlFunctionSignature<long>(Sql.UnquotedName("count"), SqlTypes.Int64, "fixture.count",
            RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor);
        Verify(directory, "routine-composite-sources.json", basis, catalog,
            profile => profile.WithScalarRoutine(pair).WithAggregateRoutine(count, allowDistinct: true));
    }

    internal static void VerifyResultFunctions(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var function = new SqlTableFunctionSignature<DynamicRecord>(Sql.Name("set routines", "numbers"),
            Sql.RecordType(new IField[] { Sql.Zero().As("reading"), Sql.Literal<string?>(null, SqlTypes.NullableText).As("label") }),
            "fixture.result-function", RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor);
        var baseline = MathProfileCases.Profiles(false).Single(candidate => candidate.Profile.Family == DatabaseFamily.PostgreSql).Profile;
        var declaration = baseline.WithTableRoutine(function).Settings.Single(setting => setting.Value == "table");
        if (declaration.Key != "korda.routine.v1.be82c7226016ec94dc444254098d30d2d91872ddc6c2390245ca654218a4b931")
            throw new InvalidDataException($"The set-returning declaration changed its profile identity: {declaration.Key}");
        Verify(directory, "result-function-sources.json", basis, catalog,
            profile => profile.Family == DatabaseFamily.PostgreSql ? profile.WithTableRoutine(function) : profile);
    }

    internal static void Verify(string directory, string manifest, CSharpCompilation basis, MethodBindingCatalog catalog,
        Func<SqlProfile, SqlProfile>? configure = null, ImmutableArray<ProfileCandidate> selectedProfiles = default)
    {
        var cases = JsonSerializer.Deserialize<Case[]>(File.ReadAllBytes(Path.Combine(directory, manifest)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var symbols = catalog.Bindings.ToDictionary(binding => binding.DocumentationId);
        var availableProfiles = selectedProfiles.IsDefault ? MathProfileCases.Profiles(false) : selectedProfiles;
        var profiles = availableProfiles.Select(p => p with { Opportunistic = true, Profile = configure?.Invoke(p.Profile) ?? p.Profile }).ToImmutableArray();
        var failures = new List<string>();
        foreach (var group in cases.GroupBy(row => row.Group))
        {
            var path = Path.Combine(directory, group.Key + ".cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0)
            {
                failures.AddRange(errors.Select(error => error.ToString()));
                continue;
            }
            var model = compilation.GetSemanticModel(tree);
            var declarations = tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c => c.Identifier.ValueText == group.Key)
                .Members.OfType<MethodDeclarationSyntax>().ToDictionary(m => m.Identifier.ValueText);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                Korda.Orm.SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            var expectedProducers = group.Sum(row => row.MaterializedRecordProducers);
            if (expectedProducers > 0)
            {
                var producers = sites.Where(site => site.Site.Root is IInvocationOperation { TargetMethod.Name: "First" } &&
                    site.Site.Root.Syntax.Ancestors().OfType<LocalDeclarationStatementSyntax>().Any()).ToArray();
                if (producers.Count(site => site.Site.Policy == Korda.Orm.SqlPrecompilePolicy.Off) != expectedProducers ||
                    producers.Length != 2 * expectedProducers || producers.Any(site => site.Site.Policy != Korda.Orm.SqlPrecompilePolicy.Off &&
                        site.Plan is null && (manifest == "routine-composite-sources.json" || site.Diagnostic?.Code != "ORMPC012")))
                    throw new InvalidDataException("The expected physical record producers changed: " +
                        string.Join(", ", producers.Select(p => p.Diagnostic?.ToString() ?? p.Site.Policy.ToString())));
                sites = [.. sites.Except(producers)];
            }
            int boundQueries = group.Count(row => row.Scenario is "PostgreSql" or "Sqlite" or "MySql" or "MariaDb");
            if (boundQueries != 0)
            {
                var helpers = sites.Where(IsExplicitBindingHelper).ToArray();
                // A refused, explicitly selected setting profile leaves the two original helper
                // calls outside an executable replacement. Neither may publish its own plan.
                if (manifest == "explicit-setting-sources.json")
                {
                    var refused = group.Where(row => row.ExpectedDiagnostic == "ORMPC009")
                        .Select(row => declarations[row.Method].Span).ToArray();
                    var retained = helpers.Where(h => h.Site.Policy != Korda.Orm.SqlPrecompilePolicy.Off).ToArray();
                    if (retained.Any(h => h.Plan is not null || h.Diagnostic?.Code != "ORMPC012") ||
                        refused.Any(span => retained.Count(h => span.Contains(h.Site.SourceSpan)) != 2) ||
                        retained.Length != 2 * refused.Length)
                        throw new InvalidDataException("The refused setting lost its original render or bind boundary.");
                    helpers = [.. helpers.Except(retained)];
                }
                int combined = group.Count(row => row.RenderAndBind);
                int singleCall = helpers.Count(item => item.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.SqlRenderer.RenderAndBind``", StringComparison.Ordinal));
                if (singleCall != combined || helpers.Length != 2 * boundQueries - combined ||
                    helpers.Any(item => item.Site.Policy != Korda.Orm.SqlPrecompilePolicy.Off))
                    throw new InvalidDataException($"The original render/bind operations of {group.Key} changed. Expected {boundQueries} bound declarations, observed " + string.Join(", ", helpers.GroupBy(h => (h.Site.TerminalSymbolId, h.Site.Policy, h.Diagnostic?.Code)).Select(g => $"{g.Key} x{g.Count()}")));
                sites = [.. sites.Where(site => !IsExplicitBindingHelper(site))];
            }
            if (sites.Length != 2 * group.Count() || sites.Count(s => s.Site.Policy == Korda.Orm.SqlPrecompilePolicy.Off) != group.Count())
                throw new InvalidDataException($"The compiled declarations in {group.Key} lost their ordinary controls.");
            foreach (var row in group)
            {
                var declaration = declarations[row.Method];
                var candidates = declaration.DescendantNodes().Where(node => node is InvocationExpressionSyntax or MemberAccessExpressionSyntax)
                    .Select(node => model.GetSymbolInfo(node).Symbol)
                    .Select(symbol => symbol is IPropertySymbol property ? property.GetMethod : symbol as IMethodSymbol)
                    .OfType<IMethodSymbol>()
                    .Select(method => (method.ReducedFrom ?? method).OriginalDefinition)
                    .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default).ToArray();
                bool bound = candidates.Any(method => method.GetDocumentationCommentId() == row.Symbol && catalog.Matches(method, symbols[row.Symbol]));
                var site = sites.Single(s => declaration.Span.Contains(s.Site.SourceSpan));
                if (row.NoSupportedProfile || row.ExpectedDiagnostic is not null)
                {
                    string code = row.ExpectedDiagnostic ?? "ORMPC027";
                    if (!bound || site.Plan is not null || site.Diagnostic?.Code != code)
                        failures.Add($"{row.Source} must bind {row.Symbol} and report {code} without publishing a template (observed {site.Diagnostic?.Code}).");
                    continue;
                }
                if (!bound || site.Plan is null || site.Plan.Variants.Single().Templates.Count == 0)
                {
                    failures.Add($"{row.Source} ({row.Method}) requires {row.Symbol} and a compiled site: {site.Diagnostic}; " +
                        string.Join(", ", candidates.Select(m => m.GetDocumentationCommentId())));
                    continue;
                }
                if (row.ReversedOperands)
                {
                    foreach (var template in site.Plan.Variants.Single().Templates.Values)
                    {
                        var numbers = System.Text.RegularExpressions.Regex.Matches(template.Sql, @"\b(11|22)\b");
                        if (!numbers.Select(number => number.Value).SequenceEqual(["22", "11"]))
                            failures.Add($"{row.Source} lost its reversed operands: {template.Sql}");
                    }
                }
                if (manifest == "merge-key-only.json")
                {
                    foreach (var candidate in profiles)
                    {
                        string? reason = candidate.Profile.Family switch
                        {
                            DatabaseFamily.PostgreSql => null,
                            DatabaseFamily.Sqlite => "Merge",
                            _ => "KeyedMerge",
                        };
                        var rejection = site.RejectedProfiles.SingleOrDefault(item => item.Candidate.Name == candidate.Name);
                        if (site.Plan.Variants.Single().Templates.ContainsKey(candidate.Name) != (reason is null) ||
                            rejection?.Reason != reason)
                            failures.Add($"{row.Source} unexpected {candidate.Name} keyed MERGE route: {rejection?.Reason}");
                    }
                }
                if (manifest == "implicit-key-sources.json")
                    ForeignKeyDegreeCases.CheckImplicitProfile(row.Scenario!, site, profiles);
                if (row.SelectedOperation is { } selected &&
                    site.Plan.ScalarExpression?.SelectedMetadataOperations().Contains(selected) != true &&
                    site.Plan.StructuralQuery?.ReceiverOperations.Values.Contains(selected) != true &&
                    site.Plan.Ddl?.ReceiverOperations.Values.Contains(selected) != true)
                    failures.Add(row.Source + " did not select its declared receiver operation " + selected);
                if ((row.SelectedOperation is not null || manifest is "insert-models.json" or "numeric-field-sources.json") &&
                    !CompiledSiteEmitter.TryEmit(compilation, site.Plan, out _, out var miss))
                    failures.Add(row.Source + " could not replay its selected metadata calls: " + miss);
                if (row.Distinct is bool distinct && site.Plan.Variants.Single().Templates.Values.Any(template =>
                    template.Sql.Contains("select distinct", StringComparison.OrdinalIgnoreCase) != distinct))
                    throw new InvalidDataException($"The compiled CTE query changed DISTINCT for {row.Source}.");
                if (row.Recursive is bool recursive)
                {
                    foreach (var template in site.Plan.Variants.Single().Templates.Values)
                    {
                        if (template.Sql.Contains("with recursive", StringComparison.OrdinalIgnoreCase) != recursive ||
                            row.Appended && template.Sql.Split("prior_cte", StringSplitOptions.None).Length < 3)
                            throw new InvalidDataException($"The CTE source {row.Source} lost its recursion or predecessor: {template.Sql}");
                    }
                }
            }
        }
        if (failures.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, failures));
    }

    private static bool IsExplicitBindingHelper(FrontendSite site) =>
        site.Site.TerminalSymbolId is "M:Korda.Orm.RenderedMutationTemplate.Bind(Korda.Orm.ParameterValues)"
            or "M:Korda.Orm.SqlRenderer.Render(Korda.Orm.SqlStatement,Korda.Orm.SqlProfile,Korda.Orm.RenderShape)" ||
        site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.TemplateBindingExtensions.Bind``", StringComparison.Ordinal) ||
        site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.SqlRenderer.Render``", StringComparison.Ordinal) ||
        site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.SqlRenderer.RenderAndBind``", StringComparison.Ordinal);
}
