using Korda.Orm.Compiler.Analysis;
using System.Diagnostics.CodeAnalysis;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static class SessionLocalProof
{
    // Read the two existing references at the terminal. The original declarations and
    // all constructor, provider, connection and profile expressions stay in their places.
    internal static bool TryResolve(ILocalReferenceOperation session, SemanticModel model, IAssemblySymbol execution,
        [NotNullWhen(true)] out string? profileIdentifier)
    {
        profileIdentifier = null;
        if (Declaration(session.Local) is not { } sessionDeclaration ||
            model.GetOperation(sessionDeclaration.Initializer!.Value) is not IInvocationOperation create ||
            !SessionProfileFacts.IsSessionFactory(create, execution) ||
            create.Arguments.Single(a => a.Parameter?.Name == "profile").Value is not ILocalReferenceOperation profile ||
            Declaration(profile.Local) is not { } profileDeclaration ||
            !Analysis.ProviderProfileFactory.IsTrusted(model.GetOperation(profileDeclaration.Initializer!.Value))) return false;

        var sessionStatement = (LocalDeclarationStatementSyntax)sessionDeclaration.Parent!.Parent!;
        var profileStatement = (LocalDeclarationStatementSyntax)profileDeclaration.Parent!.Parent!;
        if (sessionStatement.Parent is not BlockSyntax block || profileStatement.Parent != block ||
            session.Syntax.FirstAncestorOrSelf<StatementSyntax>() is not { } terminal || terminal.Parent != block ||
            profileStatement.SpanStart >= sessionStatement.SpanStart || sessionStatement.SpanStart >= terminal.SpanStart)
            return false;

        var statements = block.Statements;
        for (int i = statements.IndexOf(profileStatement); i <= statements.IndexOf(terminal); i++)
            if (statements[i] is not (LocalDeclarationStatementSyntax or ExpressionStatementSyntax or ReturnStatementSyntax))
                return false;
        if (model.AnalyzeControlFlow(profileStatement, terminal) is not { Succeeded: true, EntryPoints.IsEmpty: true } ||
            !SymbolEqualityComparer.Default.Equals(model.GetSpeculativeSymbolInfo(session.Syntax.SpanStart,
                SyntaxFactory.IdentifierName(profileDeclaration.Identifier), SpeculativeBindingOption.BindAsExpression).Symbol, profile.Local))
            return false;

        // Declarations are the sole allowed writes. Admit only ordinary by-value arguments or
        // instance reads of these locals, rejecting ref returns/aliases, assignments, captures
        // and unrecognised Roslyn operations anywhere in their declaring block.
        foreach (var identifier in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            string name = identifier.Identifier.ValueText;
            if (name != session.Local.Name && name != profile.Local.Name) continue;
            var symbol = model.GetSymbolInfo(identifier).Symbol;
            if (!SymbolEqualityComparer.Default.Equals(symbol, session.Local) &&
                !SymbolEqualityComparer.Default.Equals(symbol, profile.Local))
            {
                if (symbol is ILocalSymbol or IParameterSymbol) return false;
                continue;
            }
            if (identifier.Ancestors().TakeWhile(a => a != block).Any(a => a is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax) ||
                model.GetOperation(identifier) is not ILocalReferenceOperation read || !ReadByValue(read))
                return false;
            if (SymbolEqualityComparer.Default.Equals(symbol, session.Local) && identifier.SpanStart < session.Syntax.SpanStart &&
                !CompletedQuery(read, terminal, block, model.Compilation))
                return false;
        }
        profileIdentifier = profileDeclaration.Identifier.Text;
        return true;
    }

    // A prior synchronous query has returned before the next statement runs. An outstanding
    // task, a provider callback and an arbitrary method receiving the session cannot establish this.
    private static bool CompletedQuery(ILocalReferenceOperation read, StatementSyntax terminal, BlockSyntax block,
        Microsoft.CodeAnalysis.Compilation compilation)
    {
        if (read.Parent is not IArgumentOperation { Parameter: { Name: "session", RefKind: RefKind.None },
                Parent: IInvocationOperation call } ||
            !ScalarTerminal.TryResolve(call, compilation, out var endpoint) || endpoint.IsAsync ||
            call.TargetMethod.Parameters[0].Type is not INamedTypeSymbol query ||
            !SymbolEqualityComparer.Default.Equals(query.OriginalDefinition, compilation.GetTypeByMetadataName("Korda.Orm.Query`1")))
            return false;

        var previous = call.Syntax.FirstAncestorOrSelf<StatementSyntax>();
        return previous?.Parent == block && previous.Span.End <= terminal.SpanStart &&
            (call.Syntax.Parent == previous || call.Syntax.Parent is EqualsValueClauseSyntax
                { Parent.Parent.Parent: LocalDeclarationStatementSyntax declaration } && declaration == previous);
    }

    private static VariableDeclaratorSyntax? Declaration(ILocalSymbol symbol) =>
        symbol.RefKind == RefKind.None && symbol.DeclaringSyntaxReferences is [var reference] &&
        reference.GetSyntax() is VariableDeclaratorSyntax
            { Initializer: not null, Parent.Parent: LocalDeclarationStatementSyntax } declaration ? declaration : null;

    private static bool ReadByValue(ILocalReferenceOperation read) => read.Parent switch
    {
        IArgumentOperation { Parameter.RefKind: RefKind.None } => true,
        IInvocationOperation instance => instance.Instance == read,
        IPropertyReferenceOperation property => property.Instance == read,
        _ => false
    };
}
