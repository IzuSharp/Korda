using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class RoutineValueEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, CompiledSitePlan site, string owner, string row)
    {
        var query = (ExpressionSyntax)input.Root.Syntax;
        var tokens = query.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaRoutine";
        while (tokens.Contains(state)) state += "_";
        var fields = new List<string>();
        var parameters = new List<string>();
        var assignments = new List<string>();
        var arguments = new List<string>();
        var replacements = new Dictionary<ExpressionSyntax, ExpressionSyntax>();
        foreach (var slot in input.Slots)
        {
            var capture = site.Captures[slot.Ordinal];
            var operation = input.RoutineValues[slot.Ordinal];
            if (capture.Descriptor != slot.Descriptor || capture.Operation.SourceSpan != operation.Syntax.Span ||
                !ReferenceEquals(slot.Argument.Value, capture.Expression) || ScalarValueType.Find(capture.ValueType) is not { } scalar)
                throw RewriteVerifier.Invalid("The typed routine argument no longer matches its original value capture.");
            string member = scalar.DescriptorMember(capture.Descriptor);
            string carrier = ScalarValueType.CaptureKeyword(capture);
            string parameter = "value" + slot.Ordinal, field = "C" + slot.Ordinal;
            string raw = RuntimeValuePlanner.SourceExpression(slot.Argument).ToString();
            fields.Add($"internal readonly {Orm}CapturedParameter<{carrier}> {field};");
            parameters.Add($"{Orm}CapturedParameter<{carrier}> {parameter}");
            assignments.Add($"{field} = {parameter};");
            arguments.Add($"{Orm}ParameterCapture.Capture({Orm}SqlTypes.{member}, {raw})");
            replacements.Add((ExpressionSyntax)operation.Syntax,
                SyntaxFactory.ParseExpression($"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.{field})"));
        }
        int tableIndex = 0;
        foreach (var table in input.SurroundingTables.GroupBy(read => read.Local, SymbolEqualityComparer.Default))
        {
            // These locals were proved unchanged throughout their enclosing block.
            string field = "R" + tableIndex++;
            fields.Add($"internal readonly {Orm}Table {field};");
            parameters.Add($"{Orm}Table table{field}");
            arguments.Add(table.First().Syntax.ToString());
            assignments.Add($"{field} = table{field};");
            foreach (var read in table)
                replacements[(ExpressionSyntax)read.Syntax] = SyntaxFactory.ParseExpression($"{state}.{field}");
        }
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        var replay = query.ReplaceNodes(replacements.Keys, (original, _) => replacements[original]);
        parameters.Add(callback + " replay");
        arguments.Add($"static {state} => {replay}");
        fields.Add($"private readonly {callback} replay;");
        fields.Add($"internal {Orm}Query<{row}> Replay() => replay(this);");
        assignments.Add("this.replay = replay;");
        string helpers = "internal readonly struct Args {\n" + string.Join("\n", fields) + "\ninternal Args(" +
            string.Join(", ", parameters) + ") {\n" + string.Join("\n", assignments) + "\n}\n}";
        return ([new(query.Span, $"new {owner}.Args({string.Join(", ", arguments)})")], helpers, "field.Replay()");
    }
}
