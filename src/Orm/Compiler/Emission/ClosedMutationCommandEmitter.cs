using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class ClosedMutationCommandEmitter
{
    internal static (IReadOnlyList<TextChange>, string, string) Build(ClosedMutationCommand command, string qualified, string siteId)
    {
        const string mutation = "global::Korda.Orm.Mutation";
        var locals = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        var declarations = new List<string>();
        var inputs = new List<string>();
        var members = new List<string>();
        var source = command.Call.Syntax.SyntaxTree.GetText();
        var expression = SourceText.From(source.ToString(command.Call.Syntax.Span));
        var replacements = new List<TextChange>();
        // Keep the ordinary builder at the application site for profile misses. A static delegate
        // can use only its explicit snapshot, even if the caller changes a local while opening a session.
        string snapshot = "__korda_args_" + siteId;
        foreach (var read in command.Reads.OrderBy(r => r.Syntax.SpanStart))
        {
            if (!locals.TryGetValue(read.Local, out int index))
            {
                index = locals.Count;
                locals.Add(read.Local, index);
                string type = read.Local.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                    .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
                declarations.Add(type + " arg" + index);
                inputs.Add(read.Syntax.ToString());
                members.Add($"        internal readonly {type} V{index} = arg{index};");
            }
            replacements.Add(new(new(read.Syntax.SpanStart - command.Call.Syntax.SpanStart, read.Syntax.Span.Length), snapshot + ".V" + index));
        }
        string replayType = $"global::System.Func<Args, {mutation}>";
        declarations.Add(replayType + " replay");
        members.Add($"        internal readonly {replayType} Replay = replay;");
        inputs.Add("static " + snapshot + " => " + expression.WithChanges(replacements));
        string args = "new " + qualified + ".Args(" + string.Join(", ", inputs) + ")";
        string helpers = $"    internal readonly struct Args({string.Join(", ", declarations)})\n    {{\n" +
            string.Join("\n", members) + "\n    }";
        return ([new(command.Call.Syntax.Span, args)], helpers, "field.Replay(field)");
    }
}
