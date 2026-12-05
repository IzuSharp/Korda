using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Rewrite;

internal sealed record SiteReplacement(InvocationExpressionSyntax Original, InvocationExpressionSyntax Replacement,
    string GeneratedPath, string GeneratedSource)
{
    internal LocalQueryReplacement? Local { get; init; }
    internal ImmutableArray<(LocalDeclarationStatementSyntax Original, StatementSyntax Replacement)> Declarations { get; init; } = [];
    internal TextSpan Region => !Declarations.IsEmpty ? TextSpan.FromBounds(Declarations[0].Original.SpanStart, Original.Span.End) : Local?.Region ?? Original.Span;
}

internal sealed record LocalQueryReplacement(InvocationExpressionSyntax OriginalInitializer, ExpressionSyntax Initializer,
    TypeSyntax DeclaredType, TypeSyntax ArgumentType, TextSpan Region)
{
    internal ImmutableArray<(InvocationExpressionSyntax Original, ExpressionSyntax Replacement)> OtherDefinitions { get; init; } = [];
}

internal sealed class RebindException(Diagnostic diagnostic, string code = "ORMPC017") : InvalidOperationException(code + ": " + diagnostic.Id)
{
    internal string Code { get; } = code;
    internal Diagnostic Diagnostic { get; } = diagnostic;
}

