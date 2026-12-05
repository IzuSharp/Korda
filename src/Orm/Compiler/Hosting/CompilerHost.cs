using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Inputs;
using Korda.Orm.Compiler.IO;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Hosting;

internal static class CompilerHost
{
    internal static CompilerResult Empty(CompilerRequest request, CompilerOutcome outcome,
        ImmutableArray<CompilerDiagnostic> diagnostics = default, ImmutableArray<SiteEvidence> sites = default,
        ImmutableArray<SourceCoverage> coverage = default, ImmutableArray<AnalyzedSchema> schemas = default) =>
        new(1, request.ContractVersion, outcome, request.Output.InvocationId, request.Output.InputHash, [], [], coverage, sites,
            diagnostics, schemas, [request.Tool.Sdk, request.Tool.Compiler, request.Tool.Host, request.Tool.BuildTask,
                request.Tool.SourceEmitter, request.Tool.Semantics, request.Tool.Renderer, .. request.Tool.Adapters], []);

    internal static CompilerResult Run(CompilerRequest request, CancellationToken token)
    {
        ProtocolInputs.Verify(request);
        token.ThrowIfCancellationRequested();
        SemanticAssemblyVerifier.Verify(request.References, request.Implementations);
        string directory = Path.Combine(AppContext.BaseDirectory, "catalog");
        var catalog = CatalogLoader.Load(directory);
        if (request.CatalogHash != ExpansionCatalog.Hash)
            throw new ProtocolException("ORMPC001", "The request names a different compiler catalogue.");
        var declared = ProfilesConfigurationReader.Read(request.ProfilesFile);
        var installed = ProviderProfileCatalogReader.Read(directory, request);
        var requested = request.Profiles.Select(ProfilesConfigurationReader.Bind).ToImmutableArray();
        if (requested.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != requested.Length ||
            declared != null && requested.Any(p => !declared.Profiles.Any(f => f.Name == p.Name && f.Profile == p.Profile)))
            throw new ProtocolException("ORMPC006", "Conflicting explicit profile declarations.");
        if (GenerationDirectory.Reuse(request, token) is { } cached) return cached;
        var original = CompilationInputLoader.Load(request.Project, request.CSharp, request.Sources, request.References, token);
        var schema = SchemaStage.Prepare(original, request.Generators.Schemas, token);
        if (!schema.Diagnostics.IsEmpty)
            return Empty(request, CompilerOutcome.Rejected, diagnostics: [.. schema.Diagnostics.Select(d => new CompilerDiagnostic(d.Id, ProtocolSeverity.Error,
                    d.GetMessage(), Range(d.Location.SourceSpan, d.Location.GetLineSpan().Span, d.Location.GetLineSpan().Path), null, null))]);

        var orderedSources = request.Sources.Zip(original.SyntaxTrees)
            .OrderBy(pair => pair.First.File.LogicalPath, StringComparer.Ordinal)
            .ThenBy(pair => pair.First.File.FullPath, StringComparer.Ordinal).ToArray();
        ImmutableArray<CompiledSchemaModel> schemas;
        try { schemas = CompiledSchemaReader.Read(schema.Compilation, request.References, request.Generators.Schemas, token); }
        catch (InvalidDataException error) when (error.Message.StartsWith("ORMPC007:", StringComparison.Ordinal))
        {
            var failure = SchemaDiagnosticSource.Describe(error, schema.Compilation,
                orderedSources.Select(pair => (pair.First.File.LogicalPath, pair.Second)), token);
            return Empty(request, CompilerOutcome.Rejected, diagnostics: [failure]);
        }
        var missingInputs = orderedSources.ToDictionary(pair => pair.Second, pair =>
            FluentFrontend.MissingSymbols(schema.Compilation.GetSemanticModel(pair.Second), token));
        foreach (var (source, tree) in orderedSources)
        {
            var failure = SchemaDiagnosticSource.UnknownMember(schema.Compilation.GetSemanticModel(tree),
                source.File.LogicalPath, missingInputs[tree], schemas, token);
            if (failure is not null) return Empty(request, CompilerOutcome.Rejected, diagnostics: [failure]);
        }
        var profiles = declared?.Profiles ?? (!requested.IsEmpty ? requested :
            schemas.IsEmpty ? installed : ProfileResolver.FromSchemas(schemas));
        var sites = ImmutableArray.CreateBuilder<SiteEvidence>();
        var coverage = ImmutableArray.CreateBuilder<SourceCoverage>();
        List<SiteReplacement> replacements = [];
        var deferredInputs = new List<Diagnostic>();
        var policy = Enum.Parse<SqlPrecompilePolicy>(request.Mode);
        var matcher = new KnownMethodMatcher(catalog.Bindings, catalog.Matches);
        // Keep Csc's compilation order intact. Only the reporting/analysis traversal is canonical.
        foreach (var (source, tree) in orderedSources)
        {
            token.ThrowIfCancellationRequested();
            var missing = missingInputs[tree];
            deferredInputs.AddRange(missing);
            var found = FluentFrontend.Analyze(schema.Compilation, tree, source.File.LogicalPath, source.File.Sha256,
                policy, profiles, catalog.Bindings, catalog.Matches, token, declared?.DefaultProfiles, missing, schemas, request.MaxVariants, request.MaxSqlBytes);
            var evidence = new List<SiteEvidence>();
            foreach (var candidate in found)
            {
                var site = candidate.Site;
                var location = tree.GetLineSpan(site.SourceSpan).Span;
                var span = Range(site.SourceSpan, location, source.File.LogicalPath);
                var diagnostic = candidate.Diagnostic;
                var plan = candidate.Plan;
                if (plan != null)
                {
                    long sqlBytes = plan.Variants.SelectMany(v => v.Templates.Values).Sum(t => (long)Encoding.UTF8.GetByteCount(t.Sql));
                    string? reason = null;
                    string missCode = "ORMPC012";
                    if (plan.Variants.Length > request.MaxVariants)
                    {
                        missCode = "ORMPC010";
                        reason = $"The site requires {plan.Variants.Length} variants, exceeding KordaOrmMaxVariants={request.MaxVariants}.";
                    }
                    else if (sqlBytes > request.MaxSqlBytes)
                    {
                        missCode = "ORMPC010";
                        reason = $"The site's candidate SQL templates require {sqlBytes} UTF-8 bytes, exceeding KordaOrmMaxSqlBytes={request.MaxSqlBytes}.";
                    }
                    else if (CompiledSiteEmitter.TryEmit(schema.Compilation, plan, out var replacement, out reason))
                        replacements.Add(replacement);
                    if (reason is not null)
                    {
                        diagnostic = new(missCode, site.Policy == SqlPrecompilePolicy.Require ? ProtocolSeverity.Error : ProtocolSeverity.Info,
                            reason, span, site.TerminalSymbolId, site.SiteId);
                        plan = null;
                    }
                }
                string classification = plan is not null ? "Compiled" : site.Policy == SqlPrecompilePolicy.Off ? "RuntimeExplicit" :
                    diagnostic?.Code switch
                    {
                        "ORMPC002" => "RuntimeMissingBinding",
                        "ORMPC003" => "RuntimeDynamic",
                        "ORMPC027" => "RuntimeProfileUnknown",
                        _ => "RuntimeOptimizationMiss"
                    };
                var profileEvidence = (candidate.Plan?.ProfileCandidates ?? []).Select(p => new CandidateEvidence(Identity(p.Profile), p.Provenance, null))
                    .Concat(candidate.RejectedProfiles.Select(r => new CandidateEvidence(Identity(r.Candidate.Profile), r.Candidate.Provenance, r.Reason)));
                var templateEvidence = plan?.Variants.SelectMany(v => v.Templates.OrderBy(p => p.Key, StringComparer.Ordinal)
                    .Select(pair => new TemplateEvidence(v.VariantIndex, Identity(pair.Value.Profile), pair.Value.TemplateId.Value)));
                var replay = plan?.CaptureReplayPlan;
                var sourceOperations = site.Root.DescendantsAndSelf();
                if (plan?.FixedCte is { } prefix)
                    sourceOperations = new[] { prefix.Definition, prefix.Reference }.SelectMany(s => schema.Compilation.GetSemanticModel(s.SyntaxTree).GetOperation(s)!.DescendantsAndSelf()).Concat(sourceOperations);
                if (plan?.FiniteQuery is { } finite) sourceOperations = finite.Region.Definitions.SelectMany(d => d.DescendantsAndSelf()).Concat(sourceOperations);
                else if (site.QueryLocal is { } local) sourceOperations = local.DiscardedDefinitions.Append(local.Initializer).SelectMany(d => d.DescendantsAndSelf()).Concat(sourceOperations);
                IEnumerable<ILocalReferenceOperation> tableReads = plan?.StructuralQuery?.TableReads ?? [];
                if (plan?.StructuralInputQuery?.RetainedValuesTable is { } capturedTable)
                    tableReads = tableReads.Append(capturedTable);
                var retainedRelations = tableReads.DistinctBy(read => read.Local, SymbolEqualityComparer.Default)
                    .Select(read => NameInspectionLiteral.UnchangedLocalInitializer(read)).OfType<IInvocationOperation>()
                    .Where(call => matcher.Match(call.TargetMethod).Binding?.OperationId is "relation.values" or "join.divide-by" or "relation.with-ordinality");
                sourceOperations = retainedRelations.SelectMany(call => call.DescendantsAndSelf()).Concat(sourceOperations);
                var receiverOperations = candidate.Plan?.StructuralQuery?.ReceiverOperations ?? candidate.Plan?.StructuralInputQuery?.ReceiverOperations ??
                    candidate.Plan?.ClosedMutationCommand?.ReceiverOperations ?? candidate.Plan?.Ddl?.ReceiverOperations;
                var bindingIds = new List<string>();
                if (plan?.ScalarExpression is { } expression) bindingIds.AddRange(expression.SelectedMetadataOperations());
                foreach (var operation in sourceOperations)
                {
                    if (operation is IInvocationOperation or IPropertyReferenceOperation &&
                        receiverOperations?.TryGetValue(operation.Syntax.Span, out var selected) == true)
                    {
                        bindingIds.Add(selected);
                        if (operation is IInvocationOperation selectedCall && matcher.Match(selectedCall.TargetMethod).Binding is
                            { DocumentationId: JsonOutcomeBinding.ReturningId, OperationId: { } primary })
                            bindingIds.Add(primary);
                    }
                    else if (operation is IInvocationOperation call && candidate.Plan?.SchemaReturning is { } returning && call.Syntax == returning.Call.Syntax)
                    {
                        if (returning.Selected?.OperationId is { } id) bindingIds.Add(id);
                    }
                    else
                    {
                        var method = operation switch
                        {
                            IInvocationOperation invocation => invocation.TargetMethod,
                            IPropertyReferenceOperation property => property.Property.GetMethod,
                            IConversionOperation conversion => conversion.OperatorMethod,
                            _ => null
                        };
                        if (method is not null && matcher.Match(method).Binding is { OperationId: { } direct } binding)
                        {
                            bindingIds.Add(direct);
                            bindingIds.AddRange(binding.SourceAliases);
                        }
                    }
                }
                evidence.Add(new(site.SiteId, span, classification,
                    [.. bindingIds.Distinct(StringComparer.Ordinal)], [.. profileEvidence], [.. templateEvidence ?? []],
                    replay is null ? null : new(replay.MethodIdentity, replay.ReplayRecipeIds,
                        JsonSerializer.Serialize(replay.RetainedEvaluationSteps), replay.ResultMappingId),
                    diagnostic is null ? [] : [diagnostic.Code], diagnostic is null ? [] : [diagnostic]));
            }
            coverage.Add(new(source.File.LogicalPath, source.File.Sha256, GenerationDirectory.Digest(JsonSerializer.SerializeToUtf8Bytes(evidence))));
            sites.AddRange(evidence);
        }

        var result = Empty(request, CompilerOutcome.Completed, sites: sites.ToImmutable(), coverage: coverage.ToImmutable(),
            schemas: [.. schemas.Select(s => s.Evidence)]);
        if (sites.Any(site => site.Diagnostics.Any(d => d.Severity == ProtocolSeverity.Error)))
            return result with { Outcome = CompilerOutcome.Rejected };
        token.ThrowIfCancellationRequested();
        Microsoft.CodeAnalysis.CSharp.CSharpCompilation bound;
        SourceText DebugText(SyntaxTree tree)
        {
            // SHA-256 remains the tool's integrity hash; portable PDBs also support /checksumalgorithm:sha1.
            if (request.CSharp.DebugChecksumAlgorithm is null or "sha256") return tree.GetText(token);
            if (request.CSharp.DebugChecksumAlgorithm != "sha1") throw new ProtocolException("ORMPC006", "Invalid Csc checksum algorithm.");
            var input = request.Sources.Single(source => source.File.FullPath == tree.FilePath);
            using var stream = new MemoryStream(CompilationInputLoader.Read(input.File), writable: false);
            return SourceText.From(stream, Encoding.GetEncoding(input.Encoding), SourceHashAlgorithm.Sha1);
        }
        try { bound = RewriteVerifier.Apply(schema.Compilation, replacements, deferredInputs, DebugText); }
        catch (RebindException e)
        {
            var issue = e.Diagnostic;
            var location = issue.Location.GetMappedLineSpan();
            string message = issue.Id == e.Code ? issue.GetMessage() : issue.Id + ": " + issue.GetMessage();
            var path = location.Path;
            if (e.Code == "ORMPC023" && !location.HasMappedPath && issue.Location.SourceTree is { } tree)
                path = request.Sources.FirstOrDefault(source => source.File.FullPath == tree.FilePath)?.File.LogicalPath ?? path;
            return Empty(request, CompilerOutcome.Rejected, diagnostics:
                [new(e.Code, ProtocolSeverity.Error, message,
                    Range(issue.Location.SourceSpan, location.Span, path), null, null)]);
        }
        if (request.Project.DesignTimeBuild) return result;
        var outputs = schema.Sources.Select(s => new DocumentOutput(s.HintName, "Schema", null, GeneratedSourceBytes(s.Text))).ToList();
        outputs.AddRange(replacements.Select(r => new DocumentOutput(r.GeneratedPath, "Plan", null, GeneratedSourceBytes(r.GeneratedSource))));
        var changed = replacements.Select(r => r.Original.SyntaxTree.FilePath).ToHashSet(StringComparer.Ordinal);
        foreach (var source in request.Sources.Where(s => changed.Contains(s.File.FullPath)))
        {
            var tree = bound.SyntaxTrees.Single(t => t.FilePath == source.File.FullPath);
            var text = tree.GetText(token);
            var encoding = text.Encoding ?? Encoding.GetEncoding(source.Encoding);
            var preamble = encoding.GetPreamble();
            var originalBytes = CompilationInputLoader.Read(source.File);
            byte[] bytes;
            string rewritten = text.ToString();
            try
            {
                var strict = Encoding.GetEncoding(encoding.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                byte[] body = strict.GetBytes(rewritten);
                bytes = preamble.Length > 0 && originalBytes.AsSpan().StartsWith(preamble) ? [.. preamble, .. body] : body;
            }
            catch (EncoderFallbackException)
            {
                // An added caller constant or #line filename may be outside the original code page.
                // The explicit BOM lets Csc decode this intermediate copy without losing that text.
                bytes = GeneratedSourceBytes(rewritten);
            }
            var name = GenerationDirectory.Digest(Encoding.UTF8.GetBytes(source.File.LogicalPath)) + ".rewrite.cs";
            outputs.Add(new(name, "Replacement", source, bytes));
        }
        return GenerationDirectory.Publish(request, result, outputs, token);
    }

    // These files have no original encoding. Mark them explicitly so Csc does not use /codepage.
    private static byte[] GeneratedSourceBytes(string text) =>
        [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];

    private static SourceRange Range(Microsoft.CodeAnalysis.Text.TextSpan span, Microsoft.CodeAnalysis.Text.LinePositionSpan line, string path) =>
        new(path, span.Start, span.Length, line.Start.Line + 1, line.Start.Character + 1, line.End.Line + 1, line.End.Character + 1);

    private static string Identity(SqlProfile profile) => GenerationDirectory.Digest(JsonSerializer.SerializeToUtf8Bytes(new
    {
        family = profile.Family.ToString(), minimum = profile.MinimumVersion.ToString(), maximum = profile.MaximumExclusive.ToString(),
        placeholders = profile.Placeholders.ToString(), settings = profile.Settings.OrderBy(p => p.Key, StringComparer.Ordinal)
    }));
}
