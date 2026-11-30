using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

/// <summary>Removes the two transport files created for this project invocation.</summary>
public sealed class DiscardRequest : Microsoft.Build.Utilities.Task
{
    /// <summary>Normalized original request path.</summary>
    [Required] public string RequestPath { get; set; } = "";
    /// <summary>Validated intermediate root of the calling project.</summary>
    [Required] public string IntermediateRoot { get; set; } = "";
    /// <summary>The build-lifetime invocation identity.</summary>
    [Required] public string InvocationId { get; set; } = "";

    /// <inheritdoc/>
    public override bool Execute()
    {
        try
        {
            var owner = Path.GetFullPath(Path.Combine(IntermediateRoot, "KordaOrm", "requests", InvocationId));
            if (!Guid.TryParseExact(InvocationId, "N", out _) || RequestPath != Path.Combine(owner, "request.json"))
                throw new IOException();
            for (var dir = new DirectoryInfo(owner); dir is not null; dir = dir.Parent)
            {
                if (dir.LinkTarget != null) throw new IOException();
                if (dir.FullName == Path.GetFullPath(IntermediateRoot)) break;
            }
            foreach (var leaf in new[] { "request.json", "result.json" })
            {
                var path = Path.Combine(owner, leaf);
                if (new FileInfo(path).LinkTarget != null) throw new IOException();
                File.Delete(path);
            }
            if (Directory.Exists(owner) && !Directory.EnumerateFileSystemEntries(owner).Any()) Directory.Delete(owner);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.LogError(null, "ORMPC018", null, RequestPath, 0, 0, 0, 0, "Cannot clean the invocation's transport files.");
            return false;
        }
    }
}
