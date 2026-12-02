using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class SamplingPairEmitter
{
    private const string Orm = "global::Korda.Orm.";

    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, SamplingInputPair pair,
        InvocationExpressionSyntax repeat, ExpressionSyntax query, string owner, string row)
    {
        if (input.Slots is not [var size, var seed] || seed.Argument.Parameter!.Type.SpecialType != SpecialType.System_Int32)
            throw RewriteVerifier.Invalid("The size and seed must refer to separate typed captures.");
        string type = size.Carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string sizeType = Orm + "SqlTypes." + ScalarValueType.Of(size.Descriptor).Member;
        var names = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
            .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaSample";
        while (names.Contains(state)) state += "_";
        var beginArguments = pair.Size.Arguments.Select(argument =>
            (argument.Parameter!.Ordinal == 0 ? "table: " : "size: ") + RuntimeValuePlanner.SourceExpression(argument));
        string first = $"new {owner}.Sample({string.Join(", ", beginArguments)})";
        string seedSource = RuntimeValuePlanner.SourceExpression(seed.Argument).ToString();
        var arguments = new List<string> { first, seedSource };
        var parameters = new List<string> { "Sample source", "int seed" };
        var fields = new List<string>();
        var assignments = new List<string>();
        var replacements = new Dictionary<TextSpan, string>();
        foreach (var group in input.SurroundingTables.GroupBy(t => t.Local, SymbolEqualityComparer.Default))
        {
            var table = group.First();
            string member = "R" + fields.Count;
            string localType = table.Local.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            arguments.Add(table.Syntax.ToString());
            parameters.Add(localType + " " + member);
            fields.Add("internal readonly " + localType + " " + member + ";");
            assignments.Add("this." + member + " = " + member + ";");
            foreach (var read in group) replacements[read.Syntax.Span] = state + "." + member;
        }
        string ReplayField(int i) => $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{i})";
        replacements[repeat.Span] = $"{Orm}TableSampling.{pair.Size.TargetMethod.Name}({state}.Table, {ReplayField(0)}).Repeatable({ReplayField(1)})";
        var nodes = query.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Where(node => replacements.ContainsKey(node.Span));
        var body = query.ReplaceNodes(nodes, (node, _) => SyntaxFactory.ParseExpression(replacements[node.Span]).WithTriviaFrom(node));
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        arguments.Add($"static {state} => {body}");
        parameters.Add(callback + " replay");
        string helpers = $$"""
            internal readonly struct Sample
            {
                internal readonly {{Orm}}TableLike Table;
                internal readonly {{Orm}}CapturedParameter<{{type}}> Size;
                internal Sample({{Orm}}TableLike table, {{type}} size) { Table = table; Size = {{Orm}}ParameterCapture.Capture({{sizeType}}, size); }
            }
            internal readonly struct Args
            {
                internal readonly {{Orm}}TableLike Table;
                internal readonly {{Orm}}CapturedParameter<{{type}}> C0;
                internal readonly {{Orm}}CapturedParameter<int> C1;
                private readonly {{callback}} replay;
                {{string.Join(" ", fields)}}
                internal Args({{string.Join(", ", parameters)}}) {
                    Table = source.Table; C0 = source.Size; C1 = {{Orm}}ParameterCapture.Capture({{Orm}}SqlTypes.Int32, seed);
                    {{string.Join(" ", assignments)}} this.replay = replay;
                }
                internal {{Orm}}Query<{{row}}> Replay() => replay(this);
            }
            """;
        return ([new(query.Span, $"new {owner}.Args({string.Join(", ", arguments)})")], helpers, "field.Replay()");
    }
}
