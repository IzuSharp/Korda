using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitRetainedTableBag(DtoProjection dto, ScalarExpressionPlan root, RetainedTableBag bag)
    {
        if (root.Invocation.Syntax != dto.Select.Syntax) throw RewriteVerifier.Invalid("The table collection lost its projection.");
        return EmitRetainedQuery(root, [bag.Source], dto.ResultTypeName);
    }

    private Group EmitScopedQuery(ScalarExpressionPlan root, ScopedTableRowQuery scoped)
    {
        if (root.Invocation.TargetMethod.ReturnType is not INamedTypeSymbol { TypeArguments: [var result] })
            throw RewriteVerifier.Invalid("The scoped table query lost its return type.");
        return EmitRetainedQuery(root, scoped.Reads, result.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
    }

    private Group EmitRetainedQuery(ScalarExpressionPlan root, ImmutableArray<ILocalReferenceOperation> reads, string resultName)
    {
        if (!site.Captures.IsEmpty) throw RewriteVerifier.Invalid("The retained table query has unexpected parameter captures.");
        return EmitRetainedOperand(root, reads, Orm + "Query<" + resultName + ">", "Args", "field.Replay()");
    }

    private Group EmitRetainedOperand(ScalarExpressionPlan root, ImmutableArray<ILocalReferenceOperation> reads, string result, string typeName, string replay)
    {
        if (root.Invocation.Syntax is not InvocationExpressionSyntax query || reads.IsDefaultOrEmpty)
            throw RewriteVerifier.Invalid("The table query lost its retained source declaration.");
        var identifiers = query.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        var replacements = new Dictionary<Microsoft.CodeAnalysis.Text.TextSpan, string>();
        var handles = new List<string>();
        var types = new List<string>();
        var parameters = new List<string>();
        foreach (var group in reads.OrderBy(read => read.Syntax.SpanStart).GroupBy(read => read.Local, SymbolEqualityComparer.Default))
        {
            var source = group.First();
            if (source.Syntax is not IdentifierNameSyntax identifier || source.Type is null)
                throw RewriteVerifier.Invalid("Expected a source-level table row local.");
            string parameter = "__kordaTableRow" + handles.Count;
            while (!identifiers.Add(parameter)) parameter += "_";
            foreach (var read in group) replacements.Add(read.Syntax.Span, parameter);
            handles.Add(identifier.ToString());
            types.Add(source.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
            parameters.Add(parameter);
        }
        var nodes = query.DescendantNodes().OfType<IdentifierNameSyntax>().Where(node => replacements.ContainsKey(node.Span)).ToArray();
        if (nodes.Length != reads.Length) throw RewriteVerifier.Invalid("The source table references do not match the proved query.");
        var body = query.ReplaceNodes(nodes, (node, _) => SyntaxFactory.IdentifierName(replacements[node.Span]).WithTriviaFrom(node));
        string args = string.Join(", ", parameters);
        string operands = string.Join(", ", handles);
        string declarations = string.Join(", ", types.Zip(parameters, (type, parameter) => type + " " + parameter));
        string function = "global::System.Func<" + string.Join(", ", types.Append(result)) + ">";
        // A fallback uses the caller's exact relation objects. Their initializers stay in the original block.
        helpers.AppendLine($"    internal readonly struct {typeName}({declarations}, {function} factory) {{ internal {result} Replay() => factory({args}); }}");
        edits.Add(new(query.Span, $"new {owner}.{typeName}({operands}, static ({args}) => {body})"));
        recipes.AddRange(root.ReplayRecipes());
        return new(typeName, [], replay);
    }
}
