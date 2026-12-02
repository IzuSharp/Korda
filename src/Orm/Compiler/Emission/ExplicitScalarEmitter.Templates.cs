using System.Text;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static partial class ExplicitScalarEmitter
{
    private static string RetainedRenderMethods(RetainedTemplate source, string row, string templateType,
        string handleType, int profileCount, DispatchInstrumentation metrics)
    {
        var uses = new StringBuilder();
        var constructors = new StringBuilder();
        for (int i = 0; i < profileCount; i++)
        {
            uses.AppendLine($"        if (template.Profile == Profile{i} && template.Id == Template{i}.Id) {{ {metrics.Hit} return new(handle, {i}, null); }}");
            if (source.FirstUse)
                constructors.AppendLine($"        if (profile == Profile{i}) return Restore(Template{i}, handle, profile);");
        }
        string initialize = source.FirstUse ? $$"""
            internal static {{templateType}} Render({{handleType}} handle, {{Orm}}SqlProfile profile)
            {
            {{constructors}}
                return {{Orm}}SqlRenderer.Render({{Orm}}Sql.Select({{Orm}}Sql.Value(handle)), profile);
            }
            private static {{templateType}} Restore({{templateType}} template, {{handleType}} handle, {{Orm}}SqlProfile profile) =>
                {{Orm}}SqlTemplates.FromCompiled<{{row}}>(template.Id, template.Sql, profile,
                    [template.Parameters[0] with { Slot = handle.Id }], template.ListParameters,
                    template.Result, "0.4.0", template.AppliedRuleIds);
            """ : "";
        return $$"""
            {{initialize}}
            internal static Rendered UseTemplate({{templateType}} template, {{handleType}} handle)
            {
            {{uses}}
                {{metrics.Miss}}
                return new(handle, -1, template);
            }
            """;
    }

    private static SiteReplacement IncludeTemplateDeclaration(SiteReplacement replacement, ExplicitScalarBinding binding,
        string owner, string handles)
    {
        if (binding.Retained is not { FirstUse: true } local) return replacement;
        var render = (InvocationExpressionSyntax)binding.Render.Syntax;
        var query = (InvocationExpressionSyntax)binding.Query.Syntax;
        var initializer = render.ReplaceNodes(new ExpressionSyntax[] { render.Expression, query }, (node, _) =>
            SyntaxFactory.ParseExpression(node == query ? owner + ".Handles(" + handles + ")" : owner + ".Render").WithTriviaFrom(node));
        return replacement with
        {
            Local = new(render, initializer, local.DeclaredType, local.DeclaredType,
                TextSpan.FromBounds(local.DeclaredType.SpanStart, replacement.Original.Span.End))
        };
    }
}
