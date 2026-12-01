using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Analysis;

internal static class LocalQueryProof
{
    internal static LocalQueryRegion? Resolve(SemanticModel model, ILocalReferenceOperation read, IInvocationOperation terminal,
        CancellationToken token)
    {
        if (read.Syntax is not IdentifierNameSyntax use || read.Local.RefKind != RefKind.None ||
            read.Local.DeclaringSyntaxReferences is not [var reference] ||
            reference.GetSyntax(token) is not VariableDeclaratorSyntax { Initializer.Value: InvocationExpressionSyntax initializer } declarator ||
            declarator.Parent is not VariableDeclarationSyntax { Variables.Count: 1 } declaration ||
            declaration.Parent is not LocalDeclarationStatementSyntax definition || definition.Modifiers.Count != 0 ||
            definition.UsingKeyword.RawKind != 0 || definition.Parent is not BlockSyntax { Parent: MethodDeclarationSyntax method } block ||
            method.Body != block || terminal.Syntax.FirstAncestorOrSelf<StatementSyntax>() is not { } consume ||
            consume.Parent != block || use.SpanStart < definition.Span.End ||
            model.GetOperation(initializer, token) is not IInvocationOperation constructor)
            return null;

        // Only the await that consumes the already-invoked terminal can follow
        // the query use. A suspension in a capture, a statement or a terminal
        // argument would cross the region before the terminal operation runs.
        SyntaxNode result = terminal.Syntax;
        while (result.Parent is ParenthesizedExpressionSyntax parentheses) result = parentheses;
        var terminalAwait = result.Parent as AwaitExpressionSyntax;
        var statements = block.Statements;
        int first = statements.IndexOf(definition), last = statements.IndexOf(consume);
        for (int i = first; i <= last; i++)
        {
            var statement = statements[i];
            SyntaxNode? executed = statement switch
            {
                LocalDeclarationStatementSyntax or ExpressionStatementSyntax or ReturnStatementSyntax => statement,
                IfStatementSyntax guard when statement == consume && guard.Condition.Span.Contains(terminal.Syntax.Span) => guard.Condition,
                _ => null
            };
            if (executed is null || executed.ContainsDirectives || executed.DescendantNodesAndSelf().Any(n => n is AnonymousFunctionExpressionSyntax ||
                    n is AwaitExpressionSyntax awaited && awaited != terminalAwait))
                return null;
        }
        // Inspect the complete declaring block. An address, nameof, closure, alias,
        // second terminal or later read/write all make the original local observable.
        foreach (var identifier in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier == use || identifier.Identifier.ValueText != read.Local.Name) continue;
            if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier, token).Symbol, read.Local)) return null;
        }
        if (model.AnalyzeControlFlow(definition, consume) is not { Succeeded: true, EntryPoints.IsEmpty: true } ||
            ControlFlowGraph.Create(method, model, token) is not { } graph) return null;
        // Both operations must actually execute in the same reachable block. A
        // selector, jump or short-circuit separating them requires a larger proof.
        foreach (var basic in graph.Blocks.Where(b => b.IsReachable))
        {
            var operations = basic.Operations.SelectMany(o => o.DescendantsAndSelf());
            if (basic.BranchValue is { } branch) operations = operations.Concat(branch.DescendantsAndSelf());
            bool creates = false, consumes = false;
            foreach (var op in operations.OfType<IInvocationOperation>())
            {
                creates |= op.Syntax == initializer;
                consumes |= op.Syntax == terminal.Syntax;
            }
            if (creates && consumes && !Reenters(basic))
                return new(read.Local, declaration.Type, constructor, use, TextSpan.FromBounds(definition.SpanStart, terminal.Syntax.Span.End));
        }
        return null;
    }

    private static bool Reenters(BasicBlock target)
    {
        // A backward goto outside the selected statements can still put their
        // CFG block on a cycle. Every incoming path must reach its first entry.
        var seen = new HashSet<int>();
        var pending = new Stack<BasicBlock>(target.Predecessors.Select(edge => edge.Source));
        while (pending.TryPop(out var block))
        {
            if (block == target) return true;
            if (!block.IsReachable || !seen.Add(block.Ordinal)) continue;
            foreach (var edge in block.Predecessors) pending.Push(edge.Source);
        }
        return false;
    }
}
