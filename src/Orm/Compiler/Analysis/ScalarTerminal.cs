using System.Diagnostics.CodeAnalysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// The enclosing C# expression returns Task<T> for asynchronous endpoints. Rendering
// and row mapping use T in both cases. Keep these identities separate through emit.
internal sealed record ScalarTerminal(string OperationId, ITypeSymbol RowType, bool IsAsync)
{
    internal ScalarValueType? ValueType { get; private init; }
    internal bool IsArrayRow => Generation.Discovery.ResultUsageDiscovery.IsSqlArray(RowType);
    internal bool HasSupportedRow => ValueType is not null;
    internal bool IsTypedRow => RowType is INamedTypeSymbol { Name: "Row", Arity: >= 1 and <= 22 } row &&
        row.ContainingNamespace.ToDisplayString() == "Korda.Orm" &&
        row.ContainingAssembly.Identity.GetDisplayName() == typeof(Row<,>).Assembly.FullName;
    internal bool IsDynamicRecord => RowType.ToDisplayString() == typeof(DynamicRecord).FullName &&
        RowType.ContainingAssembly.Identity.GetDisplayName() == typeof(DynamicRecord).Assembly.FullName;

    internal static bool TryResolve(IInvocationOperation call, Microsoft.CodeAnalysis.Compilation compilation,
        [NotNullWhen(true)] out ScalarTerminal? terminal)
    {
        terminal = null;
        var method = call.TargetMethod;
        if (method.Name == "AsCommand" && method.TypeArguments is [var entryRow] &&
            method.ContainingAssembly.Name == "Korda.Orm.Execution" &&
            SymbolEqualityComparer.Default.Equals(method.ContainingType, compilation.GetTypeByMetadataName("Korda.Orm.Execution.ExecutionCommandExtensions")) &&
            SymbolEqualityComparer.Default.Equals(method.ReturnType, compilation.GetTypeByMetadataName("Korda.Orm.Execution.ExecutionCommand")))
        {
            terminal = new("execution.as-command", entryRow, false) { ValueType = ResultType(entryRow, compilation) };
            return true;
        }
        if (method.ContainingAssembly.Name != "Korda.Orm.Execution" ||
            !SymbolEqualityComparer.Default.Equals(method.ContainingType,
                method.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.Execution.QueryExecutionExtensions")) ||
            method.TypeArguments is not [var row])
            return false;
        string? operation = method.Name switch
        {
            "First" or "FirstAsync" => "execution.first",
            "FirstOrDefault" or "FirstOrDefaultAsync" => "execution.first-or-default",
            "StreamAsync" => "execution.stream",
            "ToList" or "ToListAsync" => "execution.to-list",
            "Single" or "SingleAsync" => "execution.single",
            "SingleOrDefault" or "SingleOrDefaultAsync" => "execution.single-or-default",
            _ => null
        };
        if (operation is null) return false;
        bool isAsync = method.Name.EndsWith("Async", StringComparison.Ordinal);
        bool mapped = HasExplicitMapping(method);
        if (call.Arguments.Length != (isAsync ? 3 : 2) + (mapped ? 1 : 0) || call.Arguments.Any(a => a.Parameter?.RefKind != RefKind.None))
            return false;
        ITypeSymbol? result = call.Type;
        if (isAsync)
        {
            var wrapper = compilation.GetTypeByMetadataName(method.Name == "StreamAsync"
                ? "System.Collections.Generic.IAsyncEnumerable`1" : "System.Threading.Tasks.Task`1");
            if (result is not INamedTypeSymbol { TypeArguments: [var element] } asynchronous ||
                !SymbolEqualityComparer.Default.Equals(asynchronous.OriginalDefinition, wrapper) ||
                !SymbolEqualityComparer.Default.Equals(method.Parameters[^1].Type, compilation.GetTypeByMetadataName("System.Threading.CancellationToken")))
                return false;
            operation += "-async";
            result = element;
        }
        if (method.Name is "ToList" or "ToListAsync")
        {
            if (result is not INamedTypeSymbol { TypeArguments: [var item] } list ||
                !SymbolEqualityComparer.Default.Equals(list.OriginalDefinition, compilation.GetTypeByMetadataName("System.Collections.Generic.List`1")))
                return false;
            result = item;
        }
        if (!SymbolEqualityComparer.Default.Equals(result, row)) return false;
        terminal = new(operation, row, isAsync) { ValueType = ResultType(row, compilation) };
        return true;
    }

    internal static bool HasExplicitMapping(IMethodSymbol method) =>
        method.Parameters.Length > 2 && method.TypeArguments is [var row] &&
        method.Parameters[2].Type is INamedTypeSymbol { TypeArguments: [var mapped] } type &&
        SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, method.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.Execution.CompiledMapping`1")) &&
        SymbolEqualityComparer.Default.Equals(row, mapped);

    internal static ScalarValueType? ResultType(ITypeSymbol row, Microsoft.CodeAnalysis.Compilation compilation) =>
        ScalarValueType.Find(row) ?? DocumentScalar.Find(row) ??
        (SymbolEqualityComparer.Default.Equals(row, compilation.GetTypeByMetadataName("Korda.Orm.SqlTupleId")) &&
            row.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTupleId).Assembly.FullName ? ScalarValueType.TupleId : null) ??
        (SymbolEqualityComparer.Default.Equals(row, compilation.GetTypeByMetadataName("Korda.Orm.SqlXml")) ? ScalarValueType.Xml : null) ??
        PostgresDeclarationRecipe.Result(row, compilation);
}
