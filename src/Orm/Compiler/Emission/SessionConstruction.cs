using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SessionConstruction
{
    internal sealed record Operand(TextChange? Rewrite, string Helper);

    internal static bool TryDescribe(IArgumentOperation argument, SemanticModel model, IAssemblySymbol execution,
        string generatedOwner, [NotNullWhen(true)] out Operand? operand, [NotNullWhen(false)] out string? reason)
    {
        operand = null;
        reason = "The session's immutable dispatch profile could not be proved.";
        if (argument.Syntax is not ArgumentSyntax syntax || argument.Value.Syntax != syntax.Expression) return false;
        if (argument.Value is ILocalReferenceOperation local && syntax.Expression is IdentifierNameSyntax identifier)
        {
            if (!SessionLocalProof.TryResolve(local, model, execution, out string? profile)) return false;
            operand = new(new(identifier.Span, $"({identifier.Identifier.Text}, {profile})"), "");
        }
        else
        {
            if (argument.Value is not IInvocationOperation call || call.Syntax is not InvocationExpressionSyntax construction ||
                !IsSessionFactory(call, execution) || !IsDialectFactory(call.Arguments.Single(a => a.Parameter?.Name == "profile").Value))
                return false;
            operand = new(new(construction.Expression.Span, generatedOwner + ".Open"), OpenHelper(call));
        }
        reason = null;
        return true;
    }

    internal static bool IsSessionFactory(IInvocationOperation call, IAssemblySymbol execution) =>
        call.TargetMethod is { Name: "Borrow" or "Own", IsStatic: true } &&
        SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, execution.GetTypeByMetadataName("Korda.Orm.Execution.OrmSession"));

    // Equal public metadata alone does not prove the internal dialect rules that permit rendering.
    internal static bool IsDialectFactory(IOperation? operation) => operation is IInvocationOperation
        { TargetMethod: { Name: "Create", IsStatic: true } method } &&
        method.ContainingType.ToDisplayString() is ("Korda.Orm.SqliteProfile" or "Korda.Orm.PostgreSqlProfile" or
            "Korda.Orm.MySqlProfile" or "Korda.Orm.MariaDbProfile") &&
        method.ContainingAssembly.Name == "Korda.Orm.Dialects." + method.ContainingType.Name[..^"Profile".Length];

    private static string OpenHelper(IInvocationOperation call)
    {
        // Reuse the original names and defaults so C# evaluates and converts the arguments in
        // their original source order, including named and omitted arguments.
        bool borrow = call.TargetMethod.Name == "Borrow";
        string transactionDeclaration = borrow ? "global::System.Data.Common.DbTransaction? transaction = null, " : "";
        string transactionArgument = borrow ? "transaction, " : "";
        const string exec = "global::Korda.Orm.Execution.";
        return $$"""
            internal static ({{exec}}OrmSession Session, global::Korda.Orm.SqlProfile Profile) Open(
                global::System.Data.Common.DbConnection connection, global::Korda.Orm.SqlProfile profile, {{exec}}ProviderServices services,
                {{transactionDeclaration}}{{exec}}CommandOptions? options = null)
                => ({{exec}}OrmSession.{{call.TargetMethod.Name}}(connection, profile, services, {{transactionArgument}}options), profile);
            """;
    }
}
