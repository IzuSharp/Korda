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
        var metrics = DispatchInstrumentation.For(compilation);
        if (plan.Site.Root.Syntax is not InvocationExpressionSyntax original || !compilation.ContainsSyntaxTree(original.SyntaxTree) ||
            original.ContainsDirectives || plan.Site.Policy == SqlPrecompilePolicy.Off || plan.Site.SourceSpan != original.Span ||
            plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiHexDigitLower(c)) ||
            plan.CaptureReplayPlan?.MethodIdentity != plan.Site.TerminalSymbolId || plan.ProfileCandidates.IsEmpty ||
            !Convert.ToHexStringLower(original.SyntaxTree.GetText().GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.Ordinal) ||
            plan.Variants is not [var variant] || plan.BindingBoundaries is not [{ OwnershipProof: OwnershipProof.SingleUseRegion } boundary] ||
            boundary.RequiresValidationMarker != variant.Templates.Values.Any(t => t.Parameters.IsEmpty) ||
            boundary.RegionSpan != original.Span || boundary.Kind != (binding.Combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind) ||
            plan.ExplicitInputs.Count(i => i.SourceKind == ExplicitInputKind.ListShape) != list.Lists.Length || !plan.Captures.IsEmpty)
            throw RewriteVerifier.Invalid("The explicit membership binding changed before emission.");
        string row = binding.ValueType!.Keyword;
        string Carrier(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        string template = $"{Orm}RenderedTemplate<{row}>";
        string compiled = $"{Exec}CompiledQuery<Args, {row}>";
        string bound = $"{Orm}BoundCommand<{row}>";
        string name = "Site_" + plan.Site.SiteId;
        string owner = Orm + "Generated." + name;
        var query = (InvocationExpressionSyntax)binding.Query.Syntax;
        var render = (InvocationExpressionSyntax)binding.Render.Syntax;
        var originals = list.SourceReads.DistinctBy(read => read.Local, SymbolEqualityComparer.Default).ToArray();
        var indexes = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        for (int i = 0; i < originals.Length; i++) indexes.Add(originals[i].Local, i);
        var tokens = original.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string local = "__kordaLists";
        while (tokens.Contains(local)) local += "_";
        var names = list.SourceReads.ToDictionary(handle => (ExpressionSyntax)handle.Syntax, handle => indexes[handle.Local]);
        var replay = query.ReplaceNodes(names.Keys, (old, _) => SyntaxFactory.ParseExpression($"{local}.Value{names[old]}").WithTriviaFrom(old));
        string sources = string.Join(", ", originals.Select(r => r.Syntax.ToString()));
        var moved = SyntaxFactory.ParseExpression($"new {owner}.Source(new {owner}.Handles({sources}), static {local} => {replay})");
        var replacement = original.ReplaceNodes(new ExpressionSyntax[] { query, render.Expression }, (old, _) =>
            old == query ? moved.WithTriviaFrom(query) : SyntaxFactory.ParseExpression(owner + (binding.Combined ? ".RenderAndBind" : ".Render")).WithTriviaFrom(old));
        var members = new StringBuilder();
        var renderCases = new StringBuilder();
        var bindCases = new StringBuilder();
        var elements = plan.ExplicitInputs.Where(i => i.SourceKind == ExplicitInputKind.ListElement).ToArray();
        string handles = string.Join(", ", originals.Select((r, i) => $"{Carrier(r.Local.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated))} Value{i}"));
        int n = 0;
        foreach (var candidate in plan.ProfileCandidates.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            var physical = variant.Templates[candidate.Name];
            var layout = boundary.Layouts[new(0, candidate.Name)];
            if (layout.ListShapeInputIds.Length != physical.ListParameters.Length || candidate.Profile != physical.Profile)
                throw RewriteVerifier.Invalid("The explicit list template has a different shape.");
            members.AppendLine($"private static readonly {Orm}SqlProfile Profile{n} = {StaticTemplateEmitter.Profile(candidate.Profile, false)};");
            members.AppendLine($"private static readonly {template} Template{n} = {StaticTemplateEmitter.Flat(physical, "Profile" + n, row, row)};");
            members.AppendLine($"private static readonly {compiled} Plan{n} = {ParameterFactoryEmitter.IdentityGuard(n, physical, layout)}new(Template{n}, Validate{n}, static s => new Factory{n}(s));");
            members.AppendLine(ParameterFactoryEmitter.Write(n, physical, layout, [], plan.ExplicitInputs,
                requiresValidationMarker: physical.Parameters.IsEmpty));
            members.AppendLine($"private static Args Read{n}(Source source, {Orm}ParameterValues values) {{");
            foreach (var (shape, index) in physical.ListParameters.Select((shape, index) => (shape, index)))
            {
                var input = plan.ExplicitInputs[layout.ListShapeInputIds[index]];
                if (input.SourceKind != ExplicitInputKind.ListShape || list.Lists[input.LogicalSlot].Shape != shape)
                    throw RewriteVerifier.Invalid("The explicit list handle and the emitted shape disagree.");
                members.AppendLine($"values.ValidateCapturedList(source.Originals.Value{indexes[list.Lists[input.LogicalSlot].Reference.Local]}, Template{n}.ListParameters[{index}]);");
            }
            var seen = new HashSet<int>();
            foreach (var occurrence in physical.Parameters)
            {
                var input = plan.ExplicitInputs[layout.OccurrenceTokenMap[occurrence.Ordinal].SourceId];
                int token = input.ResultTokenOrdinal!.Value;
                if (seen.Add(token)) members.AppendLine($"var cell{token} = values.GetCapturedElement(source.Originals.Value{indexes[list.Lists[input.LogicalSlot].Reference.Local]}, {input.ExpectedCount}, {input.ElementIndex});");
                members.AppendLine($"{Orm}ParameterCapture.Validate(in cell{token}, Template{n}.Parameters[{occurrence.Ordinal}]);");
            }
            string cells = string.Join(", ", elements.Select(i => seen.Contains(i.ResultTokenOrdinal!.Value) ? "cell" + i.ResultTokenOrdinal : "default"));
            members.AppendLine(elements.Length == 0 ? "return Args.FromValidatedBinding(); }" : $"return new Args({cells}); }}");
            renderCases.AppendLine($"if (profile == Profile{n}) {{ {metrics.Hit}");
            renderCases.AppendLine(binding.Combined ? $"    return new(Plan{n}, Read{n}(source, values ?? {Orm}ParameterValues.Empty), null);" :
                $"    return new(source, {n}, null);");
            renderCases.AppendLine("}");
            bindCases.AppendLine($"case {n}: return new(Plan{n}, Read{n}(source, values), null);");
            n++;
        }
        string Item(ExplicitParameterInput input) => $"{Orm}CapturedParameter<{Carrier(input.ValueType)}>";
        string constructor = elements.Length == 0 ? "" :
            "(" + string.Join(", ", elements.Select(i => $"{Item(i)} value{i.ResultTokenOrdinal}")) + ")";
        string fields = string.Join("\n", elements.Select(i => $"internal readonly {Item(i)} C{i.ResultTokenOrdinal} = value{i.ResultTokenOrdinal};"));
        string validation = "";
        if (variant.Templates.Values.Any(t => t.Parameters.IsEmpty))
        {
            validation = elements.Length == 0 ? """
                private readonly bool BindingValidated_0;
                private Args(bool validated) { BindingValidated_0 = validated; }
                internal static Args FromValidatedBinding() => new(true);
                """ : "private readonly bool BindingValidated_0 = true;";
            validation += $$"""

                internal void ValidateBinding() {
                    if (!BindingValidated_0) throw new {{Orm}}KordaOrmException("KORM-BIND-001", "Bind", "A required parameter is missing.");
                }
                """;
        }
        string args = $$"""
            internal readonly struct Args{{constructor}}
            {
                {{fields}}
                {{validation}}
            }
            """;
        var endpoint = ((IInvocationOperation)plan.Site.Root).TargetMethod;
        string body = binding.Combined ? $$"""
            internal static Invocation RenderAndBind(Source source, {{Orm}}SqlProfile profile, {{Orm}}ParameterValues? values) {
                {{renderCases}}
                {{metrics.Miss}}
                return new(null, default, {{Orm}}SqlRenderer.RenderAndBind(source.Replay(source.Originals), profile, values)); }
            """ : $$"""
            internal static Rendered Render(Source source, {{Orm}}SqlProfile profile, {{Orm}}RenderShape shape) {
                {{renderCases}}
                {{metrics.Miss}}
                return new(source, -1, {{Orm}}SqlRenderer.Render(source.Replay(source.Originals), profile, shape)); }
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
                internal readonly record struct Handles({{handles}});
                internal readonly record struct Source(Handles Originals, global::System.Func<Handles, {{Orm}}Query<{{row}}>> Replay);
                {{body}}
                internal readonly struct Invocation({{compiled}}? plan, Args args, {{bound}}? fallback) {
                    {{ExplicitScalarEmitter.InvocationTerminal(endpoint, row, false)}} } }
            """;
        return new(original, replacement, name + ".g.cs", generated);
    }
}
