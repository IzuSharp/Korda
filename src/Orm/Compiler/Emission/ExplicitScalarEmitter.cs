using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static class ExplicitScalarEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private const string Exec = Orm + "Execution.";

    internal static SiteReplacement Write(CSharpCompilation compilation, CompiledSitePlan plan, ExplicitScalarBinding binding)
    {
        if (plan.Site.Root.Syntax is not InvocationExpressionSyntax original || !compilation.ContainsSyntaxTree(original.SyntaxTree) ||
            original.ContainsDirectives || plan.Site.Policy == SqlPrecompilePolicy.Off ||
            plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiHexDigitLower(c)) ||
            plan.Site.SourceSpan != original.Span || plan.ExplicitInputs is not [{ SourceKind: ExplicitInputKind.Scalar, InputId: 0 }] ||
            plan.BindingBoundaries is not [{ Kind: BindingBoundaryKind.ExplicitBind, OwnershipProof: OwnershipProof.SingleUseRegion } boundary] ||
            boundary.RegionSpan != original.Span || plan.Variants is not [var variant] || plan.Captures.Length != 0 ||
            plan.CaptureReplayPlan?.MethodIdentity != plan.Site.TerminalSymbolId || plan.ProfileCandidates.IsEmpty ||
            !Convert.ToHexStringLower(original.SyntaxTree.GetText().GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.Ordinal))
            throw RewriteVerifier.Invalid("Invalid explicit scalar binding or stale source.");

        bool setting = binding.Setting.HasValue;
        string row = binding.ValueType.Keyword;
        string templateType = setting ? Orm + "RenderedMutationTemplate" : $"{Orm}RenderedTemplate<{row}>";
        string planType = setting ? Exec + "CompiledCommand<Args>" : $"{Exec}CompiledQuery<Args,{row}>";
        string boundType = setting ? Orm + "BoundMutation" : $"{Orm}BoundCommand<{row}>";
        string handle = setting ? "query.Handle" : "query";
        var endpoint = ((IInvocationOperation)plan.Site.Root).TargetMethod;
        string terminal = endpoint.Name;
        string returnType = endpoint.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        bool asynchronous = endpoint.Parameters.Length == 3;
        string tokenParameter = asynchronous ? ", global::System.Threading.CancellationToken cancellationToken = default" : "";
        string tokenArgument = asynchronous ? ", cancellationToken" : "";
        string name = "Site_" + plan.Site.SiteId;
        string owner = Orm + "Generated." + name;
        var render = (InvocationExpressionSyntax)binding.Render.Syntax;
        var query = (InvocationExpressionSyntax)binding.Query.Syntax;
        var originalText = SourceText.From(original.ToString());
        TextChange Edit(TextSpan span, string value)
        {
            var local = new TextSpan(span.Start - original.SpanStart, span.Length);
            var lines = originalText.Lines.GetLinePositionSpan(local);
            return new(local, value + new string('\n', lines.End.Line - lines.Start.Line));
        }
        // Only immutable local handle reads appear in this proved projection. Keep every
        // read in source order. The profile, values and session remain the caller's C#.
        string handles = string.Join(", ", binding.Handles.Select(h => h.Syntax.ToString()));
        if (binding.Receiver is { } receiver) handles = receiver.Syntax + ", " + handles;
        if (setting)
        {
            var read = binding.Handles.Single();
            var originalHandle = query.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Single(n => n.Span == read.Syntax.Span);
            string arg = "__kordaSettingInput";
            var occupied = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
                .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
            while (occupied.Contains(arg)) arg += "_";
            var source = query.ReplaceNode(originalHandle, SyntaxFactory.IdentifierName(arg).WithTriviaFrom(originalHandle));
            handles += $", static {arg} => {source}";
        }
        var changes = new[] { Edit(render.Expression.Span, owner + ".Render"), Edit(query.Span, owner + ".Handles(" + handles + ")") };
        var replacement = (InvocationExpressionSyntax)SyntaxFactory.ParseExpression(originalText.WithChanges(changes).ToString(),
            options: (CSharpParseOptions)original.SyntaxTree.Options);
        var fields = new StringBuilder();
        var profiles = new StringBuilder();
        var bind = new StringBuilder();
        int i = 0;
        foreach (var profile in plan.ProfileCandidates.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            if (!variant.Templates.TryGetValue(profile.Name, out var template) ||
                !boundary.Layouts.TryGetValue(new(0, profile.Name), out var layout) ||
                profile.Profile != template.Profile || template.ListParameters.Length != 0 || template.Parameters.IsEmpty)
                throw RewriteVerifier.Invalid("Invalid explicit scalar profile or layout.");
            fields.AppendLine($"    private static readonly {Orm}SqlProfile Profile{i} = {StaticTemplateEmitter.Profile(template.Profile, providerOwned: false)};");
            string construction = setting ? StaticTemplateEmitter.Command(template, "Profile" + i) : StaticTemplateEmitter.Flat(template, "Profile" + i, row, row);
            fields.AppendLine($"    private static readonly {templateType} Template{i} = {construction};");
            fields.AppendLine($"    private static readonly {planType} Plan{i} = new(Template{i}, Validate{i}, static s => new Factory{i}(s));");
            fields.AppendLine(ParameterFactoryEmitter.Write(i, template, layout, [], plan.ExplicitInputs));
            profiles.AppendLine($"        if (profile == Profile{i}) return new({handle}, {i}, null);");
            bind.AppendLine($"            case {i}: Validate{i}(in args); return new(Plan{i}, args, null);");
            i++;
        }
        string replay = binding.Handles.Length == 2 ? $"{Orm}Sql.BitXor({Orm}Sql.Value(query), {Orm}Sql.Value(query))" : $"{Orm}Sql.Value(query)";
        string receiverParameter = "";
        if (binding.Declaration is { } declaration)
        {
            if (binding.Receiver is null || binding.Handles.Length != 1) throw RewriteVerifier.Invalid("Invalid declared parameter receiver.");
            replay = Orm + "AdvancedTypeCatalog." + declaration.Member + ".Value(query)";
            receiverParameter = Orm + "PostgresTypeDeclaration<" + row + "> declaration, ";
        }
        string extra = binding.Handles.Length == 2 ? $", {Orm}Param<{row}> second" : "";
        string sourceType = setting ? "StatementSource" : $"{Orm}Param<{row}>";
        string handlesFactory = setting
            ? $"internal readonly record struct StatementSource({Orm}Param<{row}> Handle, global::System.Func<{Orm}Param<{row}>,{Orm}SqlStatement> Replay); internal static StatementSource Handles({Orm}Param<{row}> handle, global::System.Func<{Orm}Param<{row}>,{Orm}SqlStatement> replay) => new(handle, replay);"
            : $"internal static {sourceType} Handles({receiverParameter}{Orm}Param<{row}> first{extra}) => first;";
        string fallbackSource = setting ? "query.Replay(query.Handle)" : $"{Orm}Sql.Select({replay})";
        string fallbackBind = setting ? "fallback.Bind(values)" : Orm + "TemplateBindingExtensions.Bind(fallback, values)";
        string fallbackExecution = Exec + (setting ? "MutationExecutionExtensions" : "QueryExecutionExtensions");
        string generated = $$"""
            #nullable enable
            namespace Korda.Orm.Generated;
            internal static class {{name}}
            {
            {{fields}}
                internal readonly struct Args({{Orm}}CapturedParameter<{{row}}> token)
                {
                    internal readonly {{Orm}}CapturedParameter<{{row}}> C0 = token;
                }
                {{handlesFactory}}
                internal static Rendered Render({{sourceType}} query, {{Orm}}SqlProfile profile)
                {
            {{profiles}}
                    return new({{handle}}, -1, {{Orm}}SqlRenderer.Render({{fallbackSource}}, profile));
                }
                internal readonly struct Rendered({{Orm}}Param<{{row}}> handle, int profile, {{templateType}}? fallback)
                {
                    internal Invocation Bind({{Orm}}ParameterValues values)
                    {
                        if (fallback != null) return new(null, default, {{fallbackBind}});
                        global::System.ArgumentNullException.ThrowIfNull(values);
                        var args = new Args(values.GetCaptured(handle));
                        switch (profile)
                        {
            {{bind}}
                            default: throw new global::System.InvalidOperationException();
                        }
                    }
                }
                internal readonly struct Invocation({{planType}}? plan, Args args, {{boundType}}? fallback)
                {
                    internal {{returnType}} {{terminal}}({{Exec}}OrmSession session{{tokenParameter}}) =>
                        plan != null ? plan.{{terminal}}(session, args{{tokenArgument}}) :
                        {{fallbackExecution}}.{{terminal}}(fallback!, session{{tokenArgument}});
                }
            }
            """;
        return new(original, replacement.WithTriviaFrom(original), name + ".g.cs", generated);
    }
}
