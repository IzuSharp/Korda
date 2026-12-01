using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitRetainedTableBag(DtoProjection dto, ScalarExpressionPlan root, RetainedTableBag bag)
    {
        if (!site.Captures.IsEmpty || root.Invocation.Syntax != dto.Select.Syntax ||
            dto.Select.Syntax is not InvocationExpressionSyntax query || bag.Source.Syntax is not IdentifierNameSyntax read ||
            !query.Span.Contains(read.Span) || bag.Source.Type is null)
            throw RewriteVerifier.Invalid("The table collection lost its retained source declaration.");
        var parameter = "__kordaTableRow";
        var identifiers = query.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        while (identifiers.Contains(parameter)) parameter += "_";
        var reference = query.DescendantNodes().OfType<IdentifierNameSyntax>().Single(node => node.Span == read.Span);
        var body = query.ReplaceNode(reference, SyntaxFactory.IdentifierName(parameter).WithTriviaFrom(reference));
        string handle = bag.Source.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string result = Orm + "Query<" + dto.ResultTypeName + ">";
        // The same immutable handle reaches fallback, including its relation ID and physical columns.
        // The original declaration remains in its source block and a hit allocates no new relation IDs.
        helpers.AppendLine($"    internal readonly struct Args({handle} row, global::System.Func<{handle}, {result}> factory) {{ internal {result} Replay() => factory(row); }}");
        edits.Add(new(query.Span, $"new {owner}.Args({read}, static {parameter} => {body})"));
        recipes.AddRange(root.ReplayRecipes());
        return new("Args", [], "field.Replay()");
    }
}
