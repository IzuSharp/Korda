using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SchemaProjectionEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers, string Replay) Build(SchemaProjection schema,
        CaptureReplayPlan replay, string owner, ResultShape shape)
    {
        if (schema.Select.Syntax is not InvocationExpressionSyntax select || schema.From.Syntax is not InvocationExpressionSyntax from ||
            !SchemaProjection.KnownSelect(schema.SelectBinding) || schema.FromBinding.ReplayRecipeId != "Korda.Orm.QueryOperations.From" ||
            !replay.ReplayRecipeIds.SequenceEqual([schema.SelectBinding.ReplayRecipeId!, schema.FromBinding.ReplayRecipeId]))
            throw RewriteVerifier.Invalid("The schema projection has no verified SELECT/FROM replay.");
        var edits = new List<TextChange> { new(select.Expression.Span, owner + ".Project") };
        if (from.ArgumentList.Arguments.Count == 1 && from.Expression is MemberAccessExpressionSyntax method)
        {
            edits.Add(new(new TextSpan(method.Expression.SpanStart, 0), owner + ".From("));
            edits.Add(new(TextSpan.FromBounds(method.Expression.Span.End, from.ArgumentList.OpenParenToken.Span.End), ","));
        }
        else edits.Add(new(from.Expression.Span, owner + ".From"));
        var parameters = schema.Select.TargetMethod.Parameters;
        if (parameters.Length != shape.Columns.Length || parameters.Length != schema.Fields.Length)
            throw RewriteVerifier.Invalid("The fixed SELECT arguments differ from the projected columns.");
        var columns = shape.Columns.Select((column, i) =>
            (Type: $"{Orm}Field<{StaticTemplateEmitter.FieldType(column.Type)}>", Parameter: "@" + parameters[i].Name, Member: $"C{i}")).ToArray();
        string signature = string.Join(", ", columns.Select(c => $"{c.Type} {c.Parameter}"));
        string values = string.Join(", ", columns.Select(c => c.Parameter));
        string members = string.Join("\n", columns.Select(c => $"internal readonly {c.Type} {c.Member} = {c.Parameter};"));
        string reads = string.Join(", ", columns.Select(c => $"field.Fields.{c.Member}"));
        string helpers = $$"""
                internal readonly struct Columns({{signature}})
                {
                    {{members}}
                }
                internal readonly struct Args(Columns fields, {{Orm}}TableLike table)
                {
                    internal readonly Columns Fields = fields;
                    internal readonly {{Orm}}TableLike Table = table;
                }
                internal static Columns Project({{signature}}) => new({{values}});
                internal static Args From(Columns query, {{Orm}}TableLike table) => new(query, table);
            """;
        return (edits, helpers, $"{Orm}QueryOperations.From(global::{schema.SelectBinding.ReplayRecipeId}({reads}), field.Table)");
    }
}
