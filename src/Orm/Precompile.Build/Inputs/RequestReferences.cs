using System.Collections.Immutable;
using System.Reflection;
using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

internal static class RequestReferences
{
    internal static readonly string[] Pure = ["Korda.Orm.Contracts", "Korda.Orm.Types", "Korda.Orm.Language",
        "Korda.Orm.Rendering", "Korda.Orm.SchemaModel", "Korda.Orm.AdvancedTypes", "Korda.Orm.Nested",
        "Korda.Orm.Dialects.PostgreSql", "Korda.Orm.Dialects.Sqlite", "Korda.Orm.Dialects.MySql", "Korda.Orm.Dialects.MariaDb"];

    internal static (ImmutableArray<ReferenceInput>, ImmutableArray<ImplementationInput>) Capture(
        RequestFiles files, string hostDirectory, ITaskItem[] references, ITaskItem[] runtimeFiles)
    {
        var runtime = runtimeFiles.Where(i => Path.GetExtension(i.ItemSpec).Equals(".dll", StringComparison.OrdinalIgnoreCase))
            .ToLookup(i => Path.GetFileNameWithoutExtension(i.ItemSpec), StringComparer.OrdinalIgnoreCase);
        var results = ImmutableArray.CreateBuilder<ReferenceInput>();
        var implementations = new Dictionary<string, ImplementationInput>(StringComparer.Ordinal);
        foreach (var input in references)
        {
            var file = files.Item(input);
            var identity = AssemblyName.GetAssemblyName(file.FullPath);
            var paths = runtime[identity.Name!].Select(i => i.GetMetadata("FullPath"));
            var original = input.GetMetadata("OriginalPath");
            if (original.Length > 0 && File.Exists(files.PathOf(original)))
                paths = paths.Append(files.PathOf(original));
            ContentFile? implementation = null;
            foreach (var path in paths.Distinct(StringComparer.Ordinal))
            {
                // Copy-local assets can include native libraries. Only matching CLR metadata is relevant.
                AssemblyName candidate;
                try { candidate = AssemblyName.GetAssemblyName(path); }
                catch (BadImageFormatException) { continue; }
                if (candidate.FullName != identity.FullName) continue;
                var found = files.File(path);
                if (implementation is not null && implementation.Sha256 != found.Sha256)
                    throw new InvalidDataException("ORMPC001: conflicting runtime implementations for " + identity.Name);
                implementation ??= found;
            }

            if (Pure.Contains(identity.Name, StringComparer.Ordinal))
            {
                var host = files.File(Path.Combine(hostDirectory, identity.Name + ".dll"));
                if (implementation is null || implementation.Sha256 != host.Sha256 ||
                    AssemblyName.GetAssemblyName(host.FullPath).FullName != identity.FullName)
                    throw new InvalidDataException("ORMPC001: cannot establish the runtime semantic cohort for " + identity.Name);
                implementations.TryAdd(identity.FullName, new(identity.FullName, "0.4.0", host, implementation));
            }
            var aliases = PrepareCompilerRequest.Split(input.GetMetadata("Aliases"));
            bool embed = bool.TryParse(input.GetMetadata("EmbedInteropTypes"), out var embedded) && embedded;
            results.Add(new(file, identity.FullName, aliases, embed, implementation));
        }
        return (results.ToImmutable(), [.. implementations.Values.OrderBy(i => i.AssemblyIdentity, StringComparer.Ordinal)]);
    }
}
