using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static class SessionConstruction
{
    internal static bool TryDescribe(IInvocationOperation call, IAssemblySymbol execution,
        [NotNullWhen(true)] out string? helper, [NotNullWhen(false)] out string? reason)
    {
        helper = null;
        reason = "An existing session does not expose its dispatch profile.";
        var owner = execution.GetTypeByMetadataName("Korda.Orm.Execution.OrmSession");
        if (!SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, owner) ||
            call.TargetMethod.Name is not ("Borrow" or "Own") || !call.TargetMethod.IsStatic)
            return false;

        // A manually constructed profile can compare equal but lack dialect rules. Only trusted
        // factory results establish that the original Fluent expression would be renderable.
        reason = "The actual session profile does not have proven dialect-factory provenance.";
        if (call.Arguments.Single(a => a.Parameter?.Name == "profile").Value is not IInvocationOperation create ||
            create.TargetMethod is not { Name: "Create", IsStatic: true } method ||
            method.ContainingType.ToDisplayString() is not ("Korda.Orm.SqliteProfile" or "Korda.Orm.PostgreSqlProfile" or
                "Korda.Orm.MySqlProfile" or "Korda.Orm.MariaDbProfile") ||
            method.ContainingAssembly.Name != "Korda.Orm.Dialects." + method.ContainingType.Name[..^"Profile".Length])
            return false;

        // Reuse the original names and defaults so C# evaluates and converts the arguments in
        // their original source order, including named and omitted arguments.
        bool borrow = call.TargetMethod.Name == "Borrow";
        string transactionDeclaration = borrow ? "global::System.Data.Common.DbTransaction? transaction = null, " : "";
        string transactionArgument = borrow ? "transaction, " : "";
        const string exec = "global::Korda.Orm.Execution.";
        helper = $$"""
            internal static ({{exec}}OrmSession Session, global::Korda.Orm.SqlProfile Profile) Open(
                global::System.Data.Common.DbConnection connection, global::Korda.Orm.SqlProfile profile, {{exec}}ProviderServices services,
                {{transactionDeclaration}}{{exec}}CommandOptions? options = null)
                => ({{exec}}OrmSession.{{call.TargetMethod.Name}}(connection, profile, services, {{transactionArgument}}options), profile);
            """;
        reason = null;
        return true;
    }
}
