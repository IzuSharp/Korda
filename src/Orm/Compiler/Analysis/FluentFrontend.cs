using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record FrontendSite(QuerySite Site, CompiledSitePlan? Plan, CompilerDiagnostic? Diagnostic);

internal static class FluentFrontend
{
    internal static ImmutableArray<FrontendSite> Analyze(CSharpCompilation compilation, SyntaxTree tree,
        string logicalPath, string sourceChecksum, SqlPrecompilePolicy policy, ImmutableArray<ProfileCandidate> profiles,
        IEnumerable<MethodBinding> bindings, Func<IMethodSymbol, MethodBinding, bool> signatureMatches, CancellationToken token,
        ImmutableArray<string>? defaultProfiles = null, ImmutableArray<Diagnostic> missingInputs = default)
    {
        var model = compilation.GetSemanticModel(tree);
        var matcher = new KnownMethodMatcher(bindings, signatureMatches);
        var result = ImmutableArray.CreateBuilder<FrontendSite>();
        foreach (var terminal in QueryLocator.Find(model, token))
        {
            var id = KnownMethodMatcher.Definition(terminal.TargetMethod).GetDocumentationCommentId()!;
            string key = FormattableString.Invariant($"{logicalPath}\0{sourceChecksum}\0{terminal.Syntax.SpanStart}\0{terminal.Syntax.Span.Length}\0{id}");
            var site = new QuerySite(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))),
                logicalPath, sourceChecksum, terminal.Syntax.Span, id, terminal.Type!, policy, terminal);
            var scope = SitePolicy.Resolve(model, terminal.Syntax, policy, profiles, token, defaultProfiles);
            site = site with { Policy = scope.Policy };
            // The normal compiler runs third-party generators. Only defer name-binding errors
            // already present on an exactly identified terminal, never analyze its missing input.
            if (missingInputs.IsDefault)
                missingInputs = MissingSymbols(model, token);
            ImmutableArray<Diagnostic> unavailable = [.. missingInputs.Where(d => terminal.Syntax.Span.Contains(d.Location.SourceSpan))];
            if (scope.Error is { } error)
                result.Add(Reject(site, terminal, "ORMPC006", error));
            else if (scope.Policy == SqlPrecompilePolicy.Off)
                result.Add(new(site, null, null));
            else if (!unavailable.IsEmpty)
            {
                var missing = unavailable[0];
                result.Add(Reject(site, terminal, "ORMPC016", missing.GetMessage(), missing.Location.SourceSpan));
            }
            else
                result.Add(AnalyzeSite(model, terminal, site, scope.Profiles, matcher, token));
        }
        // Candidates are visited in syntax pre-order. A nested terminal inside a value
        // can itself be a legal query. Independent rewrites must not both own its text.
        var enclosing = new Stack<int>();
        for (int index = 0; index < result.Count; index++)
        {
            var span = result[index].Site.SourceSpan;
            while (enclosing.TryPeek(out var previous) && !result[previous].Site.SourceSpan.Contains(span))
                enclosing.Pop();
            if (enclosing.TryPeek(out var parent))
            {
                RetainOriginal(parent);
                RetainOriginal(index);
            }
            enclosing.Push(index);
        }
        return result.ToImmutable();

        void RetainOriginal(int index)
        {
            var candidate = result[index];
            if (candidate.Plan is not null)
                result[index] = Reject(candidate.Site, candidate.Site.Root, "ORMPC020",
                    "Nested terminal spans need one verified source replacement.");
        }
    }

    internal static ImmutableArray<Diagnostic> MissingSymbols(SemanticModel model, CancellationToken token) =>
        [.. model.GetDiagnostics(cancellationToken: token).Where(d => d.Severity == DiagnosticSeverity.Error &&
            d.Id is "CS0103" or "CS0246" or "CS0234" or "CS0117" or "CS1061")];

    private static FrontendSite AnalyzeSite(SemanticModel model, IInvocationOperation terminal, QuerySite site,
        ImmutableArray<ProfileCandidate> profiles, KnownMethodMatcher matcher, CancellationToken token)
    {
        var (endpoint, error) = matcher.Match(terminal.TargetMethod);
        if (error is not null) return Reject(site, terminal, error, "The terminal needs one exact catalogue binding.");
        if (endpoint!.OperationId is not ("execution.first" or "execution.first-or-default" or
            "execution.single" or "execution.single-or-default"))
            return Reject(site, terminal, "ORMPC012", "The terminal has no frozen execution recipe.");

        var query = terminal.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value ?? terminal.Instance;
        if (query is not IInvocationOperation select)
            return Reject(site, query ?? terminal, "ORMPC003", "A query origin and single-use region could not be proved.");
        var (projection, projectionError) = matcher.Match(select.TargetMethod);
        if (projectionError == "ORMPC002" && IsApplicationOperation(model, select))
            return Reject(site, select, "ORMPC003", "An application call owns the query construction.");
        if (projectionError is not null)
            return Reject(site, select, projectionError, "The query constructor needs one exact catalogue binding.");
        if (projection!.OperationId != "select.projection" || select.Arguments.Length != 1 ||
            select.Arguments[0].Value is not IInvocationOperation atom)
            return Reject(site, select, "ORMPC012", "This projection has no proved scalar lowering.");

        var (field, fieldError) = matcher.Match(atom.TargetMethod);
        if (fieldError == "ORMPC002" && IsApplicationOperation(model, atom))
            return Reject(site, atom, "ORMPC003", "An application call owns the projection expression.");
        if (fieldError is not null)
            return Reject(site, atom, fieldError, "The field needs one exact catalogue binding.");
        bool isCapture = field!.OperationId == "atom.a02.value";
        if (isCapture && !KnownInt32Descriptor(model, atom))
            return Reject(site, atom, "ORMPC012", "The value descriptor and its capture policy must be proved.");
        if ((!isCapture && (field.OperationId != "atom.a02.one" || atom.Arguments.Length != 0)) ||
            terminal.Type?.SpecialType != SpecialType.System_Int32 ||
            terminal.Arguments.Length != 2 || terminal.Arguments.Any(a => a.Parameter?.RefKind != RefKind.None))
            return Reject(site, atom, "ORMPC012", "This expression has no proved scalar capture recipe.");
        if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
            return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
        if (profiles.IsEmpty)
            return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
        if (field.ReplayRecipeId is null || projection.ReplayRecipeId is null)
            return Reject(site, terminal, "ORMPC012", "The catalogue is missing a frozen replay recipe.");

        return new(site, TemplateCompiler.CompileScalar(model, site, terminal, endpoint, atom, field, isCapture,
            [field.ReplayRecipeId, projection.ReplayRecipeId], profiles, token), null);
    }

    private static bool IsApplicationOperation(SemanticModel model, IInvocationOperation operation) =>
        SymbolEqualityComparer.Default.Equals(operation.TargetMethod.ContainingAssembly, model.Compilation.Assembly) ||
        operation.TargetMethod.ContainingAssembly.Name is not ("Korda.Orm.Language" or "Korda.Orm.AdvancedTypes" or
            "Korda.Orm.Types" or "Korda.Orm.Nested" or "Korda.Orm.Rendering" or "Korda.Orm.Contracts");

    private static bool KnownInt32Descriptor(SemanticModel model, IInvocationOperation field)
    {
        var argument = field.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 1);
        var known = model.Compilation.SourceModule.ReferencedAssemblySymbols
            .FirstOrDefault(a => a.Name == "Korda.Orm.Types")?.GetTypeByMetadataName("Korda.Orm.SqlTypes");
        return field.TargetMethod.TypeArguments is [{ SpecialType: SpecialType.System_Int32 }] &&
            argument?.Value is IPropertyReferenceOperation { Instance: null } property &&
            property.Property.Name == "Int32" && SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, known);
    }

    private static FrontendSite Reject(QuerySite site, IOperation origin, string code, string reason,
        Microsoft.CodeAnalysis.Text.TextSpan? diagnosticSpan = null)
    {
        var span = diagnosticSpan ?? origin.Syntax.Span;
        var position = origin.Syntax.SyntaxTree.GetLineSpan(span).Span;
        var range = new SourceRange(site.SourceLogicalPath, span.Start, span.Length,
            position.Start.Line + 1, position.Start.Character + 1, position.End.Line + 1, position.End.Character + 1);
        var severity = site.Policy == SqlPrecompilePolicy.Require || code is "ORMPC026" or "ORMPC006"
            ? ProtocolSeverity.Error : ProtocolSeverity.Info;
        string? id = origin is IInvocationOperation call ?
            KnownMethodMatcher.Definition(call.TargetMethod).GetDocumentationCommentId() : null;
        return new(site, null, new(code, severity, reason, range, id, site.SiteId));
    }
}
