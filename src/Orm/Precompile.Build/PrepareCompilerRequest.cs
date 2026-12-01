using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Korda.Orm.Precompile.Protocol;
using Microsoft.Build.Framework;

namespace Korda.Orm.Precompile.Build;

/// <summary>Captures the original SDK compilation and its verified tool and implementation inputs.</summary>
public sealed class PrepareCompilerRequest : Microsoft.Build.Utilities.Task
{
    /// <summary>Project file with evaluated SDK, C# and output properties.</summary>
    [Required] public ITaskItem Project { get; set; } = null!;
    /// <summary>Final Csc source sequence before applying precompiler replacements.</summary>
    public ITaskItem[] Sources { get; set; } = [];
    /// <summary>Resolved reference assemblies for the final Csc.</summary>
    public ITaskItem[] References { get; set; } = [];
    /// <summary>Resolved runtime implementation candidates.</summary>
    public ITaskItem[] RuntimeFiles { get; set; } = [];
    /// <summary>Final analyzer configuration files.</summary>
    public ITaskItem[] AnalyzerConfigs { get; set; } = [];
    /// <summary>Additional files as staged for Csc.</summary>
    public ITaskItem[] AdditionalFiles { get; set; } = [];
    /// <summary>Private catalogue files explicitly contributed by the provider package.</summary>
    public ITaskItem[] ProviderCatalogs { get; set; } = [];
    /// <summary>Original owned schema inputs captured before editorconfig generation.</summary>
    public ITaskItem[] OriginalSchemas { get; set; } = [];
    /// <summary>SDK source roots with computed document maps.</summary>
    public ITaskItem[] SourceRoots { get; set; } = [];
    /// <summary>Owned files from earlier verified outputs.</summary>
    public ITaskItem[] PreviousOwnedFiles { get; set; } = [];
    /// <summary>Path to the request created for this invocation.</summary>
    [Output] public string RequestPath { get; private set; } = "";
    /// <summary>Expected path to this invocation's compiler response.</summary>
    [Output] public string ResultPath { get; private set; } = "";
    /// <summary>SHA-256 of this request's ordered build inputs.</summary>
    [Output] public string InputHash { get; private set; } = "";

    /// <inheritdoc/>
    public override bool Execute()
    {
        try
        {
            Capture();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or
            FormatException or InvalidDataException or BadImageFormatException or ProtocolException or NotSupportedException or JsonException)
        {
            var code = e is ProtocolException pe ? pe.Code :
                e.Message.StartsWith("ORMPC001", StringComparison.Ordinal) ? "ORMPC001" : "ORMPC018";
            Log.LogError(null, code, null, null, 0, 0, 0, 0, "{0}", e.Message);
            return false;
        }
    }

