using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class FixedCteEmitter
{
    internal static (IReadOnlyList<TextChange> Edits, string Helpers,
        ImmutableArray<(LocalDeclarationStatementSyntax Original, StatementSyntax Replacement)> Declarations)
        Build(FixedCteProjection proof, string qualified)
    {
        const string capture = "global::Korda.Orm.Execution.CompiledRelationCapture";
        string ids = "__kordaCteIds" + proof.Definition.SpanStart.ToString(System.Globalization.CultureInfo.InvariantCulture);
        while (proof.With.Syntax.SyntaxTree.GetRoot().DescendantTokens().Any(token => token.ValueText == ids)) ids += "_";
        var reserve = SyntaxFactory.ParseStatement($"var {ids} = new {capture}({proof.RelationCount});");

        // Keep the reservation at the first of the two adjacent, pure declarations.
        // A surrounding expression may observe an identity before evaluating the terminal.
        // On a profile miss replay the actual projections, filters and materialization directives.
        string source = $"() => {{ {Inline(proof.Definition)} {Inline(proof.Reference)} return {proof.With.Syntax}; }}";
        string helpers = $$"""
            internal readonly struct Args({{capture}} ids, global::System.Func<global::Korda.Orm.Query<int>> source)
            {
                internal global::Korda.Orm.Query<int> Replay() => ids.Replay(source, static make => make());
            }
            """;
        return ([new(proof.With.Syntax.Span, $"new {qualified}.Args({ids}, {source})")], helpers,
            [(proof.Definition, reserve), (proof.Reference, SyntaxFactory.EmptyStatement())]);
    }

    // The removed statements keep their original line breaks at the declaration sites.
    private static string Inline(LocalDeclarationStatementSyntax statement) =>
        statement.ReplaceTrivia(statement.DescendantTrivia(), (_, _) => default).NormalizeWhitespace("", " ").ToString();
}
