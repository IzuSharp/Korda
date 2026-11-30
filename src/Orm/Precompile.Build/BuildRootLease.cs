using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

/// <summary>Holds the intermediate directory exclusively through the entire MSBuild submission.</summary>
public sealed class BuildRootLease : Microsoft.Build.Utilities.Task
{
    /// <summary>Absolute path of the project owning this build invocation.</summary>
    [Required] public string ProjectFile { get; set; } = "";

    /// <summary>Intermediate directory for this project, TFM and configuration.</summary>
    [Required] public string IntermediateRoot { get; set; } = "";

    /// <summary>Identity of this project invocation, stable through Build, Publish and Clean.</summary>
    [Required] public string InvocationId { get; set; } = "";

    /// <inheritdoc/>
    public override bool Execute()
    {
        // Only the MSBuild engine assembly supplies the node-owned registry in this SDK;
        // the standalone task-host executable has a separate Build-lifetime cache.
        var assembly = BuildEngine.GetType().Assembly.GetName();
        if (BuildEngine is not IBuildEngine4 engine || assembly.Name != "Microsoft.Build" ||
            !assembly.GetPublicKeyToken().AsSpan().SequenceEqual(typeof(IBuildEngine4).Assembly.GetName().GetPublicKeyToken()))
            return Error("ORMPC001", "The build lease requires in-process MSBuild registration.");

        try
        {
            var project = Path.GetFullPath(ProjectFile);
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(IntermediateRoot, Path.GetDirectoryName(project)!));
            if (!Guid.TryParseExact(InvocationId, "N", out _))
                return Error("ORMPC018", "Invalid build invocation identity.");

            var key = ("KordaOrm.BuildLease.v1", project, root, InvocationId);
            const RegisteredTaskObjectLifetime lifetime = RegisteredTaskObjectLifetime.Build;
            if (engine.GetRegisteredTaskObject(key, lifetime) is FileStream) return true;
            string lockPath = Path.Combine(root, "KordaOrm.Build.lock");
            if (new DirectoryInfo(root).LinkTarget != null || new FileInfo(lockPath).LinkTarget != null)
                return Error("ORMPC018", "The intermediate root and lock must be owned paths.");
            Directory.CreateDirectory(root);
            var handle = new FileStream(lockPath, FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            bool retained = false;
            try
            {
                engine.RegisterTaskObject(key, handle, lifetime, allowEarlyCollection: false);
                retained = ReferenceEquals(handle, engine.GetRegisteredTaskObject(key, lifetime));
                return retained || Error("ORMPC018", "MSBuild did not retain the build lease.");
            }
            finally
            {
                if (!retained) handle.Dispose();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Error("ORMPC018", "Cannot acquire the build lease. Concurrent builds require distinct intermediate, output and publish roots.");
        }
    }

    private bool Error(string code, string message)
    {
        Log.LogError(null, code, null, ProjectFile, 0, 0, 0, 0, message);
        return false;
    }
}
