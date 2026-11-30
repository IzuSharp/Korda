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
    internal static bool TryEmit(CSharpCompilation compilation, CompiledSitePlan plan,
        [NotNullWhen(true)] out SiteReplacement? output, [NotNullWhen(false)] out string? missReason)
    {
        output = null;
        missReason = "The emitter has no verified rewrite for this evaluation or replay recipe.";
        if (plan.Site.Root is not IInvocationOperation call || call.Syntax is not InvocationExpressionSyntax original ||
            !compilation.ContainsSyntaxTree(original.SyntaxTree) || original.ContainsDirectives ||
            plan.Site.Policy == SqlPrecompilePolicy.Off || plan.Captures.Length != 0 || plan.Variants is not [var variant] ||
            variant.VariantIndex != 0 || !variant.SelectorPath.IsEmpty || !variant.UsedCaptureOrdinals.IsEmpty ||
            !plan.ExplicitInputs.IsEmpty || !plan.EvaluationGroups.IsEmpty || !plan.RuntimeValidations.IsEmpty ||
            plan.CaptureReplayPlan is not { FrozenCaptures.IsEmpty: true, ExplicitInputs.IsEmpty: true, ListShapes.IsEmpty: true } replay ||
            replay.MethodIdentity != plan.Site.TerminalSymbolId || replay.ResultMappingId != plan.ResultMappingId ||
            plan.BindingBoundaries.Any(b => b.Kind != BindingBoundaryKind.TerminalInternalBind || b.RequiresValidationMarker))
            return false;

        if (original.Expression is not MemberAccessExpressionSyntax member || original.ArgumentList.Arguments is not [var sessionArgument] ||
            call.TargetMethod.Name != "First" ||
            call.TargetMethod.ContainingType.ToDisplayString() != "Korda.Orm.Execution.QueryExecutionExtensions" ||
            call.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Execution" || call.Type?.SpecialType != SpecialType.System_Int32)
            return false;
        var model = compilation.GetSemanticModel(original.SyntaxTree);
        if (model.GetOperation(member.Expression) is not IInvocationOperation select ||
            select.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != "M:Korda.Orm.Sql.Select``1(Korda.Orm.Field{``0})" ||
            select.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Language" ||
            select.Arguments is not [{ Value: IInvocationOperation atom }] || !atom.Arguments.IsEmpty ||
            atom.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Language" ||
            atom.TargetMethod.ToDisplayString() is not ("Korda.Orm.Sql.One()" or "Korda.Orm.Sql.Zero()" or "Korda.Orm.Sql.Two()"))
            return false;

        if (plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')) ||
            original.Span != plan.Site.SourceSpan || plan.ProfileCandidates.IsEmpty ||
            variant.Templates.Count != plan.ProfileCandidates.Length ||
            !replay.ReplayRecipeIds.SequenceEqual(["Korda.Orm.Sql." + atom.TargetMethod.Name, "Korda.Orm.Sql.Select"]) ||
            plan.Site.TerminalSymbolId != call.TargetMethod.OriginalDefinition.GetDocumentationCommentId())
            throw RewriteVerifier.Invalid("Incomplete site, profile or replay identity.");
        var text = original.SyntaxTree.GetText();
        if (text.ChecksumAlgorithm != SourceHashAlgorithm.Sha256 ||
            !Convert.ToHexStringLower(text.GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.OrdinalIgnoreCase))
            throw RewriteVerifier.Invalid("Stale source checksum.");

        var session = call.TargetMethod.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.Execution.OrmSession");
        string className = "Site_" + plan.Site.SiteId;
        string qualified = "global::Korda.Orm.Generated." + className;
        var argument = sessionArgument.Expression;
        if (argument is not InvocationExpressionSyntax construction ||
            model.GetOperation(construction) is not IInvocationOperation creation ||
            !SymbolEqualityComparer.Default.Equals(creation.TargetMethod.ContainingType, session) ||
            creation.TargetMethod.Name is not ("Borrow" or "Own") || !creation.TargetMethod.IsStatic)
        {
            missReason = "ORM-EXECUTION session profile is inaccessible and the original session construction is outside this site.";
            return false;
        }
        // A manually constructed SqlProfile can have equal metadata but no dialect rules.
        // Only the actual driver-free profile factories prove Fluent rendering eligibility.
        if (creation.Arguments.Single(a => a.Parameter?.Name == "profile").Value is not IInvocationOperation profileCall ||
            profileCall.TargetMethod.Name != "Create" || !profileCall.TargetMethod.IsStatic ||
            profileCall.TargetMethod.ContainingType.ToDisplayString() is not ("Korda.Orm.SqliteProfile" or
                "Korda.Orm.PostgreSqlProfile" or "Korda.Orm.MySqlProfile" or "Korda.Orm.MariaDbProfile") ||
            profileCall.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Dialects." +
                profileCall.TargetMethod.ContainingType.Name[..^"Profile".Length])
        {
            missReason = "The actual session profile does not have proven dialect-factory provenance.";
            return false;
        }
        // The public constructor facades store this exact profile or throw. Forward all original
        // arguments (including conversions and named argument order) before reading the pair.
        bool borrow = creation.TargetMethod.Name == "Borrow";
        string transactionDeclaration = borrow ? "global::System.Data.Common.DbTransaction? transaction = null, " : "";
        string transactionArgument = borrow ? "transaction, " : "";
        string constructionHelper = $$"""
            internal static (OrmSession Session, SqlProfile Profile) Open(
                global::System.Data.Common.DbConnection connection, SqlProfile profile, ProviderServices services,
                {{transactionDeclaration}}CommandOptions? options = null)
                => (OrmSession.{{creation.TargetMethod.Name}}(connection, profile, services, {{transactionArgument}}options), profile);
            """;
        argument = construction.WithExpression(ReplaceCallee(construction.Expression, qualified + ".Open"));
        var fields = new StringBuilder();
        var dispatch = new StringBuilder();
        int index = 0;
        foreach (var candidate in plan.ProfileCandidates.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            if (!variant.Templates.TryGetValue(candidate.Name, out var template) || template.Profile != candidate.Profile)
                throw RewriteVerifier.Invalid("The template and dispatch profile identities differ.");
            string profile = "Profile" + index;
            fields.AppendLine($"    private static readonly SqlProfile {profile} = {StaticTemplateEmitter.Profile(template.Profile)};");
            fields.AppendLine($"    private static readonly CompiledQuery<Args,int> Plan{index} = new(");
            fields.AppendLine($"        {StaticTemplateEmitter.ScalarInt32(template, profile)}, Validate, static s => new Factory(s));");
            dispatch.AppendLine($"        if (actual == {profile}) return Plan{index}.First(session.Session, default);");
            index++;
        }
        var source = $$"""
            #nullable enable
            using global::Korda.Orm;
            using global::Korda.Orm.Execution;
            namespace Korda.Orm.Generated;
            internal static class {{className}}
            {
                private readonly struct Args { }
                private static void Validate(in Args args) { }
                private sealed class Factory(ProviderServices services) : CompiledArgumentFactory<Args>(services)
                {
                    public override void Validate(in Args args) { }
                    protected override void Add(in ParameterTarget target, in Args args) { }
                }
            {{fields}}
                {{constructionHelper}}
                internal static int Run((OrmSession Session, SqlProfile Profile) session)
                {
                    var actual = session.Profile;
            {{dispatch}}
                    return QueryExecutionExtensions.First(Sql.Select(Sql.{{atom.TargetMethod.Name}}()), session.Session);
                }
            }
            """;
        var replacement = original.WithExpression(ReplaceCallee(original.Expression, qualified + ".Run"))
            .WithArgumentList(original.ArgumentList.ReplaceNode(sessionArgument, sessionArgument.WithExpression(argument)));
        output = new(original, replacement, className + ".g.cs", source);
        missReason = null;
        return true;
    }

    // Keep subsequent arguments and statements on their original lines, including implicit
    // CallerLineNumber values inside the retained session expression.
    private static ExpressionSyntax ReplaceCallee(ExpressionSyntax original, string expression)
    {
        var lines = original.GetLocation().GetLineSpan();
        var padding = Enumerable.Repeat(SyntaxFactory.LineFeed, lines.EndLinePosition.Line - lines.StartLinePosition.Line);
        return SyntaxFactory.ParseExpression(expression).WithLeadingTrivia(original.GetLeadingTrivia())
            .WithTrailingTrivia(padding.Concat(original.GetTrailingTrivia()));
    }
}
