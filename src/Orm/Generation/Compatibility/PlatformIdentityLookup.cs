using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Korda.Orm;

// Use the checked-in Contracts reference/runtime alias table in the portable compiler host.
internal static partial class PlatformAssemblyIdentityCatalog
{
    private static readonly Dictionary<string, string[]> Aliases = ReadAliases();

    internal static bool Contains(string name, string version, string culture, string token, string metadataName)
        => Aliases.TryGetValue(metadataName, out var aliases) &&
           Array.IndexOf(aliases, string.Concat(name, "|", version, "|", culture, "|", token)) >= 0;

    private static Dictionary<string, string[]> ReadAliases()
    {
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var identities = AssemblyTable.Split('\n');
        string[] group = [];
        foreach (string line in TypeTable.Split('\n'))
        {
            if (line[0] == '#')
                group = line.Substring(1).Split(',').Select(i => identities[int.Parse(i, CultureInfo.InvariantCulture)]).ToArray();
            else
                result.Add(line, group);
        }
        return result;
    }
}
