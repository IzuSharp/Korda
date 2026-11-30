using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Korda.Orm.Precompile.Build;

/// <summary>Stages physical schema ownership before the SDK snapshots analyzer configuration.</summary>
public sealed class PrepareSchemaInputs : Microsoft.Build.Utilities.Task
{
    /// <summary>Absolute intermediate root that owns the private generated editor configuration.</summary>
    [Required] public string IntermediateRoot { get; set; } = "";
    /// <summary>The SDK's original AdditionalFiles with their metadata.</summary>
    public ITaskItem[] AdditionalFiles { get; set; } = [];
    /// <summary>Schema owners with original generation options and byte fingerprints.</summary>
    [Output] public ITaskItem[] Originals { get; private set; } = [];
    /// <summary>Final AdditionalFiles in original order for the normal compiler.</summary>
    [Output] public ITaskItem[] Staged { get; private set; } = [];

    /// <inheritdoc/>
    public override bool Execute()
    {
        var config = Path.Combine(IntermediateRoot, "KordaOrm", "Korda.Orm.Precompile.GeneratedMSBuildEditorConfig.editorconfig");
        if (new DirectoryInfo(Path.GetDirectoryName(config)!).LinkTarget != null || new FileInfo(config).LinkTarget != null)
        {
            Log.LogError(null, "ORMPC018", null, config, 0, 0, 0, 0, "Unexpected link in the private editor configuration path.");
            return false;
        }
        var originals = new List<ITaskItem>();
        var staged = new List<ITaskItem>();
        foreach (var item in AdditionalFiles)
        {
            string path = item.GetMetadata("FullPath");
            if (!path.EndsWith(".korda-schema.json", StringComparison.OrdinalIgnoreCase) ||
                item.GetMetadata("KordaOrmGeneration").Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                staged.Add(item);
                continue;
            }
            try
            {
                var bytes = File.ReadAllBytes(path);
                using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
                var ns = json.RootElement.GetProperty("generation").GetProperty("namespace").GetString();
                if (string.IsNullOrWhiteSpace(ns)) throw new JsonException();
                var original = new TaskItem(item);
                original.SetMetadata("KordaOrmSchemaId", "korda-schema-v1:" + ns);
                original.SetMetadata("KordaOrmSchemaFingerprint", Convert.ToHexStringLower(SHA256.HashData(bytes)));
                originals.Add(original);
                var physical = new TaskItem(item);
                physical.SetMetadata("KordaOrmGeneration", "None");
                staged.Add(physical);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                Log.LogError(null, "ORMPC007", null, path, 0, 0, 0, 0, "Cannot capture the declared schema identity.");
                return false;
            }
        }
        Originals = [.. originals];
        Staged = [.. staged];
        return true;
    }
}
