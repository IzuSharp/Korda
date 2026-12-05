using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static partial class ExplicitScalarEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private const string Exec = Orm + "Execution.";

    internal static SiteReplacement Write(CSharpCompilation compilation, CompiledSitePlan plan, ExplicitScalarBinding binding)
    {
        if (binding.Membership is { } membership) return ExplicitListEmitter.Write(compilation, plan, binding, membership);
        var metrics = DispatchInstrumentation.For(compilation);
        bool setting = binding.Setting.HasValue;
        bool closed = binding.ClosedCommand is not null;
        bool command = binding.IsCommand;
        bool combined = binding.Combined;
        if (plan.Site.Root.Syntax is not InvocationExpressionSyntax original || !compilation.ContainsSyntaxTree(original.SyntaxTree) ||
            original.ContainsDirectives || plan.Site.Policy == SqlPrecompilePolicy.Off ||
            plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiHexDigitLower(c)) ||
            plan.Site.SourceSpan != original.Span || plan.ExplicitInputs.IsEmpty != closed ||
            plan.ExplicitInputs.Where((input, ordinal) => input.SourceKind != ExplicitInputKind.Scalar || input.InputId != ordinal).Any() ||
            plan.ExplicitInputs.Length != (closed ? 0 : binding.ParameterGroup?.Parameters.Length ?? 1) ||
            plan.BindingBoundaries is not [{ OwnershipProof: OwnershipProof.SingleUseRegion } boundary] ||
            boundary.Kind != (combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind) ||
            boundary.RequiresValidationMarker != closed || boundary.RegionSpan != original.Span || plan.Variants is not [var variant] || plan.Captures.Length != (binding.Window?.Captures.Length ?? 0) ||
            plan.CaptureReplayPlan?.MethodIdentity != plan.Site.TerminalSymbolId || plan.ProfileCandidates.IsEmpty ||
            !Convert.ToHexStringLower(original.SyntaxTree.GetText().GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.Ordinal))
            throw RewriteVerifier.Invalid("Invalid explicit scalar binding or stale source.");

        string row = binding.NestedMapping?.ResultTypeName ??
            (!command && binding.Query.Type is INamedTypeSymbol { TypeArguments: [var resultCarrier] }
                ? binding.ValueType!.SourceKeyword(resultCarrier) : binding.ValueType!.Keyword);
        string templateType = command ? Orm + "RenderedMutationTemplate" : $"{Orm}RenderedTemplate<{row}>";
        string planType = command ? Exec + "CompiledCommand<Args>" : $"{Exec}CompiledQuery<Args,{row}>";
        string boundType = command ? Orm + "BoundMutation" : $"{Orm}BoundCommand<{row}>";
        var endpoint = ((IInvocationOperation)plan.Site.Root).TargetMethod;
        string name = "Site_" + plan.Site.SiteId;
        string owner = Orm + "Generated." + name;
        var render = (InvocationExpressionSyntax)binding.Render.Syntax;
        var query = (InvocationExpressionSyntax)binding.Query.Syntax;
        var originalText = SourceText.From(original.ToString());
        TextChange Edit(TextSpan span, string value)
        {
            var local = new TextSpan(span.Start - original.SpanStart, span.Length);
            var lines = originalText.Lines.GetLinePositionSpan(local);
            return new(local, value + new string('\n', Math.Max(0, lines.End.Line - lines.Start.Line - (SourceText.From(value).Lines.Count - 1))));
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
        else if (binding.ParameterGroup is { } captured)
        {
            if (captured.Raw is { } raw)
            {
                var args = binding.Handles.Select(handle => (handle.Syntax.SpanStart, Text: handle.Syntax.ToString()))
                    .Append((raw.Argument.Value.Syntax.SpanStart, Text: RuntimeValuePlanner.SourceExpression(raw.Argument).ToString()));
                handles = string.Join(", ", args.OrderBy(a => a.SpanStart).Select(a => a.Text));
            }
            else if (!captured.ValueCalls.IsEmpty)
            {
                var args = binding.Handles.Concat(captured.Declarations).Select(read => (read.Syntax.SpanStart, Text: read.Syntax.ToString()));
                var values = captured.ValueCalls.Select((value, i) =>
                {
                    var original = (InvocationExpressionSyntax)value.Call.Syntax;
                    return (original.SpanStart, Text: owner + ".Capture" + i + original.ArgumentList);
                });
                handles = string.Join(", ", args.Concat(values).OrderBy(a => a.SpanStart).Select(a => a.Text));
            }
            else if (!captured.Declarations.IsEmpty)
                handles = string.Join(", ", binding.Handles.Concat(captured.Declarations).OrderBy(r => r.Syntax.SpanStart).Select(r => r.Syntax.ToString()));
            handles += ", " + WindowReplay(compilation, query, binding, captured);
        }
        string originalQuery = owner + ".Handles(" + handles + ")";
        string closedSource = "";
        if (binding.ClosedCommand is { } fixedCommand)
            (originalQuery, closedSource) = StructuralReplayEmitter.ClosedSource(fixedCommand.RelationCount, query, owner,
                binding.Query.Type!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), "CommandSource");
        var changes = binding.Retained is { } retained
            ? new[] { Edit(retained.Read.Syntax.Span, $"{owner}.UseTemplate({retained.Read.Syntax}, {handles})") }
            : new[] { Edit(render.Expression.Span, owner + (combined ? ".RenderAndBind" : ".Render")), Edit(query.Span, originalQuery) };
        var replacement = (InvocationExpressionSyntax)SyntaxFactory.ParseExpression(originalText.WithChanges(changes).ToString(),
            options: (CSharpParseOptions)original.SyntaxTree.Options);
        var fields = new StringBuilder();
        var profiles = new StringBuilder();
        var bind = new StringBuilder();
        string queryType = Orm + "Param<" + row + ">";
        string origin = queryType;
        string fetchArguments = "var args = new Args(values.GetCaptured(handle));";
        string snapshots = "internal readonly struct Args(" + Orm + "CapturedParameter<" + row + "> token) { internal readonly " +
            Orm + "CapturedParameter<" + row + "> C0 = token; }";
        string windowSource = "";
        if (binding.ParameterGroup is { } definition)
        {
            origin = "WindowSource";
            fetchArguments = "";
            (snapshots, windowSource) = WindowTypes(binding, definition, row);
        }
        if (setting) origin = "StatementSource";
        if (closed)
        {
            origin = "CommandSource";
            fetchArguments = "var args = Args.FromBinding();";
            snapshots = $$"""
                internal readonly struct Args
                {
                    private readonly bool BindingValidated_0;
                    private Args(bool validated) { BindingValidated_0 = validated; }
                    internal static Args FromBinding() => new(true);
                    internal void ValidateBinding()
                    {
                        if (!BindingValidated_0) throw new {{Orm}}KordaOrmException("KORM-BIND-001", "Bind", "A required parameter is missing.");
                    }
                }
                """;
        }
        string renderedHandleType = setting ? queryType : origin;
        string sourceHandle = setting ? "query.Handle" : "query";
        string retainedType = closed ? "" : renderedHandleType + " handle, ";
        string retainedArgument = closed ? "" : sourceHandle + ", ";
        int i = 0;
        foreach (var profile in plan.ProfileCandidates.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            if (!variant.Templates.TryGetValue(profile.Name, out var template) ||
                !boundary.Layouts.TryGetValue(new(0, profile.Name), out var layout) ||
                profile.Profile != template.Profile || template.ListParameters.Length != 0 || template.Parameters.IsEmpty != closed)
                throw RewriteVerifier.Invalid("Invalid explicit scalar profile or layout.");
            fields.AppendLine($"    private static readonly {Orm}SqlProfile Profile{i} = {StaticTemplateEmitter.Profile(template.Profile, providerOwned: false)};");
            string profileField = "Profile" + i;
            string construction = command ? StaticTemplateEmitter.Command(template, profileField) :
                binding.NestedMapping is { } nested ? StaticTemplateEmitter.Nested(template, profileField, row, nested) :
                StaticTemplateEmitter.Flat(template, profileField, row, binding.ValueType!.Keyword,
                    binding.Declaration is { UsesPortableCarrier: true } declared ? declared : null);
            fields.AppendLine($"    private static readonly {templateType} Template{i} = {construction};");
            fields.AppendLine($"    private static readonly {planType} Plan{i} = {ParameterFactoryEmitter.IdentityGuard(i, template, layout)}new(Template{i}, Validate{i}, static s => new Factory{i}(s));");
            fields.AppendLine(ParameterFactoryEmitter.Write(i, template, layout, plan.Captures, plan.ExplicitInputs, requiresValidationMarker: closed));
            profiles.AppendLine($"        if (profile == Profile{i}) {{ {metrics.Hit}");
            if (!combined)
                profiles.AppendLine($"            return new({retainedArgument}{i}, null);");
            else if (closed)
                profiles.AppendLine($"            return new(Plan{i}, Args.FromBinding(), null);");
            else if (binding.ParameterGroup is not null)
                profiles.AppendLine($"            return new(Plan{i}, BindWindow{i}(query, values ?? {Orm}ParameterValues.Empty), null);");
            else
                profiles.AppendLine($"            var args = new Args((values ?? {Orm}ParameterValues.Empty).GetCaptured({sourceHandle})); Validate{i}(in args); return new(Plan{i}, args, null);");
            profiles.AppendLine("        }");
            if (binding.ParameterGroup is not null)
            {
                fields.AppendLine(BindWindow(i, template, layout, plan.ExplicitInputs.Length + plan.Captures.Length, !binding.ParameterGroup.ValueCalls.IsEmpty));
                bind.AppendLine($"            case {i}: return new(Plan{i}, BindWindow{i}(handle, values), null);");
            }
            else bind.AppendLine($"            case {i}: Validate{i}(in args); return new(Plan{i}, args, null);");
            i++;
        }
        string replay = binding.ProjectionReads == 2 ? $"{Orm}Sql.BitXor({Orm}Sql.Value(query), {Orm}Sql.Value(query))" : $"{Orm}Sql.Value(query)";
        string receiverParameter = "";
        if (binding.Declaration is { } declaration)
        {
            if (binding.Receiver is null || binding.Handles.Length != 1) throw RewriteVerifier.Invalid("Invalid declared parameter receiver.");
            replay = StaticTemplateEmitter.DeclarationReference(declaration) + ".Value(query)";
            receiverParameter = Orm + "PostgresTypeDeclaration<" + row + "> declaration, ";
        }
        string replayQuery = $"{Orm}Sql.Select({replay})";
        if (binding.Page is { } page) replayQuery = $"global::{page.ReplayRecipeId}({replayQuery}, query)";
        string extra = string.Concat(Enumerable.Range(0, binding.Handles.Length).Skip(1).Select(index => $", {Orm}Param<{row}> arg{index}"));
        string makeOrigin = binding.ParameterGroup is null ? $"internal static {queryType} Handles({receiverParameter}{queryType} first{extra}) => first;" : windowSource;
        if (binding.ParameterGroup is not null) replayQuery = "query.Replay(query.Handles)";
        if (closed) { makeOrigin = closedSource; replayQuery = "query.Replay()"; }
        if (setting)
        {
            makeOrigin = $"internal readonly record struct StatementSource({queryType} Handle, global::System.Func<{queryType},{Orm}SqlStatement> Replay); internal static StatementSource Handles({queryType} handle, global::System.Func<{queryType},{Orm}SqlStatement> replay) => new(handle, replay);";
            replayQuery = "query.Replay(query.Handle)";
        }
        string fallbackBind = command ? "fallback.Bind(values)" : Orm + "TemplateBindingExtensions.Bind(fallback, values)";
        string renderMethod = binding.Retained is { } local ? RetainedRenderMethods(local, row, templateType, origin, i, metrics) : $$"""
                internal static Rendered Render({{origin}} query, {{Orm}}SqlProfile profile)
                {
            {{profiles}}
                    {{metrics.Miss}}
                    return new({{retainedArgument}}-1, {{Orm}}SqlRenderer.Render({{replayQuery}}, profile));
                }
            """;
        string renderBody = combined ? $$"""
                internal static Invocation RenderAndBind({{origin}} query, {{Orm}}SqlProfile profile, {{Orm}}ParameterValues? values = null)
                {
            {{profiles}}
                    {{metrics.Miss}}
                    return new(null, default, {{Orm}}SqlRenderer.RenderAndBind({{replayQuery}}, profile, values));
                }
            """ : $$"""
            {{renderMethod}}
                internal readonly struct Rendered({{retainedType}}int profile, {{templateType}}? fallback)
                {
                    internal Invocation Bind({{Orm}}ParameterValues values)
                    {
                        if (fallback != null) return new(null, default, {{fallbackBind}});
                        global::System.ArgumentNullException.ThrowIfNull(values);
                        {{fetchArguments}}
                        switch (profile)
                        {
            {{bind}}
                            default: throw new global::System.InvalidOperationException();
                        }
                    }
                }
            """;
        string generated = $$"""
            #nullable enable
            namespace Korda.Orm.Generated;
            internal static class {{name}}
            {
            {{fields}}
                {{snapshots}}
                {{makeOrigin}}
                {{renderBody}}
                internal readonly struct Invocation({{planType}}? plan, Args args, {{boundType}}? fallback)
                {
                    {{InvocationTerminal(endpoint, row, binding.IsCommand)}}
                }
            }
            """;
        return IncludeTemplateDeclaration(new(original, replacement.WithTriviaFrom(original), name + ".g.cs", generated), binding, owner, handles);
    }

    internal static string InvocationTerminal(IMethodSymbol endpoint, string row, bool mutation)
    {
        if (endpoint.Name == "AsCommand")
        {
            string mapper = mutation ? "" : $", {Exec}CompiledMapping<{row}>? mapping = null";
            string passMapper = mutation ? "" : ", mapping";
            return $"internal {Exec}ExecutionCommand AsCommand({Exec}CommandOptions? options = null{mapper}) => " +
                $"plan != null ? plan.AsCommand(in args, options{passMapper}) : {Exec}ExecutionCommandExtensions.AsCommand(fallback!, options{passMapper});";
        }
        string returns = endpoint.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        bool asynchronous = endpoint.Name.EndsWith("Async", StringComparison.Ordinal);
        string cancel = asynchronous ? ", global::System.Threading.CancellationToken cancellationToken = default" : "";
        string pass = asynchronous ? ", cancellationToken" : "";
        string mapping = ScalarTerminal.HasExplicitMapping(endpoint) ? $", {Exec}CompiledMapping<{row}> mapping" : "";
        if (mapping.Length != 0) pass = ", mapping" + pass;
        string ordinary = Exec + (mutation ? "MutationExecutionExtensions" : "QueryExecutionExtensions");
        return $"internal {returns} {endpoint.Name}({Exec}OrmSession session{mapping}{cancel}) => " +
            $"plan != null ? plan.{endpoint.Name}(session, args{pass}) : {ordinary}.{endpoint.Name}(fallback!, session{pass});";
    }
}
