using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Catalog;

// Keep runtime reflection types and Compilation objects out of persisted row identities.
internal sealed record SignatureIdentity(string Assembly, string DocumentationId, string DeclaringType,
    string MethodName, int GenericArity, string[] ParameterTypes, string[] RefKinds, string ReturnType)
{
    internal bool Matches(IMethodSymbol symbol)
    {
        var method = (symbol.ReducedFrom ?? symbol).OriginalDefinition;
        return method.GetDocumentationCommentId() == DocumentationId && MatchesMetadata(method);
    }

    internal bool MatchesMetadata(IMethodSymbol method) =>
            method.ContainingAssembly.Identity.GetDisplayName() == Assembly && method.MetadataName == MethodName &&
            FullName(method.ContainingType) == DeclaringType && method.Arity == GenericArity &&
            method.Parameters.Length == ParameterTypes.Length && TypeName(method.ReturnType) == ReturnType &&
            method.Parameters.Select(p => TypeName(p.Type)).SequenceEqual(ParameterTypes) &&
            method.Parameters.Select(p => p.RefKind switch
            {
                RefKind.None => "none", RefKind.Ref => "ref", RefKind.In => "in",
                RefKind.Out => "out", RefKind.RefReadOnlyParameter => "ref-readonly", _ => null
            }).SequenceEqual(RefKinds);

    private static string FullName(INamedTypeSymbol type) => type.ContainingType is { } outer
        ? FullName(outer) + "+" + type.MetadataName
        : type.ContainingNamespace.IsGlobalNamespace ? type.MetadataName
        : type.ContainingNamespace.ToDisplayString() + "." + type.MetadataName;

    private static string TypeName(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => TypeName(array.ElementType) + "[" + new string(',', array.Rank - 1) + "]",
        ITypeParameterSymbol parameter => parameter.TypeParameterKind == TypeParameterKind.Method
            ? "!!" + parameter.Ordinal : "!" + (parameter.Ordinal + ParentArity(parameter.ContainingType.ContainingType)),
        INamedTypeSymbol named => FullName(named) +
            (named.IsGenericType ? "<" + string.Join(",", TypeArguments(named).Select(TypeName)) + ">" : ""),
        IDynamicTypeSymbol => "System.Object",
        _ => throw CatalogValidator.Invalid($"Unrecognized signature type '{type.Kind}'.")
    };

    private static int ParentArity(INamedTypeSymbol? type) =>
        type is null ? 0 : type.Arity + ParentArity(type.ContainingType);

    private static IEnumerable<ITypeSymbol> TypeArguments(INamedTypeSymbol type) =>
        type.ContainingType is null ? type.TypeArguments : TypeArguments(type.ContainingType).Concat(type.TypeArguments);
}
