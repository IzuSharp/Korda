using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ProviderProfileFactory
{
    // Equal public metadata alone does not prove the internal dialect rules that permit rendering.
    internal static bool IsTrusted(IOperation? operation) => operation is IInvocationOperation
        { TargetMethod: { Name: "Create", IsStatic: true } method } &&
        method.ContainingType.ToDisplayString() is ("Korda.Orm.SqliteProfile" or "Korda.Orm.PostgreSqlProfile" or
            "Korda.Orm.MySqlProfile" or "Korda.Orm.MariaDbProfile") &&
        method.ContainingAssembly.Name == "Korda.Orm.Dialects." + method.ContainingType.Name[..^"Profile".Length];
}