internal static class RewriteVerifier
{
    // Rebind the entire cohort together. In particular, two generated names that collide must
    // never appear as individually successful sites in the build result.
    internal static CSharpCompilation Apply(CSharpCompilation original, IReadOnlyList<SiteReplacement> sites,
        IEnumerable<Diagnostic>? deferredInputs = null, Func<SyntaxTree, SourceText>? originalDebugText = null)
    {
        var rewritten = original;
        var debugSources = sites.Select(s => s.Original.SyntaxTree).Distinct()
            .ToDictionary(tree => tree, tree => originalDebugText?.Invoke(tree) ?? tree.GetText());
        SourceMapWriter.VerifyChecksums(original, debugSources);
        var deferred = (deferredInputs ?? []).ToLookup(d => d.Location.SourceTree!);
        var allowed = new HashSet<(SyntaxTree Tree, TextSpan Span, string Id, string Message)>();
        foreach (var d in deferred.SelectMany(group => group))
            allowed.Add((d.Location.SourceTree!, d.Location.SourceSpan, d.Id, d.GetMessage()));
        var checks = new List<(SyntaxTree Tree, SyntaxAnnotation Marker, Binding Before, bool CompareSymbol)>();
        var names = original.SyntaxTrees.Select(t => t.FilePath).ToHashSet(StringComparer.Ordinal);
        foreach (var group in sites.GroupBy(s => s.Original.SyntaxTree))
        {
            var tree = group.Key;
            var model = original.GetSemanticModel(tree);
            var root = tree.GetRoot();
            var replacements = new Dictionary<SyntaxNode, SyntaxNode>();
            var markers = new Dictionary<ExpressionSyntax, SyntaxAnnotation>();
            var before = new Dictionary<ExpressionSyntax, Binding>();
            int previousEnd = 0;
            foreach (var site in group.OrderBy(s => s.Region.Start))
            {
                if (!replacements.TryAdd(site.Original, site.Replacement))
                    throw Invalid("Duplicate source replacement.");
                if (!names.Add(site.GeneratedPath))
                    throw SourceMapWriter.Conflict(site.Original.GetLocation(), site.GeneratedPath);
                if (site.Original.ContainsDirectives || site.Region.Start < previousEnd)
                    throw Invalid("A source region overlaps another owner or contains an active directive.");
                previousEnd = site.Region.End;
                if (site.Local is { } local && (!site.Region.Contains(local.OriginalInitializer.Span) ||
                    !site.Region.Contains(local.DeclaredType.Span) || !site.Region.Contains(site.Original.Span) ||
                    local.DeclaredType.SyntaxTree != tree || local.OriginalInitializer.SyntaxTree != tree ||
                    !replacements.TryAdd(local.OriginalInitializer, local.Initializer) ||
                    !replacements.TryAdd(local.DeclaredType, local.ArgumentType.WithTriviaFrom(local.DeclaredType))))
                    throw Invalid("Duplicate or stale query-local definition.");
                if (site.Local is { } reassigned)
                    foreach (var (originalDefinition, discarded) in reassigned.OtherDefinitions)
                        if (originalDefinition.SyntaxTree != tree || !site.Region.Contains(originalDefinition.Span) ||
                            !replacements.TryAdd(originalDefinition, discarded))
                            throw Invalid("Duplicate or stale query definition.");
                foreach (var (statement, replacement) in site.Declarations)
                {
                    if (statement.SyntaxTree != tree || !site.Region.Contains(statement.Span) || statement.ContainsDirectives)
                        throw Invalid("Stale CTE declaration.");
                    string breaks = new(statement.ToString().Where(SyntaxFacts.IsNewLine).ToArray());
                    var updated = replacement.WithLeadingTrivia(statement.GetLeadingTrivia())
                        .WithTrailingTrivia(SyntaxFactory.ParseLeadingTrivia(breaks).AddRange(statement.GetTrailingTrivia()));
                    if (!replacements.TryAdd(statement, updated)) throw Invalid("Overlapping CTE declaration.");
                }
                foreach (var ancestor in site.Original.AncestorsAndSelf().OfType<ExpressionSyntax>())
                {
                    if (!markers.TryAdd(ancestor, new SyntaxAnnotation())) continue;
                    before.Add(ancestor, Binding.At(model, ancestor));
                }
                var generated = CSharpSyntaxTree.ParseText(site.GeneratedSource, (CSharpParseOptions)tree.Options,
                    site.GeneratedPath, System.Text.Encoding.UTF8);
                rewritten = rewritten.AddSyntaxTrees(generated);
            }
            // Track original unresolved names through edits on the same line. A new diagnostic
            // in a replacement or helper cannot inherit the normal generator's exemption.
            var locations = deferred[tree].ToLookup(d => root.FindNode(d.Location.SourceSpan, getInnermostNodeForTie: true));
            var pending = locations.ToDictionary(g => g.Key, _ => new SyntaxAnnotation());
            var output = root.ReplaceNodes(markers.Keys.Cast<SyntaxNode>().Union(replacements.Keys).Union(pending.Keys), (node, withChildren) =>
            {
                SyntaxNode result = replacements.GetValueOrDefault(node, withChildren);
                if (node is ExpressionSyntax expression && markers.TryGetValue(expression, out var marker))
                    result = (replacements.ContainsKey(node) ? result
                        : CallerInfoPreserver.Preserve(model, expression, (ExpressionSyntax)withChildren)).WithAdditionalAnnotations(marker);
                return pending.TryGetValue(node, out var input) ? result.WithAdditionalAnnotations(input) : result;
            });
            var changed = tree.WithRootAndOptions(SourceMapWriter.MapDocument(output, tree, debugSources[tree]), tree.Options);
            rewritten = rewritten.ReplaceSyntaxTree(tree, changed);
            foreach (var (node, marker) in pending)
            {
                var retained = changed.GetRoot().GetAnnotatedNodes(marker).SingleOrDefault();
                if (retained is null || !retained.IsEquivalentTo(node)) continue;
                foreach (var d in locations[node])
                {
                    var span = d.Location.SourceSpan;
                    var mapped = new TextSpan(retained.SpanStart + span.Start - node.SpanStart, span.Length);
                    allowed.Add((changed, mapped, d.Id, d.GetMessage()));
                }
            }
            foreach (var (node, marker) in markers)
            {
                // Roslyn reports an operand's symbol through parentheses and postfix !.
                // The terminal changes method intentionally; the wrappers still retain their
                // own type and conversion, and all enclosing member bindings are checked.
                var operand = node;
                while (true)
                {
                    if (operand is ParenthesizedExpressionSyntax parentheses) operand = parentheses.Expression;
                    else if (operand is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression))
                        operand = postfix.Operand;
                    else break;
                }
                checks.Add((changed, marker, before[node], !replacements.ContainsKey(operand)));
            }
        }
        var error = rewritten.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error &&
            !allowed.Contains((d.Location.SourceTree!, d.Location.SourceSpan, d.Id, d.GetMessage())));
        if (error is not null) throw new RebindException(error);

        foreach (var (tree, marker, before, compareSymbol) in checks)
        {
            var node = (ExpressionSyntax)tree.GetRoot().GetAnnotatedNodes(marker).Single();
            var after = Binding.At(rewritten.GetSemanticModel(tree), node);
            if (before.Type != after.Type || before.Converted != after.Converted ||
                before.Conversion != after.Conversion || compareSymbol && before.Symbol != after.Symbol)
                throw Invalid("A source replacement changed an enclosing symbol, type or conversion at " + node.GetLocation());
        }
        return rewritten;
    }

    private sealed record Binding(string? Symbol, string? Type, string? Converted, string Conversion)
    {
        internal static Binding At(SemanticModel model, ExpressionSyntax expression)
        {
            var type = model.GetTypeInfo(expression);
            var conversion = model.GetConversion(expression);
            return new(Identity(model.GetSymbolInfo(expression).Symbol), Identity(type.Type), Identity(type.ConvertedType),
                conversion + "|" + Identity(conversion.MethodSymbol));
        }

        private static string? Identity(ISymbol? symbol) => symbol is null ? null :
            symbol.ContainingAssembly?.Identity + "|" + symbol.GetDocumentationCommentId() + "|" +
            symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                .WithMemberOptions(SymbolDisplayMemberOptions.IncludeContainingType |
                    SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeType)
                .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
                    SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers));
    }

    internal static InvalidOperationException Invalid(string message) => new("ORMPC017: " + message);
}
