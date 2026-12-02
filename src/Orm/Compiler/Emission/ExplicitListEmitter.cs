using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static class ExplicitListEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private const string Exec = Orm + "Execution.";

    internal static SiteReplacement Write(CSharpCompilation compilation, CompiledSitePlan plan, ExplicitScalarBinding binding, BoundMembership list)
    {
        if (plan.Site.Root.Syntax is not InvocationExpressionSyntax original || !compilation.ContainsSyntaxTree(original.SyntaxTree) ||
            original.ContainsDirectives || plan.Site.Policy == SqlPrecompilePolicy.Off || plan.Site.SourceSpan != original.Span ||
            plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiHexDigitLower(c)) ||
            plan.CaptureReplayPlan?.MethodIdentity != plan.Site.TerminalSymbolId || plan.ProfileCandidates.IsEmpty ||
            !Convert.ToHexStringLower(original.SyntaxTree.GetText().GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.Ordinal) ||
            plan.Variants is not [var variant] || plan.BindingBoundaries is not [{ OwnershipProof: OwnershipProof.SingleUseRegion } boundary] ||
            boundary.RegionSpan != original.Span || boundary.Kind != (binding.Combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind) || plan.ExplicitInputs.Length != list.Count + 1 ||
            plan.ExplicitInputs[0] is not { SourceKind: ExplicitInputKind.ListShape, LogicalSlot: 0 } || !plan.Captures.IsEmpty)
            throw RewriteVerifier.Invalid("The explicit membership binding changed before emission.");
        string row = binding.ValueType.Keyword;
        string carrier = list.Carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        string template = $"{Orm}RenderedTemplate<{row}>";
        string compiled = $"{Exec}CompiledQuery<Args, {row}>";
        string bound = $"{Orm}BoundCommand<{row}>";
        string name = "Site_" + plan.Site.SiteId;
        string owner = Orm + "Generated." + name;
        var query = (InvocationExpressionSyntax)binding.Query.Syntax;
        var render = (InvocationExpressionSyntax)binding.Render.Syntax;
        var handle = (ExpressionSyntax)binding.Handles.Single().Syntax;
        var tokens = original.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string local = "__kordaList";
        while (tokens.Contains(local)) local += "_";
        var replay = query.ReplaceNode(handle, SyntaxFactory.IdentifierName(local).WithTriviaFrom(handle));
        var moved = SyntaxFactory.ParseExpression($"new {owner}.Source({handle}, static {local} => {replay})");
        var replacement = original.ReplaceNodes(new ExpressionSyntax[] { query, render.Expression }, (old, _) =>
            old == query ? moved.WithTriviaFrom(query) : SyntaxFactory.ParseExpression(owner + (binding.Combined ? ".RenderAndBind" : ".Render")).WithTriviaFrom(old));
        var members = new StringBuilder();
        var renderCases = new StringBuilder();
        var bindCases = new StringBuilder();
        int n = 0;
        foreach (var candidate in plan.ProfileCandidates.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            var physical = variant.Templates[candidate.Name];
            var layout = boundary.Layouts[new(0, candidate.Name)];
            if (physical.ListParameters is not [var shape] || shape.Count != list.Count || shape.ElementType != list.Descriptor ||
                layout.ListShapeInputIds is not [0] || candidate.Profile != physical.Profile)
                throw RewriteVerifier.Invalid("The explicit list template has a different shape.");
            members.AppendLine($"private static readonly {Orm}SqlProfile Profile{n} = {StaticTemplateEmitter.Profile(candidate.Profile, false)};");
            members.AppendLine($"private static readonly {template} Template{n} = {StaticTemplateEmitter.Flat(physical, "Profile" + n, row, row)};");
            members.AppendLine($"private static readonly {compiled} Plan{n} = {ParameterFactoryEmitter.IdentityGuard(n, physical, layout)}new(Template{n}, Validate{n}, static s => new Factory{n}(s));");
            members.AppendLine(ParameterFactoryEmitter.Write(n, physical, layout, [], plan.ExplicitInputs));
            members.AppendLine($"private static Args Read{n}(Source source, {Orm}ParameterValues values) {{");
            members.AppendLine($"values.ValidateCapturedList(source.List, Template{n}.ListParameters[0]);");
            var seen = new HashSet<int>();
            foreach (var occurrence in physical.Parameters)
            {
                int element = occurrence.ElementIndex;
                if (seen.Add(element)) members.AppendLine($"var cell{element} = values.GetCapturedElement(source.List, {list.Count}, {element});");
                members.AppendLine($"{Orm}ParameterCapture.Validate(in cell{element}, Template{n}.Parameters[{occurrence.Ordinal}]);");
            }
            string cells = string.Join(", ", Enumerable.Range(0, list.Count).Select(i => seen.Contains(i) ? "cell" + i : "default"));
            members.AppendLine($"return new Args({cells}); }}");
            renderCases.AppendLine(binding.Combined ? $"if (profile == Profile{n}) return new(Plan{n}, Read{n}(source, values ?? {Orm}ParameterValues.Empty), null);" :
                $"if (profile == Profile{n}) return new(source, {n}, null);");
            bindCases.AppendLine($"case {n}: return new(Plan{n}, Read{n}(source, values), null);");
            n++;
        }
        string item = $"{Orm}CapturedParameter<{carrier}>";
        string args = list.Count == 0 ? "internal readonly struct Args { }" : "internal readonly struct Args(" +
            string.Join(", ", Enumerable.Range(0, list.Count).Select(i => $"{item} value{i}")) + ") {" +
            string.Join(" ", Enumerable.Range(0, list.Count).Select(i => $" internal readonly {item} C{i} = value{i};")) + " }";
        var endpoint = ((IInvocationOperation)plan.Site.Root).TargetMethod;
        string returns = endpoint.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        string cancel = endpoint.Parameters.Length == 3 ? ", global::System.Threading.CancellationToken cancellationToken = default" : "";
        string pass = endpoint.Parameters.Length == 3 ? ", cancellationToken" : "";
        string body = binding.Combined ? $$"""
            internal static Invocation RenderAndBind(Source source, {{Orm}}SqlProfile profile, {{Orm}}ParameterValues? values) {
                {{renderCases}}
                return new(null, default, {{Orm}}SqlRenderer.RenderAndBind(source.Replay(source.List), profile, values)); }
            """ : $$"""
            internal static Rendered Render(Source source, {{Orm}}SqlProfile profile, {{Orm}}RenderShape shape) {
                {{renderCases}}
                return new(source, -1, {{Orm}}SqlRenderer.Render(source.Replay(source.List), profile, shape)); }
            internal readonly struct Rendered(Source source, int profile, {{template}}? fallback) {
                internal Invocation Bind({{Orm}}ParameterValues values) {
                    if (fallback != null) return new(null, default, {{Orm}}TemplateBindingExtensions.Bind(fallback, values));
                    global::System.ArgumentNullException.ThrowIfNull(values);
                    switch (profile) { {{bindCases}} default: throw new global::System.InvalidOperationException(); } } }
            """;
        string generated = $$"""
            #nullable enable
            namespace Korda.Orm.Generated;
            internal static class {{name}} {
                {{members}}
                {{args}}
                internal readonly record struct Source({{Orm}}ListParam<{{carrier}}> List, global::System.Func<{{Orm}}ListParam<{{carrier}}>, {{Orm}}Query<{{row}}>> Replay);
                {{body}}
                internal readonly struct Invocation({{compiled}}? plan, Args args, {{bound}}? fallback) {
                    internal {{returns}} {{endpoint.Name}}({{Exec}}OrmSession session{{cancel}}) => plan != null ?
                        plan.{{endpoint.Name}}(session, args{{pass}}) : {{Exec}}QueryExecutionExtensions.{{endpoint.Name}}(fallback!, session{{pass}}); } }
            """;
        return new(original, replacement, name + ".g.cs", generated);
    }
}
