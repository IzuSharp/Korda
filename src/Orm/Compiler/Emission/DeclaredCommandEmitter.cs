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
        if (command.Constructor.Syntax is not InvocationExpressionSyntax syntax || command.Binding.ReplayRecipeId != "Korda.Orm.Sql.Command" ||
            command.Constructor.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != command.Binding.DocumentationId ||
            !replay.ReplayRecipeIds.SequenceEqual(command.Fields.SelectMany(f => f.ReplayRecipes()).Append(command.Binding.ReplayRecipeId)))
            throw RewriteVerifier.Invalid("Invalid declared-command replay.");
        var emitter = new ScalarExpressionEmitter(site, owner);
        var groups = command.Fields.Select(field => emitter.Emit(field, root: false)).ToArray();
        var slots = groups.SelectMany((g, i) => g.Ordinals.Select(o => (Input: i, Ordinal: o))).OrderBy(slot => slot.Ordinal).ToArray();
        if (!slots.Select(s => s.Ordinal).SequenceEqual(Enumerable.Range(0, site.Captures.Length)))
            throw RewriteVerifier.Invalid("The declared SQL fields do not own all frozen captures.");
        string Name(int index) => index switch { 0 => "firstBinding", 1 => "remainingBindings", _ => "part" + index };
        string inputs = string.Join(", ", groups.Select((g, i) => g.Type + " " + Name(i)));
        var parameters = slots.Select(s => orm + "CapturedParameter<" + ScalarValueType.Of(site.Captures[s.Ordinal].Descriptor).Keyword + "> c" + s.Ordinal);
        var members = slots.Select(s => $"internal readonly {orm}CapturedParameter<{ScalarValueType.Of(site.Captures[s.Ordinal].Descriptor).Keyword}> C{s.Ordinal} = c{s.Ordinal};");
        var values = slots.Select(s => Name(s.Input) + ".C" + s.Ordinal);
        string helpers = emitter.Helpers + $$"""
                internal readonly struct Args({{string.Join(", ", new[] { orm + "SqlProfile profile" }.Concat(parameters))}})
                {
                    internal readonly {{orm}}SqlProfile Profile = profile;
                    {{string.Join("\n", members)}}
                }
                internal static Args Command({{orm}}SqlProfile profile, string text, {{inputs}}) =>
                    new({{string.Join(", ", new[] { "profile" }.Concat(values))}});
            """;
        var edits = emitter.Edits.Append(new TextChange(syntax.Expression.Span, owner + ".Command")).ToArray();
        string text = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(command.Text, quote: true);
        return (edits, helpers, $"{orm}Sql.Command(field.Profile, {text}, {string.Join(", ", groups.Select(g => g.Replay))})");
    }
}
