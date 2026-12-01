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
    private static string WindowReplay(CSharpCompilation compilation, InvocationExpressionSyntax query,
        ExplicitScalarBinding binding, BoundWindow window)
    {
        string input = "__kordaWindow";
        var model = compilation.GetSemanticModel(query.SyntaxTree);
        while (model.LookupSymbols(query.SpanStart, name: input).Length != 0) input += "_";
        var source = SourceText.From(query.ToString());
        var edits = binding.Handles.Select((handle, index) =>
        {
            int slot = window.Inputs[index];
            if (!query.Span.Contains(handle.Syntax.Span) || !SymbolEqualityComparer.Default.Equals(handle.Local, window.Parameters[slot].Local))
                throw RewriteVerifier.Invalid("The window replay references a different parameter declaration.");
            return new TextChange(new(handle.Syntax.SpanStart - query.SpanStart, handle.Syntax.Span.Length), input + ".H" + slot);
        });
        return "static " + input + " => " + source.WithChanges(edits);
    }

    private static (string Snapshots, string Origin) WindowTypes(BoundWindow window, string row)
    {
        var types = window.Parameters.Select(p => p.Type.SourceKeyword(p.Carrier)).ToArray();
        var snapshots = new StringBuilder("internal readonly struct Args(");
        snapshots.AppendJoin(", ", types.Select((type, i) => $"{Orm}CapturedParameter<{type}> c{i}"));
        snapshots.AppendLine(") {");
        foreach (var (type, i) in types.Select((t, i) => (t, i)))
            snapshots.AppendLine($"        internal readonly {Orm}CapturedParameter<{type}> C{i} = c{i};");
        snapshots.AppendLine("    }");
        string callback = $"global::System.Func<WindowHandles, {Orm}Query<{row}>>";
        string handles = string.Join(", ", types.Select((type, i) => $"{Orm}Param<{type}> H{i}"));
        string reads = string.Join(", ", window.Inputs.Select((slot, i) => $"{Orm}Param<{types[slot]}> handle{i}"));
        string firstReads = string.Join(", ", types.Select((_, i) => "handle" + window.Inputs.IndexOf(i)));
        return (snapshots.ToString(), $$"""
            internal readonly record struct WindowHandles({{handles}});
            internal readonly record struct WindowSource(WindowHandles Handles, {{callback}} Replay);
            internal static WindowSource Handles({{reads}}, {{callback}} replay) => new(new({{firstReads}}), replay);
            """);
    }

    private static string BindWindow(int profile, RenderedPlan template, BoundaryLayout layout, int inputs)
    {
        // The ordinary Bind reads each physical occurrence and applies its constraints
        // before advancing to the next. Preserve the first missing/invalid input.
        var source = new StringBuilder($"private static Args BindWindow{profile}(WindowSource source, {Orm}ParameterValues values) {{\n");
        var seen = new HashSet<int>();
        foreach (var occurrence in template.Parameters)
        {
            int input = layout.OccurrenceTokenMap[occurrence.Ordinal].SourceId;
            if (seen.Add(input)) source.AppendLine($"        var c{input} = values.GetCaptured(source.Handles.H{input});");
            source.AppendLine($"        {Orm}ParameterCapture.Validate(in c{input}, Template{profile}.Parameters[{occurrence.Ordinal}]);");
        }
        if (seen.Count != inputs) throw RewriteVerifier.Invalid("An explicit window handle has no physical occurrence.");
        source.AppendLine("        return new(" + string.Join(", ", Enumerable.Range(0, inputs).Select(i => "c" + i)) + ");\n    }");
        return source.ToString();
    }
}
