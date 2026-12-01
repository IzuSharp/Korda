using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class QueryOrderProof
{
    internal static bool Supported(IMethodSymbol method) => method.ContainingType.ContainingAssembly.Name == "Korda.Orm.Language" &&
        method.Name is nameof(OrderFields.OrderBy) or nameof(OrderFields.AddOrderBy) or nameof(QueryOrderModel.WithOrderBy) &&
        method.Parameters is [{ Type: INamedTypeSymbol { Name: "Query", Arity: 1 } }, ..] &&
        (method.ContainingType.Name == nameof(OrderFields) &&
            method.Parameters.Skip(1).All(p => p.Type is INamedTypeSymbol { Name: "IOrderField", Arity: 1 }) ||
         method.ContainingType.Name is nameof(OrderFields) or nameof(QueryOperations) or nameof(QueryOrderModel) &&
             method.Parameters is [_, var keys] && (Sequence(keys.Type) is not null || Positions(keys.Type)));

    internal static bool Page(string? operation) => operation is "query.limit" or "query.offset" or "query.fetch-percent" or "query.fetch-ties";

    internal static bool RawCount(IMethodSymbol method, IParameterSymbol parameter) =>
        method.ContainingAssembly.Name == "Korda.Orm.Language" && parameter.Ordinal == 1 &&
        method.Name is nameof(QueryOperations.Limit) or nameof(QueryOperations.Offset) &&
        (method.ContainingType.Name == nameof(QueryOperations) && parameter.Type.SpecialType == SpecialType.System_Int32 ||
         method.ContainingType.Name == nameof(FetchOperations) && parameter.Type.SpecialType == SpecialType.System_Int64);

    internal static bool FixedPageArgument(IMethodSymbol method, IParameterSymbol parameter) =>
        parameter.Ordinal > 0 && (parameter.Type.SpecialType == SpecialType.System_Boolean ||
            method.Name == nameof(QueryOperations.LimitLiteral) && parameter.Type.SpecialType == SpecialType.System_Int32);

    internal static bool ClearPage(IArgumentOperation argument) => argument.Parameter?.Type.Name == nameof(IField) &&
        argument.Value.ConstantValue is { HasValue: true, Value: null };

    internal static bool Positions(ITypeSymbol type) => type is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Int32 };

    internal static bool Set(string? operation) => operation is "set.union" or "set.unionall" or "set.except" or "set.exceptall"
        or "set.intersect" or "set.intersectall";

    internal static INamedTypeSymbol? Sequence(ITypeSymbol type) => Lowering.FixedRowComparison.SequenceElement(type) is
        { Name: nameof(IOrderField) or nameof(SortField), Arity: 0, ContainingAssembly.Name: "Korda.Orm.Contracts" } key ? key : null;

    internal static bool Enum(ITypeSymbol type) => type is { TypeKind: TypeKind.Enum, Name: nameof(NullOrder) or nameof(SortDirection),
        ContainingAssembly.Name: "Korda.Orm.Contracts" };

    internal static int EnumValue(IArgumentOperation argument) => argument.Value.ConstantValue.Value is int number
        ? number : Convert.ToInt32(argument.Value.ConstantValue.Value, System.Globalization.CultureInfo.InvariantCulture);

    internal static bool ErasedCursor(IMethodSymbol method) => method.Name == nameof(SeekOperations.SeekValues) &&
        method.ContainingType is { Name: nameof(SeekOperations), ContainingAssembly.Name: "Korda.Orm.Language" };

    internal static bool Cursor(IMethodSymbol method) => method.ContainingType is { Name: nameof(SeekOperations), ContainingAssembly.Name: "Korda.Orm.Language" } &&
        method.Name is nameof(SeekOperations.Seek) or nameof(SeekOperations.SeekBefore) or nameof(SeekOperations.SeekAfter)
            or nameof(SeekOperations.AddSeekBefore) or nameof(SeekOperations.AddSeekAfter) or nameof(SeekOperations.SeekValues);

    internal static bool ScalarCursorInput(ITypeSymbol type) => type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Int16
        or SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_String or SpecialType.System_Double or SpecialType.System_Decimal;

    internal static bool Collection(IMethodSymbol method) => method.Name is nameof(Sql.Multiset) or nameof(Sql.Collect);
}
