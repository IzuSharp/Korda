using System.Collections.Immutable;

namespace Korda.Orm.Precompile.Protocol;

// Source-linked by the build task and compiler host. These records transport
// binding inputs without referencing either MSBuild or Roslyn.
internal sealed record CompilerRequest(
    int SchemaVersion, string ContractVersion, string RulesVersion, string CatalogHash,
    ProjectInput Project, ToolInput Tool, string Mode, int MaxVariants, int MaxSqlBytes,
    CSharpInput CSharp, ImmutableArray<SourceInput> Sources, ImmutableArray<ReferenceInput> References,
    ImmutableArray<ImplementationInput> Implementations, GeneratorInput Generators,
    ImmutableArray<ProfileInput> Profiles, ProfileFileInput ProfilesFile, OutputOwnership Output)
{
    public ImmutableArray<SourceInput> Sources { get; } = ImmutableArray.Create(Sources.AsSpan());
    public ImmutableArray<ReferenceInput> References { get; } = ImmutableArray.Create(References.AsSpan());
    public ImmutableArray<ImplementationInput> Implementations { get; } = ImmutableArray.Create(Implementations.AsSpan());
    public ImmutableArray<ProfileInput> Profiles { get; } = ImmutableArray.Create(Profiles.AsSpan());
}

internal sealed record ProjectInput(string LogicalIdentity, string Directory, string Configuration,
    string TargetFramework, string? RuntimeIdentifier, string OutputKind, string AssemblyName,
    bool DesignTimeBuild);

internal sealed record ContentFile(string FullPath, string LogicalPath, string Sha256);
internal sealed record VersionedTool(string Name, string Version, string Sha256);
internal sealed record ToolInput(VersionedTool Sdk, VersionedTool Compiler, VersionedTool Host,
    VersionedTool BuildTask, VersionedTool SourceEmitter, VersionedTool Semantics, VersionedTool Renderer,
    ImmutableArray<VersionedTool> Adapters)
{
    public ImmutableArray<VersionedTool> Adapters { get; } = ImmutableArray.Create(Adapters.AsSpan());
}

internal sealed record CSharpInput(string LanguageVersion, ImmutableArray<string> Defines,
    string Nullable, bool Unsafe, bool CheckOverflow, string Optimization, string? RootNamespace,
    ImmutableArray<string> GlobalUsings, ImmutableArray<PathMapping> PathMap, ContentFile? SourceLink,
    ImmutableArray<PathMapping> DocumentMap, ImmutableDictionary<string, string> DiagnosticOptions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? DebugChecksumAlgorithm { get; init; }
    public ImmutableArray<string> Defines { get; } = ImmutableArray.Create(Defines.AsSpan());
    public ImmutableArray<string> GlobalUsings { get; } = ImmutableArray.Create(GlobalUsings.AsSpan());
    public ImmutableArray<PathMapping> PathMap { get; } = ImmutableArray.Create(PathMap.AsSpan());
    public ImmutableArray<PathMapping> DocumentMap { get; } = ImmutableArray.Create(DocumentMap.AsSpan());
}

internal sealed record PathMapping(string From, string To);
internal sealed record SourceInput(ContentFile File, string Encoding, ImmutableDictionary<string, string> Metadata);

internal sealed record ReferenceInput(ContentFile File, string AssemblyIdentity, ImmutableArray<string> Aliases,
    bool EmbedInteropTypes, ContentFile? Implementation)
{
    public ImmutableArray<string> Aliases { get; } = ImmutableArray.Create(Aliases.AsSpan());
}
internal sealed record ImplementationInput(string AssemblyIdentity, string ContractVersion,
    ContentFile HostImplementation, ContentFile ApplicationImplementation);

internal sealed record GeneratorInput(ImmutableArray<ContentFile> AnalyzerConfigs,
    ImmutableArray<AdditionalFileInput> AdditionalFiles, ImmutableArray<SchemaInput> Schemas)
{
    public ImmutableArray<ContentFile> AnalyzerConfigs { get; } = ImmutableArray.Create(AnalyzerConfigs.AsSpan());
    public ImmutableArray<AdditionalFileInput> AdditionalFiles { get; } = ImmutableArray.Create(AdditionalFiles.AsSpan());
    public ImmutableArray<SchemaInput> Schemas { get; } = ImmutableArray.Create(Schemas.AsSpan());
}
internal sealed record AdditionalFileInput(ContentFile File, ImmutableDictionary<string, string> Metadata);
internal sealed record SchemaInput(string SchemaId, string Fingerprint, AdditionalFileInput Original,
    ImmutableDictionary<string, string> StagedMetadata);
internal sealed record ProfileFileInput(string FullPath, string LogicalPath, bool ExplicitlyConfigured,
    bool Exists, string? Sha256);
internal sealed record ProfileInput(string Name, string Family, string MinimumVersion,
    string MaximumExclusive, string Placeholders, ImmutableDictionary<string, string> Settings,
    string Provenance);

internal sealed record OutputOwnership(string IntermediateRoot, string InvocationId, string ResultManifestPath,
    string InputHash, ImmutableArray<GeneratedFile> PreviousOwnedFiles)
{
    public ImmutableArray<GeneratedFile> PreviousOwnedFiles { get; } = ImmutableArray.Create(PreviousOwnedFiles.AsSpan());
}
