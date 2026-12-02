using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Metadata;

internal static class ClrIdentityBuilder
{
    internal static ClrTypeIdentity FromSymbol(ITypeSymbol symbol, Microsoft.CodeAnalysis.Compilation compilation)
    {
        var result = new StringBuilder("clr1;");
        Append(result, symbol, compilation);
        return new(result.ToString());
    }

    private static void Append(StringBuilder result, ITypeSymbol symbol, Microsoft.CodeAnalysis.Compilation compilation)
    {
        if (symbol.TypeKind == TypeKind.Dynamic) symbol = compilation.GetSpecialType(SpecialType.System_Object);
        if (symbol is IArrayTypeSymbol array)
        {
            result.Append(array.IsSZArray ? 'S' : 'A').Append(array.Rank.ToString(CultureInfo.InvariantCulture)).Append(';');
            Append(result, array.ElementType, compilation);
            return;
        }
        if (symbol is not INamedTypeSymbol { IsRefLikeType: false, IsUnboundGenericType: false } named ||
            named.TypeKind == TypeKind.Error || named.SpecialType == SpecialType.System_Void || named.IsAnonymousType)
            throw new ArgumentException("A SQL carrier requires a closed CLR type.", nameof(symbol));

        named = named.TupleUnderlyingType ?? named;
        var levels = new Stack<INamedTypeSymbol>();
        for (var level = named; level is not null; level = level.ContainingType) levels.Push(level);
        var spaces = new Stack<string>();
        for (var space = named.ContainingNamespace; !space.IsGlobalNamespace; space = space.ContainingNamespace)
            spaces.Push(space.MetadataName);
        var prefix = spaces.Count == 0 ? "" : string.Join('.', spaces) + ".";
        string metadataName = prefix + string.Join('+', levels.Select(level => level.MetadataName));
        var assembly = named.ContainingAssembly.Identity;
        string name = assembly.Name, version = assembly.Version.ToString(4);
        string culture = assembly.CultureName ?? "";
        string token = Convert.ToHexStringLower(assembly.PublicKeyToken.AsSpan());
        if (PlatformAssemblyIdentityCatalog.Contains(name, version, culture, token, metadataName))
        {
            name = "@platform/net11.0";
            version = culture = token = "";
        }
        AppendNamed(result, name, version, culture, token, metadataName, levels.Sum(level => level.Arity));
        foreach (var level in levels)
            foreach (var argument in level.TypeArguments) Append(result, argument, compilation);
    }

    internal static ClrTypeIdentity ClosedGeneric(string assembly, string version, string token, string name, ClrTypeIdentity element)
    {
        const string prefix = "clr1;";
        var result = new StringBuilder(prefix);
        AppendNamed(result, assembly, version, "", token, name, 1);
        result.Append(element.CanonicalName.AsSpan(prefix.Length));
        return new(result.ToString());
    }

    private static void AppendNamed(StringBuilder result, string name, string version, string culture, string token, string metadataName, int arity)
    {
        result.Append('N');
        foreach (var part in new[] { name, version, culture, token, metadataName })
            result.Append(Encoding.UTF8.GetByteCount(part).ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
        result.Append(arity.ToString(CultureInfo.InvariantCulture)).Append(';');
    }
}
