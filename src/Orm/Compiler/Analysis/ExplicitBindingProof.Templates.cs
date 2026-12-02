using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class ExplicitBindingProof
{
    private static RetainedTemplate? ReadTemplate(IInvocationOperation bind, SemanticModel model,
        KnownMethodMatcher matcher, CancellationToken token, out IInvocationOperation render)
    {
        render = null!;
        if (bind.Arguments[0].Value is not ILocalReferenceOperation read || read.Local.RefKind != RefKind.None ||
            read.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax
                { Initializer.Value: InvocationExpressionSyntax original, Parent.Parent: LocalDeclarationStatementSyntax statement } ||
            statement.Parent is not BlockSyntax block || block.Span != bind.Syntax.FirstAncestorOrSelf<BlockSyntax>()?.Span ||
            statement.Declaration.Variables.Count != 1 || statement.ContainsDirectives || HasWrite(block, read.Local, model, token) ||
            model.GetOperation(original, token) is not IInvocationOperation initializer ||
            matcher.Match(initializer.TargetMethod).Binding?.OperationId != "execution.render") return null;

        // Keep the real RenderedTemplate<T>. Reading the same immutable template again is safe.
        // A BoundCommand<T> returned from Bind is single use and never enters this proof.
        var references = block.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Where(id => id.Identifier.ValueText == read.Local.Name && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(id, token).Symbol, read.Local))
            .ToArray();
        if (references.Length == 0) return null;
        var first = references[0];
        if (model.GetOperation(first, token) is not ILocalReferenceOperation { Parent: IArgumentOperation
                { Parameter.Ordinal: 0, Parent: IInvocationOperation firstBind } } ||
            matcher.Match(firstBind.TargetMethod).Binding?.OperationId != "execution.bind" ||
            firstBind.Parent is not IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation firstTerminal } ||
            !ScalarTerminal.TryResolve(firstTerminal, model.Compilation, out _) || !Positional(firstTerminal)) return null;
        // The owner rewrites the original initializer and the first terminal together.
        // An intervening query, directive, or nested terminal needs a different region.
        if (firstTerminal.Syntax.FirstAncestorOrSelf<StatementSyntax>() is not { } consumer ||
            consumer.Parent?.Span != block.Span || block.Statements.IndexOf(consumer) != block.Statements.IndexOf(statement) + 1 ||
            consumer.ContainsDirectives || !firstTerminal.Syntax.Span.Contains(firstBind.Syntax.Span)) return null;
        render = initializer;
        return new(read, statement.Declaration.Type, read.Syntax.Span == first.Span);
    }
}
