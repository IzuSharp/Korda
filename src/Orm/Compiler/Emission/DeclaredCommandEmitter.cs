using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class DeclaredCommandEmitter
{
    internal static (IReadOnlyList<TextChange> Edits, string Helpers, string Replay) Build(CompiledSitePlan site,
        DeclaredCommandPlan command, CaptureReplayPlan replay, string owner)
    {
        const string orm = "global::Korda.Orm.";
        if (command.Raw is { } raw)
        {
            if (!site.Captures.IsEmpty || !command.Operands.IsEmpty || raw.Call.Syntax is not InvocationExpressionSyntax origin ||
                raw.Call.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != raw.Binding.DocumentationId ||
                command.Constructor.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != command.Binding.DocumentationId ||
                !replay.ReplayRecipeIds.SequenceEqual(["Korda.Orm.Sql.Raw", "Korda.Orm.SqlFragment.AsCommand"]))
                throw RewriteVerifier.Invalid("Invalid raw command replay.");
            string text = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(command.Text, quote: true);
            string permission = raw.AllowAllRows ? "true" : "false";
            string rawHelpers = $$"""
                    internal readonly struct Args({{orm}}SqlProfile profile)
                    {
                        internal readonly {{orm}}SqlProfile Profile = profile;
                        internal Args AsCommand(bool allowAllRows = false) => this;
                    }
                    internal static Args Raw({{orm}}SqlProfile profile, string text) => new(profile);
                """;
            return ([new(origin.Expression.Span, owner + ".Raw")], rawHelpers,
                $"{orm}Sql.Raw(field.Profile, {text}).AsCommand({permission})");
        }
        if (command.Constructor.Syntax is not InvocationExpressionSyntax syntax || command.Binding.ReplayRecipeId != "Korda.Orm.Sql.Command" ||
            command.Constructor.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != command.Binding.DocumentationId ||
            !replay.ReplayRecipeIds.SequenceEqual(command.Operands.SelectMany(o => o.ReplayRecipes()).Append(command.Binding.ReplayRecipeId)))
            throw RewriteVerifier.Invalid("Invalid declared-command replay.");
        var emitter = new ScalarExpressionEmitter(site, owner);
        var groups = command.Operands.Select(o => emitter.Emit(o.Field, root: false)).ToArray();
        var slots = groups.SelectMany((g, i) => g.Ordinals.Select(o => (Input: i, Ordinal: o))).OrderBy(slot => slot.Ordinal).ToArray();
        if (!slots.Select(s => s.Ordinal).SequenceEqual(Enumerable.Range(0, site.Captures.Length)))
            throw RewriteVerifier.Invalid("The declared SQL fields do not own all frozen captures.");
        var sqlParameters = command.Constructor.TargetMethod.Parameters;
        int paramsStart = sqlParameters.Length - 3;
        string Name(int index) => index < paramsStart ? sqlParameters[index + 2].Name :
            index == paramsStart ? sqlParameters[^1].Name : "part" + index;
        var inputs = new List<string> { orm + "SqlProfile profile", "string text" };
        inputs.AddRange(groups.Select((g, i) => g.Type + " " + Name(i)));
        var wrappers = new List<string>();
        var edits = emitter.Edits.ToList();
        var replayArgs = new List<string> { "field.Profile", Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(command.Text, true) };
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            if (command.Operands[i].Part is not { } part) { replayArgs.Add(group.Replay); continue; }
            if (part.Call.Syntax is not InvocationExpressionSyntax wrap || part.Binding.ReplayRecipeId != "Korda.Orm.SqlTemplatePart.From" ||
                part.Call.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != part.Binding.DocumentationId)
                throw RewriteVerifier.Invalid("Invalid SQL template field witness.");
            string helper = "Part" + i;
            edits.Add(new(wrap.Expression.Span, owner + "." + helper));
            wrappers.Add($"internal static {group.Type} {helper}({group.Type} field) => field;");
            replayArgs.Add(orm + "SqlTemplatePart.From(" + group.Replay + ")");
        }
        var parameters = slots.Select(s => orm + "CapturedParameter<" + ScalarValueType.Of(site.Captures[s.Ordinal].Descriptor).Keyword + "> c" + s.Ordinal);
        var members = slots.Select(s => $"internal readonly {orm}CapturedParameter<{ScalarValueType.Of(site.Captures[s.Ordinal].Descriptor).Keyword}> C{s.Ordinal} = c{s.Ordinal};");
        var values = slots.Select(s => Name(s.Input) + ".C" + s.Ordinal);
        string helpers = emitter.Helpers + $$"""
                internal readonly struct Args({{string.Join(", ", new[] { orm + "SqlProfile profile" }.Concat(parameters))}})
                {
                    internal readonly {{orm}}SqlProfile Profile = profile;
                    {{string.Join("\n", members)}}
                }
                {{string.Join("\n", wrappers)}}
                internal static Args Command({{string.Join(", ", inputs)}}) =>
                    new({{string.Join(", ", new[] { "profile" }.Concat(values))}});
            """;
        edits.Add(new(syntax.Expression.Span, owner + ".Command"));
        return (edits, helpers, $"{orm}Sql.Command({string.Join(", ", replayArgs)})");
    }
}
