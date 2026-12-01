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
        var source = command.Fragment?.Call ?? command.Constructor;
        var sourceBinding = command.Fragment?.Binding ?? command.Binding;
        if (source.Syntax is not InvocationExpressionSyntax syntax ||
            sourceBinding.ReplayRecipeId is not ("Korda.Orm.Sql.Raw" or "Korda.Orm.Sql.Fragment" or "Korda.Orm.Sql.Command") ||
            source.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != sourceBinding.DocumentationId ||
            command.Constructor.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != command.Binding.DocumentationId ||
            command.Fragment is not null && command.Binding.ReplayRecipeId != "Korda.Orm.SqlFragment.AsCommand" ||
            !replay.ReplayRecipeIds.SequenceEqual(command.ReplayRecipes()))
            throw RewriteVerifier.Invalid("Invalid declared-command replay.");
        var emitter = new ScalarExpressionEmitter(site, owner);
        var groups = command.Operands.Select(o => emitter.Emit(o.Expression, root: false)).ToArray();
        var slots = groups.SelectMany((g, i) => g.Ordinals.Select(o => (Input: i, Ordinal: o))).OrderBy(slot => slot.Ordinal).ToArray();
        if (!slots.Select(s => s.Ordinal).SequenceEqual(Enumerable.Range(0, site.Captures.Length)))
            throw RewriteVerifier.Invalid("The declared SQL fields do not own all frozen captures.");
        var sqlParameters = source.TargetMethod.Parameters;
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
            string parameter = part.Call.TargetMethod.Parameters[0].Name;
            wrappers.Add($"internal static {group.Type} {helper}({group.Type} {parameter}) => {parameter};");
            replayArgs.Add(orm + "SqlTemplatePart.From(" + group.Replay + ")");
        }
        var parameters = slots.Select(s => orm + "CapturedParameter<" + ScalarValueType.Of(site.Captures[s.Ordinal].Descriptor).Keyword + "> c" + s.Ordinal);
        var members = slots.Select(s => $"internal readonly {orm}CapturedParameter<{ScalarValueType.Of(site.Captures[s.Ordinal].Descriptor).Keyword}> C{s.Ordinal} = c{s.Ordinal};");
        var values = slots.Select(s => Name(s.Input) + ".C" + s.Ordinal);
        string method = source.TargetMethod.Name;
        string finalize = command.Fragment is null ? "" : "internal Args AsCommand(bool allowAllRows = false) => this;";
        string replayCall = $"{orm}Sql.{method}({string.Join(", ", replayArgs)})";
        if (command.Fragment is { } fragment) replayCall += fragment.AllowAllRows ? ".AsCommand(true)" : ".AsCommand(false)";
        string helpers = emitter.Helpers + $$"""
                internal readonly struct Args({{string.Join(", ", new[] { orm + "SqlProfile profile" }.Concat(parameters))}})
                {
                    internal readonly {{orm}}SqlProfile Profile = profile;
                    {{string.Join("\n", members)}}
                    {{finalize}}
                }
                {{string.Join("\n", wrappers)}}
                internal static Args {{method}}({{string.Join(", ", inputs)}}) =>
                    new({{string.Join(", ", new[] { "profile" }.Concat(values))}});
            """;
        edits.Add(new(syntax.Expression.Span, owner + "." + method));
        return (edits, helpers, replayCall);
    }
}
