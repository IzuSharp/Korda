using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class ForeignKeyDegreeCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog) =>
        DegreeSourceCases.Verify(directory, "foreign-key-degrees.json", basis, catalog);

    internal static void CheckImplicitProfile(string scenario, FrontendSite site, ImmutableArray<ProfileCandidate> profiles)
    {
        bool bare = scenario.StartsWith("Bare", StringComparison.Ordinal);
        int width = int.Parse(scenario[(scenario.StartsWith("Declared", StringComparison.Ordinal) ? 8 : 4)..],
            System.Globalization.CultureInfo.InvariantCulture);
        var templates = site.Plan!.Variants.Single().Templates;
        foreach (var candidate in profiles)
        {
            var reason = candidate.Profile.Family switch
            {
                DatabaseFamily.MySql when width > 16 => "mysql.index.maximum-key-parts",
                DatabaseFamily.MySql when bare => "mysql.foreign-key.explicit-target-columns",
                DatabaseFamily.MariaDb when bare => "mariadb.foreign-key.unknown-primary-key",
                _ => null
            };
            var rejected = site.RejectedProfiles.SingleOrDefault(item => item.Candidate.Name == candidate.Name);
            if (templates.ContainsKey(candidate.Name) != (reason is null) || rejected?.Reason != reason)
                throw new InvalidDataException($"{scenario} changed its {candidate.Name} primary-key route: {rejected?.Reason}.");
        }
    }
}
