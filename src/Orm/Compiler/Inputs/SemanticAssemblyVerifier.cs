using System.Collections.Immutable;
using System.Reflection;
using System.Security.Cryptography;
using Korda.Orm.Precompile.Protocol;

namespace Korda.Orm.Compiler.Inputs;

internal static class SemanticAssemblyVerifier
{
    private static readonly HashSet<string> PureAssemblies = new(StringComparer.Ordinal)
    {
        "Korda.Orm.Contracts", "Korda.Orm.Types", "Korda.Orm.Language", "Korda.Orm.Rendering",
        "Korda.Orm.SchemaModel", "Korda.Orm.AdvancedTypes", "Korda.Orm.Nested",
        "Korda.Orm.Dialects.PostgreSql", "Korda.Orm.Dialects.Sqlite", "Korda.Orm.Dialects.MySql",
        "Korda.Orm.Dialects.MariaDb"
    };

    internal static void Verify(ImmutableArray<ReferenceInput> references, ImmutableArray<ImplementationInput> implementations)
    {
        var declared = new Dictionary<string, ImplementationInput>(StringComparer.Ordinal);
        foreach (var input in implementations)
        {
            var name = new AssemblyName(input.AssemblyIdentity).Name;
            if (name is null || !PureAssemblies.Contains(name) || input.ContractVersion != "0.4.0" ||
                !declared.TryAdd(input.AssemblyIdentity, input))
                throw Invalid();
            var privatePath = Path.Combine(AppContext.BaseDirectory, name + ".dll");
            if (Path.GetFullPath(input.HostImplementation.FullPath) != privatePath ||
                AssemblyName.GetAssemblyName(privatePath).FullName != input.AssemblyIdentity)
                throw Invalid();
            // The application's metadata reference may be a reference assembly. Compare
            // the two implementation payloads independently of the Csc binding input.
            if (input.HostImplementation.Sha256 != input.ApplicationImplementation.Sha256 ||
                Hash(privatePath) != input.HostImplementation.Sha256 ||
                Hash(input.ApplicationImplementation.FullPath) != input.ApplicationImplementation.Sha256)
                throw Invalid();
        }
        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reference in references)
        {
            var name = new AssemblyName(reference.AssemblyIdentity).Name;
            if (name is null || !PureAssemblies.Contains(name)) continue;
            if (!declared.TryGetValue(reference.AssemblyIdentity, out var input) ||
                reference.Implementation is not { } runtime ||
                Path.GetFullPath(runtime.FullPath) != Path.GetFullPath(input.ApplicationImplementation.FullPath) ||
                runtime.Sha256 != input.ApplicationImplementation.Sha256)
                throw Invalid();
            matched.Add(reference.AssemblyIdentity);
        }
        if (matched.Count != declared.Count) throw Invalid();
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static InvalidDataException Invalid() => new("ORMPC001: mismatched or missing pure semantic implementation.");
}
