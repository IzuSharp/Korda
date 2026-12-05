using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Korda.Orm;

/// <summary>The versioned, assembly-qualified identity shared by runtime and compiler SQL descriptors.</summary>
public sealed record ClrTypeIdentity
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>Gets the canonical, length-prefixed CLR name.</summary>
    public string CanonicalName { get; }

    internal ClrTypeIdentity(string canonicalName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalName);
        CanonicalName = canonicalName;
    }

    /// <summary>Encodes the identity of a closed runtime carrier without examining its members.</summary>
    public static ClrTypeIdentity FromRuntime(Type type)
    {
        if (type is null) throw Diagnostics.Argument("KORM-TYPE-001", nameof(type), "A CLR carrier is required.");
        var result = new StringBuilder("clr1;");
        AppendType(result, type);
        return new(result.ToString());
    }

    internal static ClrTypeIdentity ClosedGeneric(string assembly, string version, string token, string name, ClrTypeIdentity element)
    {
        const string prefix = "clr1;";
        var result = new StringBuilder(prefix);
        AppendNamed(result, assembly, version, "", token, name, 1);
        result.Append(element.CanonicalName.AsSpan(prefix.Length));
        return new(result.ToString());
    }

    private static void AppendType(StringBuilder result, Type type)
    {
        if (type.ContainsGenericParameters || type.IsPointer || type.IsFunctionPointer ||
            type.IsByRef || type.IsByRefLike || type == typeof(void))
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(type), "A SQL carrier must be a closed, supported CLR type.");

        if (type.IsArray)
        {
            result.Append(type.IsSZArray ? 'S' : 'A');
            result.Append(type.GetArrayRank().ToString(CultureInfo.InvariantCulture)).Append(';');
            AppendType(result, type.GetElementType()!);
            return;
        }

        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        var metadataName = GetMetadataName(definition);
        var assembly = definition.Assembly.GetName();
        var name = assembly.Name!;
        var version = assembly.Version!.ToString(4);
        var culture = assembly.CultureName ?? "";
        var token = Convert.ToHexStringLower(assembly.GetPublicKeyToken() ?? []);
        if (PlatformAssemblyIdentityCatalog.Contains(name, version, culture, token, metadataName))
        {
            name = "@platform/net11.0";
            version = culture = token = "";
        }

        var arguments = type.IsGenericType ? type.GetGenericArguments() : Type.EmptyTypes;
        AppendNamed(result, name, version, culture, token, metadataName, arguments.Length);
        foreach (var argument in arguments)
            AppendType(result, argument);
    }

    internal static void AppendNamed(StringBuilder result, string name, string version, string culture, string token, string metadataName, int arity)
    {
        result.Append('N');
        AppendString(result, name);
        AppendString(result, version);
        AppendString(result, culture);
        AppendString(result, token);
        AppendString(result, metadataName);
        result.Append(arity.ToString(CultureInfo.InvariantCulture)).Append(';');
    }

    private static string GetMetadataName(Type definition)
    {
        if (definition.DeclaringType is Type outer)
            return GetMetadataName(outer) + "+" + definition.Name;
        return string.IsNullOrEmpty(definition.Namespace) ? definition.Name : definition.Namespace + "." + definition.Name;
    }

    private static void AppendString(StringBuilder buffer, string value) =>
        buffer.Append(Utf8.GetByteCount(value).ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
}

internal static partial class PlatformAssemblyIdentityCatalog
{
    private static readonly FrozenDictionary<string, string[]> TypeAliases = ReadTypeAliases();

    internal static bool Contains(string assemblyName, string version, string culture, string token, string metadataName)
    {
        if (!TypeAliases.TryGetValue(metadataName, out var aliases))
            return false;
        string identity = string.Concat(assemblyName, "|", version, "|", culture, "|", token);
        return Array.IndexOf(aliases, identity) >= 0;
    }

    private static FrozenDictionary<string, string[]> ReadTypeAliases()
    {
        var assemblies = AssemblyTable.Split('\n');
        var names = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string[] currentGroup = [];
        foreach (string line in TypeTable.Split('\n'))
        {
            if (line.StartsWith('#'))
                currentGroup = Array.ConvertAll(line[1..].Split(','), index => assemblies[int.Parse(index, CultureInfo.InvariantCulture)]);
            else
                names.Add(line, currentGroup);
        }
        return names.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
