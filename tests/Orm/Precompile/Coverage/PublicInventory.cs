using System.Text.Json;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;

internal static class PublicInventory
{
    internal static void Verify(Compilation compilation, string directory)
    {
        var types = new Dictionary<(string Assembly, string Type), INamedTypeSymbol>();
        var metadata = new Dictionary<(string Assembly, string Type, string Method), List<SignatureIdentity>>();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(directory, "operations"), "*.json"))
        {
            using var family = JsonDocument.Parse(File.ReadAllBytes(path));
            foreach (var op in family.RootElement.GetProperty("Operations").EnumerateArray())
            foreach (var row in op.GetProperty("CSharpMethods").EnumerateArray())
            {
                string Text(string key) => row.GetProperty(key).GetString()!;
                var parameters = row.GetProperty("Parameters").EnumerateArray().ToArray();
                var signature = new SignatureIdentity(Text("Assembly"), "", Text("DeclaringType"), Text("MethodName"),
                    row.GetProperty("GenericArity").GetInt32(), parameters.Select(p => p.GetProperty("Type").GetString()!).ToArray(),
                    parameters.Select(p => p.GetProperty("RefKind").GetString()!).ToArray(), Text("ReturnType"));
                var group = (signature.Assembly, signature.DeclaringType, signature.MethodName);
                if (!metadata.TryGetValue(group, out var overloads)) metadata.Add(group, overloads = []);
                overloads.Add(signature);
            }
        }

        var assemblies = compilation.SourceModule.ReferencedAssemblySymbols.ToDictionary(a => a.Identity.GetDisplayName());
        var resolved = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        foreach (var ((assembly, type, name), overloads) in metadata)
        {
            if (!types.TryGetValue((assembly, type), out var owner))
            {
                owner = assemblies[assembly].GetTypeByMetadataName(type) ?? throw new Exception("Missing type " + type);
                types.Add((assembly, type), owner);
            }
            var candidates = owner.GetMembers().OfType<IMethodSymbol>()
                .Where(m => m.MetadataName == name && m.DeclaredAccessibility == Accessibility.Public).ToArray();
            foreach (var signature in overloads)
            {
                var matches = candidates.Where(signature.MatchesMetadata).ToArray();
                if (matches.Length != 1)
                    throw new Exception($"Expected one public symbol for {type}.{name}({string.Join(", ", signature.ParameterTypes)}), found {matches.Length}.");
                resolved.Add(matches[0]);
            }
        }
        ExtensionSpellingCases.Verify(resolved);
        Console.WriteLine($"Resolved {resolved.Count} distinct source-catalogue method identities in actual CLR metadata.");
    }
}
