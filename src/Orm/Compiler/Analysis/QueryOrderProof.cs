using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Analysis;

internal static class QueryOrderProof
{
    internal static bool FixedKeys(IMethodSymbol method) => method.ContainingType is
        { Name: nameof(OrderFields), ContainingAssembly.Name: "Korda.Orm.Language" } &&
        method.Name is nameof(OrderFields.OrderBy) or nameof(OrderFields.AddOrderBy) &&
        method.Parameters is [{ Type: INamedTypeSymbol { Name: "Query", Arity: 1 } }, ..] &&
        method.Parameters.Skip(1).All(p => p.Type is INamedTypeSymbol { Name: "IOrderField", Arity: 1 });

    internal static bool Collection(IMethodSymbol method) => method.Name is nameof(Sql.Multiset) or nameof(Sql.Collect);
}
