using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class SessionProfileFacts
{
    internal static bool IsSessionFactory(IInvocationOperation call, IAssemblySymbol execution) =>
        call.TargetMethod is { Name: "Borrow" or "Own", IsStatic: true } &&
        SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, execution.GetTypeByMetadataName("Korda.Orm.Execution.OrmSession"));

    internal static bool IsDialectFactory(IOperation? operation) => operation is IInvocationOperation
        { TargetMethod: { Name: "Create", IsStatic: true } method } &&
        method.ContainingType.ToDisplayString() is ("Korda.Orm.SqliteProfile" or "Korda.Orm.PostgreSqlProfile" or
            "Korda.Orm.MySqlProfile" or "Korda.Orm.MariaDbProfile") &&
        method.ContainingAssembly.Name == "Korda.Orm.Dialects." + method.ContainingType.Name[..^"Profile".Length];

    internal static SqlProfile? ExactProfile(IInvocationOperation terminal, SemanticModel model, CancellationToken token)
    {
        var argument = terminal.Arguments.Single(a => a.Parameter?.Name == "session");
        if (Initializer(argument.Value, model, token) is not IInvocationOperation open ||
            !IsSessionFactory(open, terminal.TargetMethod.ContainingAssembly) ||
            Initializer(open.Arguments.Single(a => a.Parameter?.Name == "profile").Value, model, token) is not IInvocationOperation profile ||
            !IsDialectFactory(profile)) return null;

        int? setting = profile.Arguments is [var arg] && arg.Value.ConstantValue is { HasValue: true, Value: int i } ? i : null;
        return profile.TargetMethod.ContainingType.Name switch
        {
            "PostgreSqlProfile" when profile.Arguments.IsEmpty => PostgreSqlProfile.Create(),
            "SqliteProfile" when profile.Arguments.IsEmpty => SqliteProfile.Create(),
            "SqliteProfile" when setting > 0 => SqliteProfile.Create(setting.Value),
            "MySqlProfile" when setting is >= 0 and <= 2 => MySqlProfile.Create(setting.Value),
            "MariaDbProfile" when setting is >= 0 and <= 2 => MariaDbProfile.Create(setting.Value),
            _ => null
        };
    }

    private static IOperation? Initializer(IOperation expression, SemanticModel model, CancellationToken token)
    {
        if (expression is not ILocalReferenceOperation local) return expression;
        if (local.Local.RefKind != RefKind.None || local.Local.DeclaringSyntaxReferences is not [var reference] ||
            reference.GetSyntax(token) is not VariableDeclaratorSyntax { Initializer: { } initializer, Parent.Parent.Parent: BlockSyntax block } ||
            expression.Syntax.FirstAncestorOrSelf<StatementSyntax>()?.Parent != block) return null;
        foreach (var identifier in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            token.ThrowIfCancellationRequested();
            if (identifier.Identifier.ValueText != local.Local.Name ||
                !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier, token).Symbol, local.Local)) continue;
            if (identifier.Ancestors().TakeWhile(a => a != block).Any(a => a is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax) ||
                model.GetOperation(identifier, token) is not ILocalReferenceOperation { Parent: IArgumentOperation { Parameter.RefKind: RefKind.None } })
                return null;
        }
        return model.GetOperation(initializer.Value, token);
    }
}
