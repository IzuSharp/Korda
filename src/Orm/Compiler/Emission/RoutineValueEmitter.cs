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
        var tokens = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaRoutine";
        while (tokens.Contains(state)) state += "_";
        var fields = new List<string>();
        var parameters = new List<string>();
        var assignments = new List<string>();
        var arguments = new List<(int Position, string Text)>();
        var replacements = new Dictionary<ExpressionSyntax, ExpressionSyntax>();
        foreach (var slot in input.Slots)
        {
            var capture = site.Captures[slot.Ordinal];
            var operation = input.RoutineValues[slot.Ordinal];
            var scalar = ScalarValueType.Find(capture.ValueType) ?? DocumentScalar.Find(capture.ValueType);
            if (capture.Descriptor != slot.Descriptor || capture.Operation.SourceSpan != operation.Syntax.Span ||
                !ReferenceEquals(slot.Argument.Value, capture.Expression) || scalar is null)
                throw RewriteVerifier.Invalid("The typed routine argument no longer matches its original value capture.");
            string carrier = ScalarValueType.CaptureKeyword(capture);
            string declaration = DocumentScalar.IsDocument(scalar) ? $"{Orm}Sql.GetDataType<{carrier}>()" :
                Orm + "SqlTypes." + scalar.DescriptorMember(capture.Descriptor);
            string parameter = "value" + slot.Ordinal, field = "C" + slot.Ordinal;
            string raw = RuntimeValuePlanner.SourceExpression(slot.Argument).ToString();
            fields.Add($"internal readonly {Orm}CapturedParameter<{carrier}> {field};");
            parameters.Add($"{Orm}CapturedParameter<{carrier}> {parameter}");
            assignments.Add($"{field} = {parameter};");
            var sourceArguments = operation.Arguments;
            bool rawArgument = slot.TypeSource is StructuralInputType.RoutineComparison or StructuralInputType.RoutineColumnComparison or StructuralInputType.UpdateAssignment;
            string snapshot = rawArgument || sourceArguments.Length == 1
                ? $"{Orm}ParameterCapture.Capture({declaration}, {raw})"
                : $"{Orm}ParameterCapture.Capture<{carrier}>({string.Join(", ", sourceArguments.Select(argument =>
                    (argument.Parameter!.Ordinal == capture.ParameterOrdinal ? "value: " : "type: ") +
                    RuntimeValuePlanner.SourceExpression(argument).ToString()))})";
            var target = rawArgument ? RuntimeValuePlanner.SourceExpression(slot.Argument) : (ExpressionSyntax)operation.Syntax;
            arguments.Add((target.SpanStart, $"{parameter}: {snapshot}"));
            var frozen = SyntaxFactory.ParseExpression($"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.{field})");
            replacements.Add(target, frozen);
        }
        foreach (var group in input.SurroundingTables.GroupBy(read => read.Local, SymbolEqualityComparer.Default))
        {
            var first = group.MinBy(read => read.Syntax.SpanStart)!;
            string field = "Source" + fields.Count;
            string type = first.Local.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(StructuralInputEmitter.TypeName);
            fields.Add($"internal readonly {type} {field};");
            parameters.Add($"{type} {field}");
            assignments.Add($"this.{field} = {field};");
            arguments.Add((first.Syntax.SpanStart, $"{field}: {first.Syntax}"));
            foreach (var read in group)
                replacements.Add((ExpressionSyntax)read.Syntax, SyntaxFactory.ParseExpression($"{state}.{field}"));
        }
        string resultType = input.Query is ReturningMutation<object> ? $"{Orm}ReturningMutation<{row}>" : $"{Orm}Query<{row}>";
        string callback = $"global::System.Func<Args, {resultType}>";
        var replay = query.ReplaceNodes(replacements.Keys, (original, _) => replacements[original]);
        parameters.Add(callback + " replay");
        arguments.Add((int.MaxValue, $"replay: static {state} => {replay}"));
        fields.Add($"private readonly {callback} replay;");
        if (input.RelationCount == 0)
            fields.Add($"internal {resultType} Replay() => replay(this);");
        else
        {
            const string captureType = Orm + "Execution.CompiledRelationCapture";
            int before = input.RelationsBeforeRoutineValue, after = input.RelationCount - before;
            fields.Add($"private readonly {captureType} ids;");
            if (before == 0)
                assignments.Add($"ids = new({after});");
            else
            {
                parameters.Add($"{captureType} prefix");
                arguments.Add((int.MinValue, $"prefix: new {captureType}({before})"));
                assignments.Add("ids = prefix;");
            }
            if (before > 0 && after > 0)
            {
                fields.Add($"private readonly {captureType} following;");
                assignments.Add($"following = new({after});");
                fields.Add($"internal {resultType} Replay() => ids.ReplayWithFollowing(following, this, replay);");
            }
            else
                fields.Add($"internal {resultType} Replay() => ids.Replay(this, replay);");
        }
        assignments.Add("this.replay = replay;");
        string helpers = "internal readonly struct Args {\n" + string.Join("\n", fields) + "\ninternal Args(" +
            string.Join(", ", parameters) + ") {\n" + string.Join("\n", assignments) + "\n}\n}";
        return ([new(query.Span, $"new {owner}.Args({string.Join(", ", arguments.OrderBy(a => a.Position).Select(a => a.Text))})")], helpers, "field.Replay()");
    }
}