    internal static ImmutableArray<string> Split(string values) =>
        [.. values.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private void Capture()
    {
        string Get(string key) => Project.GetMetadata(key);
        bool Flag(string key) => Get(key).Equals("true", StringComparison.OrdinalIgnoreCase);
        string? Optional(string key) => Get(key) is { Length: > 0 } value ? value : null;
        int Budget(string property) => int.TryParse(Get(property), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value : throw new ProtocolException("ORMPC006", $"Invalid compiler budget {property}.");
        int maxVariants = Budget("MaxVariants"), maxSqlBytes = Budget("MaxSqlBytes");
        CompilerProtocol.ValidatePolicy(Get("Mode"), maxVariants, maxSqlBytes);
        var projectFile = Project.GetMetadata("FullPath");
        var directory = Path.GetDirectoryName(projectFile)!;
        var mapping = RequestFiles.ParseMap(Get("PathMap"));
        var files = new RequestFiles(directory, mapping);
        var host = files.PathOf(Get("CompilerPath"));
        var hostDirectory = Path.GetDirectoryName(host)!;
        string root = Path.TrimEndingDirectorySeparator(files.PathOf(Get("OwnedRoot")));
        string invocation = Get("InvocationId");
        if (!Guid.TryParseExact(invocation, "N", out _)) throw new InvalidDataException("Invalid invocation identity.");
        string output = Path.Combine(root, "KordaOrm", "requests", invocation);
        string requestPath = Path.Combine(output, "request.json"), resultPath = Path.Combine(output, "result.json");
        var (references, implementations) = RequestReferences.Capture(files, hostDirectory, References, RuntimeFiles);
        string encoding = "utf-8";
        if (Optional("CodePage") is { } page)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            encoding = Encoding.GetEncoding(int.Parse(page, System.Globalization.CultureInfo.InvariantCulture)).WebName;
        }
        var sourceInputs = Sources.Select(item => new SourceInput(files.Item(item), encoding, RequestFiles.Metadata(item))).ToImmutableArray();
        if (sourceInputs.GroupBy(s => s.File.LogicalPath, StringComparer.Ordinal).Any(g => g.Count() > 1))
            throw new InvalidDataException("Duplicate logical source path.");
        var additional = ProviderCatalogInputs.Capture(files, AdditionalFiles, ProviderCatalogs);
        var schemas = OriginalSchemas.Select(item =>
        {
            var metadata = RequestFiles.Metadata(item);
            string id = item.GetMetadata("KordaOrmSchemaId"), hash = item.GetMetadata("KordaOrmSchemaFingerprint");
            if (id.Length == 0 || hash.Length != 64) throw new InvalidDataException("Missing staged schema identity.");
            metadata = metadata.Remove("KordaOrmSchemaId").Remove("KordaOrmSchemaFingerprint");
            var staged = Flag("DesignTimeBuild") ? metadata : metadata.SetItem("KordaOrmGeneration", "None");
            return new SchemaInput(id, hash, new(files.Item(item), metadata), staged);
        }).ToImmutableArray();

        var profilePath = files.PathOf(Optional("ProfilesFile") ?? "korda-orm.profiles.json");
        bool exists = File.Exists(profilePath);
        var versions = files.Tool(host);
        var sdkDir = files.PathOf(Get("SdkDirectory"));
        var csc = Optional("CscPath") ?? Path.Combine(sdkDir, "Roslyn", "bincore", "csc.dll");
        var tool = new ToolInput(files.Tool(Path.Combine(sdkDir, "MSBuild.dll"), ".NET SDK", Get("SdkVersion")),
            files.Tool(csc), versions, files.Tool(typeof(PrepareCompilerRequest).Assembly.Location), versions,
            files.Tool(Path.Combine(hostDirectory, "Korda.Orm.Language.dll")), files.Tool(Path.Combine(hostDirectory, "Korda.Orm.Rendering.dll")),
            [.. RequestReferences.Pure.Select(name => files.Tool(Path.Combine(hostDirectory, name + ".dll"))),
             files.Tool(Path.Combine(hostDirectory, "Microsoft.CodeAnalysis.dll")), files.Tool(Path.Combine(hostDirectory, "Microsoft.CodeAnalysis.CSharp.dll"))]);
        var diagnostics = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        diagnostics["WarningLevel"] = Optional("WarningLevel") ?? "4";
        diagnostics["GeneralDiagnosticOption"] = Flag("TreatWarningsAsErrors") ? "Error" : "Default";
        foreach (var (option, action) in new[] { ("WarningsAsErrors", "Error"), ("WarningsNotAsErrors", "Warn"), ("NoWarn", "Suppress") })
            foreach (var warning in Split(Get(option).Replace(' ', ';')))
            {
                string name = int.TryParse(warning, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    ? "CS" + number.ToString("D4", CultureInfo.InvariantCulture) : warning;
                diagnostics[name] = action;
            }

        using var catalog = JsonDocument.Parse(File.ReadAllBytes(files.PathOf(Get("CatalogPath"))),
            new JsonDocumentOptions { AllowDuplicateProperties = false });
        if (!catalog.RootElement.TryGetProperty("SourceCatalogHash", out var hash) || hash.ValueKind != JsonValueKind.String ||
            hash.GetString() is not { Length: 64 } sourceHash || sourceHash.Any(c => !char.IsAsciiHexDigitLower(c)))
            throw new InvalidDataException("ORMPC001: Invalid private catalogue manifest.");
        var request = new CompilerRequest(1, "0.4.0", "0.3.0", sourceHash,
            new(files.LogicalPath(projectFile), directory, Get("Configuration"), Get("TargetFramework"), Optional("RuntimeIdentifier"),
                Get("OutputType"), Get("AssemblyName"), Flag("DesignTimeBuild")), tool, Get("Mode"),
            maxVariants, maxSqlBytes,
            new(Get("LangVersion"), Split(Get("DefineConstants")), Optional("Nullable") ?? "Disable",
                Flag("AllowUnsafeBlocks"), Flag("CheckForOverflowUnderflow"), Flag("Optimize") ? "Release" : "Debug",
                Optional("RootNamespace"), [], mapping, Optional("SourceLink") is { } link ? files.File(link) : null,
                [.. SourceRoots.Where(i => i.GetMetadata("MappedPath").Length > 0)
                    .Select(i => new PathMapping(i.GetMetadata("FullPath"), i.GetMetadata("MappedPath")))], diagnostics.ToImmutable())
                { DebugChecksumAlgorithm = Optional("ChecksumAlgorithm")?.ToLowerInvariant() },
            sourceInputs, references, implementations, new([.. AnalyzerConfigs.Select(files.Item)], additional, schemas),
            [], new(profilePath, files.LogicalPath(profilePath), Optional("ProfilesFile") is not null, exists,
                exists ? files.File(profilePath).Sha256 : null),
            new(root, invocation, resultPath, "", [.. PreviousOwnedFiles.Select(i => new GeneratedFile(i.ItemSpec,
                i.GetMetadata("Kind"), i.GetMetadata("OriginalLogicalPath") is { Length: > 0 } path ? path : null, i.GetMetadata("Sha256")))]));
        string hashValue = CompilerProtocol.Fingerprint(request);
        request = request with { Output = request.Output with { InputHash = hashValue } };
        ProtocolPaths.Validate(request, requestPath, resultPath);
        if (Directory.Exists(output)) throw new InvalidDataException("Invocation directory already exists.");
        Directory.CreateDirectory(output);
        CompilerProtocol.WriteRequest(requestPath, request);
        RequestPath = requestPath;
        ResultPath = resultPath;
        InputHash = hashValue;
    }
}
