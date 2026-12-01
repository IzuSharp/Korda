using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SchemaCommandEmitter
{
    internal static (IReadOnlyList<TextChange> Edits, string Helpers, string Replay) Build(SchemaCommand command,
        CompiledSitePlan plan, CaptureReplayPlan replay, string owner)
    {
        const string orm = "global::Korda.Orm.";
        var returning = plan.SchemaReturning;
        var recipes = returning is null ? command.Recipes : command.Recipes.Add(returning.Binding.ReplayRecipeId!);
        if (!replay.ReplayRecipeIds.SequenceEqual(recipes))
            throw RewriteVerifier.Invalid("The mutation lacks a verified replay recipe.");
        var target = (InvocationExpressionSyntax)command.Target.Syntax;
        var clause = (InvocationExpressionSyntax)command.Clause.Syntax;
        var edits = new List<TextChange> { new(target.Expression.Span, owner + ".Target") };
        bool insert = command.Predicate is null;
        string name = insert ? "Defaults" : "Filter";
        if (returning is not null)
        {
            if (returning.Call.Syntax is not InvocationExpressionSyntax call || returning.Selected == null || command.Comparison != null)
                throw RewriteVerifier.Invalid("Invalid fixed-degree RETURNING proof.");
            ReplaceCallee(call, clause, "Returning", true);
            if (returning.Upcast is { } cast)
                edits.Add(new(TextSpan.FromBounds(cast.OpenParenToken.SpanStart, cast.CloseParenToken.Span.End), ""));
        }
        if (command.Assignment is { } assignment)
        {
            if (plan.Captures is not [var capture] || replay.FrozenCaptures is not [{ SourceId: 0, LogicalSlot: 0 }] ||
                plan.EvaluationGroups is not [var group] || capture.Operation.SourceSpan != assignment.Call.Syntax.Span)
                throw RewriteVerifier.Invalid("The update lacks its original assignment capture.");
            var set = (InvocationExpressionSyntax)assignment.Call.Syntax;
            ReplaceCallee(clause, set, "AllRows", false);
            ReplaceCallee(set, target, "Set", true);
            string type = ScalarValueType.Of(capture.Descriptor).Keyword;
            string field = $"{orm}Field<{type}>";
            string token = $"{orm}CapturedParameter<{type}>";
            string assigned = returning is null ? "Args" : group.Result.GeneratedTypeName;
            string assignmentHelpers = $$"""
                internal readonly struct {{assigned}}({{orm}}Table table, {{field}} column, {{token}} token)
                {
                    internal readonly {{orm}}Table Table = table;
                    internal readonly {{field}} Column = column;
                    internal readonly {{token}} C0 = token;
                }
                internal static {{orm}}Table Target({{orm}}Table target) => target;
                internal static {{assigned}} Set({{orm}}Table command, {{field}} column, {{type}} value) =>
                    new(command, column, {{orm}}ParameterCapture.Capture(column.Type, value));
                internal static {{assigned}} AllRows({{assigned}} command) => command;
            """;
            string receiver = returning is null ? "field" : "field.Mutation";
            string setReplay = $"{orm}DmlOperations.Set({orm}Sql.Update({receiver}.Table), {receiver}.Column, {orm}Compilation.CompiledSqlValues.FromCaptured(in field.C0))";
            string update = $"{orm}DmlOperations.AllRows({setReplay})";
            if (returning is null) return (edits, assignmentHelpers, update);
            return Projected(assignmentHelpers, assigned, update, $"internal readonly {token} C0 = command.C0;");
        }
        ReplaceCallee(clause, target, name, !insert);
        if (command.Comparison is { } comparison)
        {
            if (plan.Captures is not [var capture] || replay.FrozenCaptures is not [{ SourceId: 0, LogicalSlot: 0 }] ||
                plan.EvaluationGroups is not [var group] || capture.Operation.SourceSpan != comparison.Call.Syntax.Span)
                throw RewriteVerifier.Invalid("The column comparison lacks its original argument group.");
            var predicate = (InvocationExpressionSyntax)comparison.Call.Syntax;
            ReplaceCallee(predicate, (ExpressionSyntax)comparison.Field.Syntax, "Compare", true);
            string type = ScalarValueType.Of(capture.Descriptor).Keyword;
            string field = $"{orm}Field<{type}>";
            string token = $"{orm}CapturedParameter<{type}>";
            string result = group.Result.GeneratedTypeName;
            string captureHelpers = $$"""
                internal readonly struct {{result}}({{field}} column, {{token}} token)
                {
                    internal readonly {{field}} Column = column;
                    internal readonly {{token}} C0 = token;
                }
                internal readonly struct Args({{orm}}Table table, {{result}} predicate)
                {
                    internal readonly {{orm}}Table Table = table;
                    internal readonly {{field}} Column = predicate.Column;
                    internal readonly {{token}} C0 = predicate.C0;
                }
                internal static {{orm}}Table Target({{orm}}Table target) => target;
                internal static {{result}} Compare({{field}} left, {{type}} right) => new(left, {{orm}}ParameterCapture.Capture(left.Type, right));
                internal static Args Filter({{orm}}Table command, {{result}} predicate) => new(command, predicate);
            """;
            string compare = $"global::{command.PredicateRecipe}(field.Column, {orm}Compilation.CompiledSqlValues.FromCaptured(in field.C0))";
            return (edits, captureHelpers, $"{orm}DmlOperations.Where({orm}Sql.DeleteFrom(field.Table), {compare})");
        }
        if (command.Predicate is { } test)
            edits.Add(new(test.Syntax.Span, command.PredicateRecipe switch
            {
                "Korda.Orm.Sql.True" => "true", "Korda.Orm.Sql.False" => "false", "Korda.Orm.Sql.Unknown" => "(bool?)null",
                _ => throw RewriteVerifier.Invalid("Unknown mutation predicate.")
            }));
        string table = returning is null ? "field.Table" : "field.Mutation";
        string frozen = insert ? $"{orm}DmlOperations.DefaultValues({orm}Sql.InsertInto({table}))" :
            $"{orm}DmlOperations.Where({orm}Sql.DeleteFrom({table}), global::{command.PredicateRecipe}())";
        if (returning is not null)
        {
            string method = insert ? $"Defaults({orm}Table command)" : $"Filter({orm}Table command, bool? predicate)";
            string getters = $$"""
                internal static {{orm}}Table Target({{orm}}Table target) => target;
                internal static {{orm}}Table {{method}} => command;
            """;
            return Projected(getters, orm + "Table", frozen, "");
        }
        string body = insert ? "Defaults(Args command)" : "Filter(Args command, bool? predicate)";
        string helpers = $$"""
                internal readonly struct Args({{orm}}Table table) { internal readonly {{orm}}Table Table = table; }
                internal static Args Target({{orm}}Table target) => new(target);
                internal static Args {{body}} => command;
            """;
        return (edits, helpers, frozen);

        (IReadOnlyList<TextChange>, string, string) Projected(string prefix, string commandType, string mutation, string capture)
        {
            var fields = plan.ResultShape!.Columns.Select((column, i) =>
                (Type: $"{orm}Field<{StaticTemplateEmitter.FieldType(column.Type)}>", Name: "f" + (i + 1))).ToArray();
            string parameters = string.Join(", ", fields.Select(f => $"{f.Type} {f.Name}"));
            string arguments = string.Join(", ", fields.Select(f => f.Name));
            string members = string.Join("\n", fields.Select(f => $"internal readonly {f.Type} {f.Name}Value = {f.Name};"));
            string read = string.Join(", ", fields.Select(f => $"field.{f.Name}Value"));
            string projected = $$"""
                internal readonly struct Args({{commandType}} command, {{parameters}})
                {
                    internal readonly {{commandType}} Mutation = command;
                    {{members}}
                    {{capture}}
                }
                internal static Args Returning({{commandType}} command, {{parameters}}) => new(command, {{arguments}});
            """;
            return (edits, prefix + "\n" + projected, $"{orm}DmlOperations.ReturningResult({mutation}, {read})");
        }

        void ReplaceCallee(InvocationExpressionSyntax call, ExpressionSyntax receiver, string method, bool hasArgument)
        {
            if (call.Expression is MemberAccessExpressionSyntax member && member.Expression.Span.Contains(receiver.Span))
            {
                edits.Add(new(new TextSpan(member.Expression.SpanStart, 0), owner + "." + method + "("));
                edits.Add(new(TextSpan.FromBounds(member.Expression.Span.End, call.ArgumentList.OpenParenToken.Span.End), hasArgument ? "," : ""));
            }
            else edits.Add(new(call.Expression.Span, owner + "." + method));
        }
    }
}
