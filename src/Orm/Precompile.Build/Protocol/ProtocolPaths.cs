namespace Korda.Orm.Precompile.Protocol;

internal static class ProtocolPaths
{
    internal static void Validate(CompilerRequest request, string requestPath, string resultPath)
    {
        var root = request.Output.IntermediateRoot;
        var invocation = request.Output.InvocationId;
        if (!Path.IsPathFullyQualified(root) || Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) != root ||
            !Guid.TryParseExact(invocation, "N", out _) || request.Output.ResultManifestPath != resultPath)
            throw Invalid();
        var owned = Path.Combine(root, "KordaOrm", "requests", invocation);
        if (requestPath != Path.Combine(owned, "request.json") || resultPath != Path.Combine(owned, "result.json"))
            throw Invalid();
        foreach (var path in new[] { root, Path.Combine(root, "KordaOrm"), Path.Combine(root, "KordaOrm", "requests"),
                                     owned, requestPath, resultPath })
            if (new FileInfo(path).LinkTarget is not null) throw Invalid();

        foreach (var path in ProtocolInputs.Files(request).Select(f => f.FullPath).Append(request.ProfilesFile.FullPath))
        {
            if (!Path.IsPathFullyQualified(path)) throw Invalid();
            var relative = Path.GetRelativePath(owned, path);
            if (relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                !Path.IsPathRooted(relative)) throw Invalid();
        }
    }

    private static ProtocolException Invalid() => new("ORMPC018", "Invalid invocation request or result path ownership.");
}
