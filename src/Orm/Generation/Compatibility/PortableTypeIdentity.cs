using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Generation.Compatibility;

internal static class PortableTypeIdentity
{
    internal static string FromSymbol(ITypeSymbol type)
    {
        var result = new StringBuilder("clr1;");
        AppendType(result, type);
        return result.ToString();
    }

    internal static string MetadataName(INamedTypeSymbol type) => type.ContainingType is { } outer
        ? MetadataName(outer) + "+" + type.MetadataName
        : (type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString() + ".") + type.MetadataName;

    internal static string ClosedMetadataName(INamedTypeSymbol type)
    {
        var chain = new Stack<INamedTypeSymbol>();
        for (var current = type; current is not null; current = current.ContainingType)
            if (current.Arity != 0) chain.Push(current);
        var name = MetadataName(type);
        return chain.Count == 0 ? name : name + "[" +
            string.Join(",", chain.SelectMany(owner => owner.TypeArguments).Select(FromSymbol)) + "]";
    }

    internal static bool Closed(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => Closed(array.ElementType),
        INamedTypeSymbol named => !named.IsUnboundGenericType && !named.IsRefLikeType && named.TypeKind != TypeKind.Error
            && named.SpecialType != SpecialType.System_Void && (named.ContainingType is null || Closed(named.ContainingType))
            && named.TypeArguments.All(Closed),
        _ => false
    };

    internal static bool ContainsFileLocalType(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => ContainsFileLocalType(array.ElementType),
        INamedTypeSymbol named => named.IsFileLocal ||
            named.ContainingType is { } outer && ContainsFileLocalType(outer) ||
            named.TypeArguments.Any(ContainsFileLocalType),
        _ => false
    };

    private static void AppendType(StringBuilder result, ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            result.Append(array.IsSZArray ? 'S' : 'A').Append(array.Rank.ToString(CultureInfo.InvariantCulture)).Append(';');
            AppendType(result, array.ElementType);
            return;
        }
        var named = (INamedTypeSymbol)type;
        var identity = named.ContainingAssembly.Identity;
        var name = identity.Name;
        var version = identity.Version.ToString(4);
        var culture = identity.CultureName ?? "";
        var token = string.Concat(identity.PublicKeyToken.Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        string metadataName = MetadataName(named);
        if (PlatformAssemblyIdentityCatalog.Contains(name, version, culture, token, metadataName))
        {
            name = "@platform/net11.0";
            version = culture = token = "";
        }
        result.Append('N');
        foreach (var part in new[] { name, version, culture, token, metadataName })
            result.Append(Encoding.UTF8.GetByteCount(part).ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
        var chain = new Stack<INamedTypeSymbol>();
        for (var current = named; current is not null; current = current.ContainingType)
            chain.Push(current);
        result.Append(chain.Sum(t => t.Arity).ToString(CultureInfo.InvariantCulture)).Append(';');
        foreach (var outer in chain)
            foreach (var argument in outer.TypeArguments)
                AppendType(result, argument);
    }
}
