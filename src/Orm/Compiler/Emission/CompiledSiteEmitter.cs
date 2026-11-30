using System.Diagnostics.CodeAnalysis;
using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class CompiledSiteEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private const string Exec = Orm + "Execution.";
    private const string SelectField = "M:Korda.Orm.Sql.Select``1(Korda.Orm.Field{``0})";

    internal static bool TryEmit(CSharpCompilation compilation, CompiledSitePlan plan,
        [NotNullWhen(true)] out SiteReplacement? output, [NotNullWhen(false)] out string? missReason)
    {
        output = null;
        missReason = "The emitter has no verified rewrite for this evaluation or replay recipe.";
        if (plan.Site.Root is not IInvocationOperation call || call.Syntax is not InvocationExpressionSyntax original ||
            !compilation.ContainsSyntaxTree(original.SyntaxTree) || original.ContainsDirectives ||
            original.ArgumentList.Arguments.Count is not (1 or 2) ||
            plan.Site.Policy == SqlPrecompilePolicy.Off || plan.Variants is not [var variant] ||
            variant.VariantIndex != 0 || !variant.SelectorPath.IsEmpty || !plan.ExplicitInputs.IsEmpty ||
            !plan.RuntimeValidations.IsEmpty || plan.CaptureReplayPlan is not { ExplicitInputs.IsEmpty: true, ListShapes.IsEmpty: true } replay ||
            plan.BindingBoundaries is not [{ Kind: BindingBoundaryKind.TerminalInternalBind, RequiresValidationMarker: false } boundary] ||
            call.TargetMethod.Name is not ("First" or "FirstOrDefault" or "Single" or "SingleOrDefault") ||
            call.Type?.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int64) ||
            call.TargetMethod.ContainingType.ToDisplayString() != "Korda.Orm.Execution.QueryExecutionExtensions" ||
            call.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Execution")
            return false;

        if (call.Arguments is not [_, _] ||
            call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation select ||
            select.Syntax is not InvocationExpressionSyntax query || select.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != SelectField ||
            select.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Language" || select.Arguments is not [{ Value: IInvocationOperation atom }] ||
            atom.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Language" || atom.Syntax is not InvocationExpressionSyntax field)
            return false;
        if (plan.ScalarExpression is not { } expression || expression.Invocation.Syntax != field ||
            !ScalarExpressionEmitter.Supports(expression)) return false;
        if (plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')) ||
            original.Span != plan.Site.SourceSpan || plan.ProfileCandidates.IsEmpty || boundary.TerminalSiteId != plan.Site.SiteId ||
            variant.Templates.Count != plan.ProfileCandidates.Length ||
            plan.Site.TerminalSymbolId != call.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ||
            replay.MethodIdentity != plan.Site.TerminalSymbolId || replay.ResultMappingId != plan.ResultMappingId)
            throw RewriteVerifier.Invalid("Incomplete site, profile or replay identity.");
        var text = original.SyntaxTree.GetText();
        if (text.ChecksumAlgorithm != SourceHashAlgorithm.Sha256 ||
            !Convert.ToHexStringLower(text.GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.OrdinalIgnoreCase))
            throw RewriteVerifier.Invalid("Stale source checksum.");

        string className = "Site_" + plan.Site.SiteId;
        string qualified = Orm + "Generated." + className;
        var session = call.Arguments.Single(a => a.Parameter?.Ordinal == 1);
        var model = compilation.GetSemanticModel(original.SyntaxTree);
        if (!SessionConstruction.TryDescribe(session, model, call.TargetMethod.ContainingAssembly, qualified, out var operand, out missReason))
            return false;
        bool staticCall = original.ArgumentList.Arguments.Count == 2;
        bool directOperand = staticCall ? original.ArgumentList.Arguments.Any(argument => argument.Expression == query)
            : original.Expression is MemberAccessExpressionSyntax member && member.Expression == query;
        if (!directOperand)
        {
            missReason = "The query is not a direct terminal operand.";
            return false;
        }
        var scalar = ScalarExpressionEmitter.Build(expression, plan, variant, replay, qualified);
        var replacement = QueryExpressionRewriter.Replace(original, qualified, query, scalar.Edits, operand.Rewrite, staticCall);
        string resultType = call.Type.SpecialType == SpecialType.System_Int32 ? "int" : "long";
        var source = EmitClass(className, plan, variant, boundary, operand.Helper, scalar, resultType, call.TargetMethod.Name);
        output = new(original, replacement, className + ".g.cs", source);
        missReason = null;
        return true;
    }

    private static string EmitClass(string name, CompiledSitePlan plan, VariantPlan variant,
        BindingBoundaryPlan boundary, string sessionHelper, ScalarExpressionEmitter scalar, string resultType, string terminal)
    {
        var fields = new StringBuilder();
        var dispatch = new StringBuilder();
        int index = 0;
        foreach (var candidate in plan.ProfileCandidates.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            if (!variant.Templates.TryGetValue(candidate.Name, out var template) || template.Profile != candidate.Profile ||
                !boundary.Layouts.TryGetValue(new(variant.VariantIndex, candidate.Name), out var layout))
                throw RewriteVerifier.Invalid("The template, layout and dispatch profiles differ.");
            string profile = "Profile" + index;
            fields.AppendLine($"    private static readonly {Orm}SqlProfile {profile} = {StaticTemplateEmitter.Profile(template.Profile)};");
            fields.AppendLine($"    private static readonly {Orm}RenderedTemplate<{resultType}> Template{index} = {StaticTemplateEmitter.Scalar(template, profile, resultType)};");
            fields.AppendLine($"    private static readonly {Exec}CompiledQuery<Args,{resultType}> Plan{index} = new(Template{index}, Validate{index}, static s => new Factory{index}(s));");
            fields.AppendLine(ParameterFactoryEmitter.Write(index, template, layout, plan.Captures.Length));
            dispatch.AppendLine($"        if (session.Profile == {profile}) return Plan{index}.{terminal}(session.Session, args);");
            index++;
        }
        return $$"""
            #nullable enable
            namespace Korda.Orm.Generated;
            internal static class {{name}}
            {
            {{scalar.Helpers}}
            {{fields}}
                {{sessionHelper}}
                internal static {{resultType}} Run(Args field, ({{Exec}}OrmSession Session, {{Orm}}SqlProfile Profile) session)
                {
                    ref readonly Args args = ref field;
            {{dispatch}}
                    return {{Exec}}QueryExecutionExtensions.{{terminal}}({{Orm}}Sql.Select({{scalar.Replay}}), session.Session);
                }
            }
            """;
    }
}
