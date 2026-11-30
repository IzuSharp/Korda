namespace Korda.Orm.Precompile.Protocol;

internal static class ProtocolPaths
{
    internal static void Validate(CompilerRequest request, string requestPath, string resultPath)
    {
        var root = request.Output.IntermediateRoot;
        if (!Path.IsPathFullyQualified(root) || Path.GetFullPath(root) != root ||
            !Guid.TryParseExact(request.Output.InvocationId, "N", out _) ||
            request.Output.ResultManifestPath != resultPath || requestPath == resultPath)
            throw Invalid();
        foreach (var path in new[] { requestPath, resultPath })
        {
            if (!Path.IsPathFullyQualified(path) || Path.GetFullPath(path) != path) throw Invalid();
            var relative = Path.GetRelativePath(root, path);
            if (relative is "." or ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                Path.IsPathRooted(relative)) throw Invalid();
            var current = root;
            foreach (var part in relative.Split(Path.DirectorySeparatorChar))
            {
                current = Path.Combine(current, part);
                if (new FileInfo(current).LinkTarget is not null) throw Invalid();
            }
        }
    }

    private static ProtocolException Invalid() => new("ORMPC018", "Invalid invocation request or result path ownership.");
}
