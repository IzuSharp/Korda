using System.Collections.Immutable;
using System.Reflection;
using System.Security.Cryptography;
using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

internal sealed class RequestFiles(string projectDirectory, ImmutableArray<PathMapping> mappings)
{
    private readonly Dictionary<string, string> hashes = new(StringComparer.Ordinal);

    internal string PathOf(string path) => Path.GetFullPath(path, projectDirectory);

    internal ContentFile File(string path, string? logicalPath = null)
    {
        string full = PathOf(path);
        if (!hashes.TryGetValue(full, out var hash))
        {
            using var stream = System.IO.File.OpenRead(full);
            hashes.Add(full, hash = Convert.ToHexStringLower(SHA256.HashData(stream)));
        }
        return new(full, logicalPath ?? LogicalPath(full), hash);
    }

    internal string LogicalPath(string full)
    {
        foreach (var map in mappings)
        {
            string source = Path.TrimEndingDirectorySeparator(PathOf(map.From));
            string relative = Path.GetRelativePath(source, full);
            if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal))
                return Path.Combine(map.To, relative);
        }
        return Path.GetRelativePath(projectDirectory, full);
    }

    internal ContentFile Item(ITaskItem item)
    {
        var link = item.GetMetadata("Link");
        return File(item.GetMetadata("FullPath"), string.IsNullOrEmpty(link) ? null : link);
    }

    internal static ImmutableDictionary<string, string> Metadata(ITaskItem item)
    {
        var values = item.CloneCustomMetadata();
        return values.Keys.Cast<string>().ToImmutableDictionary(key => key, key => (string)values[key]!,
            StringComparer.OrdinalIgnoreCase);
    }

    internal VersionedTool Tool(string path, string? name = null, string? version = null)
    {
        var file = File(path);
        var identity = AssemblyName.GetAssemblyName(file.FullPath);
        return new(name ?? identity.Name!, version ?? identity.Version!.ToString(), file.Sha256);
    }

    internal static ImmutableArray<PathMapping> ParseMap(string value)
    {
        // Csc uses doubled commas and equals signs to escape separators in path map entries.
        var maps = ImmutableArray.CreateBuilder<PathMapping>();
        var component = new System.Text.StringBuilder();
        string? source = null;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c is ',' or '=' && i + 1 < value.Length && value[i + 1] == c)
            {
                component.Append(c);
                i++;
            }
            else if (c == '=' && source is null)
            {
                source = component.ToString();
                component.Clear();
            }
            else if (c == ',') Finish();
            else component.Append(c);
        }
        if (source is not null || component.Length > 0) Finish();
        return maps.ToImmutable();

        void Finish()
        {
            if (string.IsNullOrEmpty(source) || component.Length == 0)
                throw new InvalidDataException("ORMPC006: invalid C# path map.");
            maps.Add(new(source, component.ToString()));
            source = null;
            component.Clear();
        }
    }
}
