using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SchemaCommandEmitter
{
    internal static (IReadOnlyList<TextChange> Edits, string Helpers, string Replay) Build(SchemaCommand command,
        CaptureReplayPlan replay, string owner)
    {
        const string orm = "global::Korda.Orm.";
        if (!replay.ReplayRecipeIds.SequenceEqual(command.Recipes))
            throw RewriteVerifier.Invalid("The mutation lacks a verified replay recipe.");
        var target = (InvocationExpressionSyntax)command.Target.Syntax;
        var clause = (InvocationExpressionSyntax)command.Clause.Syntax;
        var edits = new List<TextChange> { new(target.Expression.Span, owner + ".Target") };
        bool insert = command.Predicate is null;
        string name = insert ? "Defaults" : "Filter";
        bool extension = clause.Expression is MemberAccessExpressionSyntax member && member.Expression.Span == target.Span;
        if (extension)
        {
            edits.Add(new(new TextSpan(target.SpanStart, 0), owner + "." + name + "("));
            edits.Add(new(TextSpan.FromBounds(target.Span.End, clause.ArgumentList.OpenParenToken.Span.End), insert ? "" : ","));
        }
        else edits.Add(new(clause.Expression.Span, owner + "." + name));
        if (command.Predicate is { } test)
            edits.Add(new(test.Syntax.Span, command.PredicateRecipe switch
            {
                "Korda.Orm.Sql.True" => "true", "Korda.Orm.Sql.False" => "false", "Korda.Orm.Sql.Unknown" => "(bool?)null",
                _ => throw RewriteVerifier.Invalid("Unknown mutation predicate.")
            }));
        string body = insert ? "Defaults(Args command)" : "Filter(Args command, bool? predicate)";
        string helpers = $$"""
                internal readonly struct Args({{orm}}Table table) { internal readonly {{orm}}Table Table = table; }
                internal static Args Target({{orm}}Table target) => new(target);
                internal static Args {{body}} => command;
            """;
        string frozen = insert ? $"{orm}DmlOperations.DefaultValues({orm}Sql.InsertInto(field.Table))" :
            $"{orm}DmlOperations.Where({orm}Sql.DeleteFrom(field.Table), global::{command.PredicateRecipe}())";
        return (edits, helpers, frozen);
    }
}
