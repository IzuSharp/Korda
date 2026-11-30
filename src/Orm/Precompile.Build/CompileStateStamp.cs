using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

/// <summary>Invalidates CoreCompile when precompilation changes its effective source inventory.</summary>
public sealed class CompileStateStamp : Microsoft.Build.Utilities.Task
{
    /// <summary>Absolute path of the build-owned stamp.</summary>
    [Required] public string StampPath { get; set; } = "";
    /// <summary>Effective build policy.</summary>
    [Required] public string Mode { get; set; } = "";
    /// <summary>Successful request hash, or none in Off mode.</summary>
    [Required] public string InputHash { get; set; } = "";
    /// <summary>Final ordered Compile items, with Csc and source-link metadata.</summary>
    public ITaskItem[] Sources { get; set; } = [];

    /// <inheritdoc/>
    public override bool Execute()
    {
        bool off = Mode == "Off";
        if (off ? InputHash != "none" : Mode is not ("Auto" or "Require") ||
            InputHash.Length != 64 || !InputHash.All(char.IsAsciiHexDigit))
        {
            Log.LogError(null, "ORMPC006", null, null, 0, 0, 0, 0, "Invalid compilation state.");
            return false;
        }

        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var source in Sources)
            {
                // Hash framed JSON arrays so punctuation inside an item cannot join two fields.
                var metadata = source.CloneCustomMetadata();
                var keys = metadata.Keys.Cast<string>().Order(StringComparer.Ordinal).ToArray();
                var fields = new List<string> { source.ItemSpec, source.GetMetadata("FullPath") };
                foreach (var key in keys)
                {
                    fields.Add(key);
                    fields.Add((string)metadata[key]!);
                }
                hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(fields));
            }
            byte[] content = JsonSerializer.SerializeToUtf8Bytes(new
            {
                mode = Mode, inputHash = InputHash,
                compileHash = Convert.ToHexStringLower(hash.GetHashAndReset()),
                schemaOwnership = off ? "generator" : "physical"
            });
            if (File.Exists(StampPath) && File.ReadAllBytes(StampPath).AsSpan().SequenceEqual(content)) return true;
            string temporary = StampPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, content);
                File.Move(temporary, StampPath, overwrite: true);
            }
            finally { File.Delete(temporary); }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.LogError(null, "ORMPC018", null, StampPath, 0, 0, 0, 0, "Cannot update the compilation state stamp.");
            return false;
        }
    }
}
