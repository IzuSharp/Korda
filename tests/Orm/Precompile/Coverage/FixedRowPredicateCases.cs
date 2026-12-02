using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class FixedRowPredicateCases
{
    internal enum Kind { Comparison, Range, Subquery, Membership, VariableRange, VariableComparison, VariableMembership }

    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog, Kind kind)
    {
        var (prefix, cases, identities) = kind switch
        {
            Kind.Comparison => ("RowComparisons", 36, 792),
            Kind.Range => ("RowRanges", 24, 595),
            Kind.Subquery => ("Subqueries", 23, 352),
            Kind.Membership => ("Membership", 20, 264),
            Kind.VariableRange => ("VariableRanges", 24, 28),
            Kind.VariableComparison => ("VariableComparisons", 59, 52),
            Kind.VariableMembership => ("VariableMembership", 16, 12),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        bool variable = kind is Kind.VariableRange or Kind.VariableComparison or Kind.VariableMembership;
        bool range = kind is Kind.Range or Kind.VariableRange;
        var rows = catalog.Bindings.Where(row => kind switch
            {
                Kind.Comparison => row.OperationId == "row.compare",
                Kind.Range or Kind.VariableRange => row.OperationId == "row.range",
                Kind.VariableComparison => row.OperationId is "row.compare" or "row.subquery-compare" or "row.quantified",
                Kind.Subquery => row.OperationId is "row.quantified" or "row.subquery-compare",
                _ => row.OperationId == "row.membership"
            })
            .ToDictionary(row => row.DocumentationId, StringComparer.Ordinal);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "corpus"),
            new("sqlite", SqliteProfile.Create(), "corpus"), new("mysql", MySqlProfile.Create(0), "corpus"),
            new("maria", MariaDbProfile.Create(0), "corpus")];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int degree = variable ? 0 : 1; degree <= (variable ? 0 : 22); degree++)
        {
            string path = Path.Combine(directory, variable ? $"{prefix}.cs" : $"{prefix}{degree:D2}.cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(item => item.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2 * cases || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != cases)
                throw new InvalidDataException($"Expected {cases} compiled and {cases} ordinary {prefix} cases of degree {degree}.");
            foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
            {
                var plan = site.Plan ?? throw new InvalidDataException($"Row{degree}: {site.Diagnostic}");
                var syntax = tree.GetRoot().FindNode(site.Site.SourceSpan);
                var method = syntax.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().First();
                int matched = 0;
                foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol invoked) continue;
                    var symbol = (invoked.ReducedFrom ?? invoked).OriginalDefinition;
                    string id = symbol.GetDocumentationCommentId()!;
                    if (!rows.TryGetValue(id, out var row)) continue;
                    if (!catalog.Matches(symbol, row) || symbol.Arity != degree &&
                        !(range && symbol.Name == "And" && symbol.ContainingType.Name == "RowBetweenAnd"))
                        throw new InvalidDataException($"Wrong binding in {method.Identifier}: {id}");
                    seen.Add(id);
                    matched++;
                }
                int endpoints = range && method.Identifier.ValueText.Contains("Then", StringComparison.Ordinal) ? 2 : 1;
                if (matched != endpoints) throw new InvalidDataException($"Missing an endpoint in {method.Identifier}.");
                bool emptyMembership = kind == Kind.VariableMembership && method.Identifier.ValueText.Contains("Empty", StringComparison.Ordinal) ||
                    kind == Kind.Membership && (method.Identifier.ValueText.EndsWith("Empty", StringComparison.Ordinal) ||
                    method.Identifier.ValueText.EndsWith("NoArguments", StringComparison.Ordinal));
                var templates = plan.Variants.Single().Templates;
                if (templates.Count != profiles.Length || profiles.Any(profile =>
                    !templates.TryGetValue(profile.Name, out var template) || (kind is Kind.Comparison or Kind.Subquery && !template.Sql.Contains(" WHERE ", StringComparison.Ordinal)) ||
                    !emptyMembership && !template.Parameters.Any(parameter => parameter.Type == SqlTypes.NullableInt32.Descriptor) ||
                    template.Parameters.Any(parameter => parameter.Type != SqlTypes.NullableInt32.Descriptor &&
                        !(kind is Kind.Subquery or Kind.Membership or Kind.VariableComparison or Kind.VariableMembership && parameter.Type == SqlTypes.Boolean.Descriptor)) ||
                    template.Result?.Columns.Single().Type != (kind == Kind.Comparison ? SqlTypes.Int32.Descriptor : SqlTypes.NullableBoolean.Descriptor)))
                    throw new InvalidDataException($"Wrong profile, physical operand or result for {method.Identifier}");
                if (kind == Kind.Membership && method.Identifier.ValueText == "NotInSubquery")
                {
                    foreach (var profile in profiles)
                    {
                        bool guarded = templates[profile.Name].Sql.Contains(" XOR TRUE)", StringComparison.Ordinal);
                        if (guarded != (profile.Profile.Family == DatabaseFamily.MySql))
                            throw new InvalidDataException($"Wrong table-free negation for {profile.Name}, degree {degree}.");
                    }
                }
            }
        }
        if (kind == Kind.VariableMembership && !seen.SetEquals(File.ReadLines(Path.Combine(directory, "VariableMembership.ids"))))
            throw new InvalidDataException("Variable membership overloads differ from the ten pinned RowN declarations.");
        if (seen.Count != identities) throw new InvalidDataException($"Found {seen.Count} distinct {prefix} bindings.");
    }
}
