using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SchemaProjectionEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers, string Replay) Build(SchemaProjection schema,
        CaptureReplayPlan replay, string owner, string row)
    {
        if (schema.Select.Syntax is not InvocationExpressionSyntax select || schema.From.Syntax is not InvocationExpressionSyntax from ||
            schema.SelectBinding.ReplayRecipeId != "Korda.Orm.Sql.Select" || schema.FromBinding.ReplayRecipeId != "Korda.Orm.QueryOperations.From" ||
            !replay.ReplayRecipeIds.SequenceEqual([schema.SelectBinding.ReplayRecipeId, schema.FromBinding.ReplayRecipeId]))
            throw RewriteVerifier.Invalid("The schema projection has no verified SELECT/FROM replay.");
        var edits = new List<TextChange> { new(select.Expression.Span, owner + ".Project") };
        if (from.ArgumentList.Arguments.Count == 1 && from.Expression is MemberAccessExpressionSyntax method)
        {
            edits.Add(new(new TextSpan(method.Expression.SpanStart, 0), owner + ".From("));
            edits.Add(new(TextSpan.FromBounds(method.Expression.Span.End, from.ArgumentList.OpenParenToken.Span.End), ","));
        }
        else edits.Add(new(from.Expression.Span, owner + ".From"));
        string field = $"{Orm}Field<{row}>";
        string helpers = $$"""
                internal readonly struct Args({{field}} field, {{Orm}}TableLike table)
                {
                    internal readonly {{field}} Field = field;
                    internal readonly {{Orm}}TableLike Table = table;
                }
                internal static {{field}} Project({{field}} field) => field;
                internal static Args From({{field}} query, {{Orm}}TableLike table) => new(query, table);
            """;
        return (edits, helpers, $"{Orm}QueryOperations.From({Orm}Sql.Select(field.Field), field.Table)");
    }
}
