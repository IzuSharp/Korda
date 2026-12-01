using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record SitePolicy(SqlPrecompilePolicy Policy, ImmutableArray<ProfileCandidate> Profiles, string? Error)
{
    internal static SitePolicy Resolve(SemanticModel model, SyntaxNode syntax, SqlPrecompilePolicy buildPolicy,
        ImmutableArray<ProfileCandidate> profiles, CancellationToken token, ImmutableArray<string>? defaultProfiles)
    {
        if (buildPolicy == SqlPrecompilePolicy.Off) return new(buildPolicy, [], null);
        var attribute = model.Compilation.SourceModule.ReferencedAssemblySymbols
            .FirstOrDefault(a => a.Name == "Korda.Orm.Contracts")?.GetTypeByMetadataName("Korda.Orm.SqlPrecompileAttribute");
        SqlPrecompilePolicy? selected = null;
        ImmutableArray<string> names = default;
        for (var owner = model.GetEnclosingSymbol(syntax.SpanStart, token); owner != null; owner = owner.ContainingSymbol)
        {
            var declarations = owner.GetAttributes().Where(a => attribute is not null &&
                SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute)).ToArray();
            if (declarations.Length == 0) continue;
            if (declarations.Length != 1 || declarations[0].ConstructorArguments is not [{ Value: int value }] ||
                !Enum.IsDefined((SqlPrecompilePolicy)value))
                return new(buildPolicy, [], "Invalid precompilation policy declaration.");
            var options = declarations[0].NamedArguments;
            if (selected is null)
            {
                selected = (SqlPrecompilePolicy)value;
                if (selected == SqlPrecompilePolicy.Off && string.IsNullOrWhiteSpace(
                    options.FirstOrDefault(kv => kv.Key == "Reason").Value.Value as string))
                    return new(buildPolicy, [], "An explicit Off policy requires a reason.");
            }
            if (!names.IsDefault) continue;
            foreach (var option in options.Where(kv => kv.Key == "ProfileNames"))
            {
                if (option.Value.Kind != TypedConstantKind.Array || option.Value.Values.IsDefaultOrEmpty)
                    return new(buildPolicy, [], "ProfileNames must select one or more declared profiles.");
                names = [.. option.Value.Values.Select(v => v.Value as string ?? "")];
            }
        }
        var effective = buildPolicy == SqlPrecompilePolicy.Require && selected == SqlPrecompilePolicy.Auto
            ? buildPolicy : selected ?? buildPolicy;
        if (profiles.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != profiles.Length)
            return new(effective, [], "Duplicate profile names.");
        if (names.IsDefault && defaultProfiles is { } defaults) names = defaults;
        if (names.IsDefault) return new(effective, profiles, null);
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length ||
            names.Any(name => string.IsNullOrWhiteSpace(name) || !profiles.Any(p => p.Name == name)))
            return new(effective, [], "ProfileNames contains an unknown, empty or duplicate name.");
        return new(effective, [.. names.Select(name => profiles.Single(p => p.Name == name) with { Opportunistic = false })], null);
    }
}
