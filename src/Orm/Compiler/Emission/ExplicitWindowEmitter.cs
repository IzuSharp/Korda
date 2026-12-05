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
        ExplicitScalarBinding binding, BoundHandles window)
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
        edits = edits.Concat(window.Declarations.Select((read, i) => new TextChange(
            new(read.Syntax.SpanStart - query.SpanStart, read.Syntax.Span.Length), input + ".D" + i)));
        if (window.Raw is { } raw)
        {
            var span = raw.Argument.Value.Syntax.Span;
            edits = edits.Append(new(new(span.Start - query.SpanStart, span.Length),
                $"global::Korda.Orm.Compilation.CompiledSqlValues.FromCaptured({input}.Raw)"));
        }
        edits = edits.Concat(window.ValueCalls.Select((value, i) => new TextChange(
            new(value.Call.Syntax.SpanStart - query.SpanStart, value.Call.Syntax.Span.Length),
            $"global::Korda.Orm.Compilation.CompiledSqlValues.FromCaptured({input}.V{i})")));
        return "static " + input + " => " + source.WithChanges(edits.OrderBy(edit => edit.Span.Start));
    }

    private static (string Snapshots, string Origin) WindowTypes(ExplicitScalarBinding binding, BoundHandles window, string row)
    {
        var types = window.Parameters.Select(p => p.SourceType).ToArray();
        var raw = window.Raw;
        var rawKeyword = raw?.Carrier.SourceKeyword(raw.Argument.Parameter!.Type);
        string[] tokens = [.. window.Captures.Select(c => c.Carrier.SourceKeyword(c.Argument.Parameter!.Type)), .. types];
        var snapshots = new StringBuilder("internal readonly struct Args(");
        snapshots.AppendJoin(", ", tokens.Select((type, i) => $"{Orm}CapturedParameter<{type}> c{i}"));
        snapshots.AppendLine(") {");
        foreach (var (type, i) in tokens.Select((t, i) => (t, i)))
            snapshots.AppendLine($"        internal readonly {Orm}CapturedParameter<{type}> C{i} = c{i};");
        snapshots.AppendLine("    }");
        string statementType = window switch
        {
            BoundMutationHandles => Orm + "Mutation",
            BoundWindow { Body: ReturningMutation<object> } => $"{Orm}ReturningMutation<{row}>",
            _ => $"{Orm}Query<{row}>"
        };
        string callback = $"global::System.Func<WindowHandles, {statementType}>";
        var handles = types.Select((type, i) => $"{Orm}Param<{type}> H{i}").ToList();
        var reads = window.Inputs.Select((slot, i) => (Start: binding.Handles[i].Syntax.SpanStart, Text: $"{Orm}Param<{types[slot]}> handle{i}")).ToList();
        var firstReads = types.Select((_, i) => "handle" + window.Inputs.IndexOf(i)).ToList();
        foreach (var (read, i) in window.Declarations.Select((value, index) => (value, index)))
        {
            string type = read.Local.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            handles.Add($"{type} D{i}");
            reads.Add((read.Syntax.SpanStart, $"{type} declared{i}"));
            firstReads.Add($"declared{i}");
        }
        if (raw is not null)
        {
            handles.Add($"{Orm}CapturedParameter<{rawKeyword}> Raw");
            reads.Add((raw.Argument.Value.Syntax.SpanStart, rawKeyword + " raw"));
            string member = raw.Descriptor == SqlTypes.NullableText.Descriptor ? nameof(SqlTypes.NullableText) : raw.Carrier.Member;
            firstReads.Add($"{Orm}ParameterCapture.Capture({Orm}SqlTypes.{member}, raw)");
        }
        foreach (var (value, i) in window.ValueCalls.Select((v, i) => (v, i)))
        {
            string keyword = value.Carrier.SourceKeyword(value.Argument.Parameter!.Type);
            string tokenType = $"{Orm}CapturedParameter<{keyword}>";
            handles.Add($"{tokenType} V{i}");
            reads.Add((value.Call.Syntax.SpanStart, $"{tokenType} value{i}"));
            firstReads.Add($"value{i}");
            snapshots.AppendLine($"    internal static {tokenType} Capture{i}({keyword} value, {Orm}SqlType<{keyword}> type) => {Orm}ParameterCapture.Capture(type, value);");
        }
        string inputFields = string.Join(", ", handles);
        string originalArguments = string.Join(", ", reads.OrderBy(read => read.Start).Select(read => read.Text));
        string retained = string.Join(", ", firstReads);
        return (snapshots.ToString(), $$"""
            internal readonly record struct WindowHandles({{inputFields}});
            internal readonly record struct WindowSource(WindowHandles Handles, {{callback}} Replay);
            internal static WindowSource Handles({{originalArguments}}, {{callback}} replay) => new(new({{retained}}), replay);
            """);
    }

    private static string BindWindow(int profile, RenderedPlan template, BoundaryLayout layout, int inputs, bool usesValueCalls)
    {
        // The ordinary Bind reads each physical occurrence and applies its constraints
        // before advancing to the next. Preserve the first missing/invalid input.
        var source = new StringBuilder($"private static Args BindWindow{profile}(WindowSource source, {Orm}ParameterValues values) {{\n");
        var seen = new HashSet<int>();
        foreach (var occurrence in template.Parameters)
        {
            var token = layout.OccurrenceTokenMap[occurrence.Ordinal];
            int input = token.LogicalSlot;
            if (seen.Add(input)) source.AppendLine(token.SourceKind == TokenSourceKind.CaptureSlot
                ? $"        var c{input} = source.Handles.{(usesValueCalls ? "V" + token.SourceId : "Raw")};"
                : $"        var c{input} = values.GetCaptured(source.Handles.H{token.SourceId});");
            source.AppendLine($"        {Orm}ParameterCapture.Validate(in c{input}, Template{profile}.Parameters[{occurrence.Ordinal}]);");
        }
        if (seen.Count != inputs) throw RewriteVerifier.Invalid("An explicit window handle has no physical occurrence.");
        source.AppendLine("        return new(" + string.Join(", ", Enumerable.Range(0, inputs).Select(i => "c" + i)) + ");\n    }");
        return source.ToString();
    }
}
