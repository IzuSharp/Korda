using System.Collections.Immutable;

namespace Korda.Orm.Precompile.Protocol;

internal enum CompilerOutcome { Completed, Rejected, Cancelled, Failed }
internal enum ProtocolSeverity { Info, Warning, Error }

internal sealed record SourceRange(string LogicalPath, int Start, int Length, int StartLine,
    int StartColumn, int EndLine, int EndColumn);
internal sealed record CompilerDiagnostic(string Code, ProtocolSeverity Severity, string Message,
    SourceRange? Source, string? OperationId, string? SiteId);
internal sealed record GeneratedFile(string OwnedRelativePath, string Kind, string? OriginalLogicalPath,
    string Sha256);
internal sealed record CompileReplacement(string OriginalLogicalPath, string ReplacementRelativePath,
    ImmutableDictionary<string, string> ItemMetadata);
internal sealed record SourceCoverage(string LogicalPath, string SourceChecksum, string CoverageHash);

internal sealed record AnalyzedSchema(string DefiningAssemblyIdentity, string ReferenceHash,
    string SchemaId, string CanonicalHash, string MemberMapHash, string? AdditionalFileIdentity);
internal sealed record CandidateEvidence(string ProfileIdentity, string Provenance, string? RejectionReason);
internal sealed record TemplateEvidence(int VariantIndex, string ProfileIdentity, string TemplateId);
internal sealed record ReplayEvidence(string MethodIdentity, ImmutableArray<string> RecipeIds,
    string EvaluationProof, string ResultMappingId)
{
    public ImmutableArray<string> RecipeIds { get; } = ImmutableArray.Create(RecipeIds.AsSpan());
}
internal sealed record SiteEvidence(string SiteId, SourceRange Source, string Classification,
    ImmutableArray<string> BindingIds, ImmutableArray<CandidateEvidence> Candidates,
    ImmutableArray<TemplateEvidence> Templates, ReplayEvidence? Replay, ImmutableArray<string> MissReasons,
    ImmutableArray<CompilerDiagnostic> Diagnostics)
{
    public ImmutableArray<string> BindingIds { get; } = ImmutableArray.Create(BindingIds.AsSpan());
    public ImmutableArray<CandidateEvidence> Candidates { get; } = ImmutableArray.Create(Candidates.AsSpan());
    public ImmutableArray<TemplateEvidence> Templates { get; } = ImmutableArray.Create(Templates.AsSpan());
    public ImmutableArray<string> MissReasons { get; } = ImmutableArray.Create(MissReasons.AsSpan());
    public ImmutableArray<CompilerDiagnostic> Diagnostics { get; } = ImmutableArray.Create(Diagnostics.AsSpan());
}

internal sealed record CompilerResult(int SchemaVersion, string ContractVersion, CompilerOutcome Outcome,
    string InvocationId, string InputHash, ImmutableArray<GeneratedFile> GeneratedFiles,
    ImmutableArray<CompileReplacement> Replacements, ImmutableArray<SourceCoverage> SourceCoverage,
    ImmutableArray<SiteEvidence> Sites, ImmutableArray<CompilerDiagnostic> Diagnostics,
    ImmutableArray<AnalyzedSchema> AnalyzedSchemas, ImmutableArray<VersionedTool> Tools,
    ImmutableArray<string> ObsoleteOwnedFiles)
{
    public ImmutableArray<GeneratedFile> GeneratedFiles { get; } = ImmutableArray.Create(GeneratedFiles.AsSpan());
    public ImmutableArray<CompileReplacement> Replacements { get; } = ImmutableArray.Create(Replacements.AsSpan());
    public ImmutableArray<SourceCoverage> SourceCoverage { get; } = ImmutableArray.Create(SourceCoverage.AsSpan());
    public ImmutableArray<SiteEvidence> Sites { get; } = ImmutableArray.Create(Sites.AsSpan());
    public ImmutableArray<CompilerDiagnostic> Diagnostics { get; } = ImmutableArray.Create(Diagnostics.AsSpan());
    public ImmutableArray<AnalyzedSchema> AnalyzedSchemas { get; } = ImmutableArray.Create(AnalyzedSchemas.AsSpan());
    public ImmutableArray<VersionedTool> Tools { get; } = ImmutableArray.Create(Tools.AsSpan());
    public ImmutableArray<string> ObsoleteOwnedFiles { get; } = ImmutableArray.Create(ObsoleteOwnedFiles.AsSpan());
}
