using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class RecordTableEmitter
{
    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, CompiledSitePlan plan, string owner, string row)
    {
        const string orm = "global::Korda.Orm.";
        if (input.Method.ResultRuleId == "relation.record-column") return Retained(input, plan, owner, row);
        var argument = input.Arguments.Single();
        var type = input.Call.TargetMethod.TypeArguments.Single().ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var record = orm + "SqlTableRecord<" + type + ">";
        var call = (InvocationExpressionSyntax)input.Call.Syntax;
        var root = (ExpressionSyntax)input.Root.Syntax;
        if (plan.Captures.Length != input.Slots.Length || input.RelationCount != 1 || !input.SurroundingTables.IsEmpty)
            throw RewriteVerifier.Invalid("A fixed record table requires one relation and its known value rows.");
        string state = "__kordaRecords";
        while (root.DescendantTokens().Any(t => t.ValueText == state)) state += "_";
        string source = argument.Value.Syntax.ToString();
        if (argument.Parameter!.Type is INamedTypeSymbol { Name: "SqlTableRecord" }) source = "new[] { " + source + " }";
        else if (argument.ArgumentKind == ArgumentKind.ParamArray)
            source = "new " + record + "[] { " + string.Join(", ",call.ArgumentList.Arguments.Select(a => a.Expression)) + " }";
        else if (argument.Parameter.Type is not IArrayTypeSymbol)
            source = "global::System.Linq.Enumerable.ToArray(" + source + ")";
        var members = new List<string>();
        var assign = new List<string>();
        foreach (var slot in input.Slots)
        {
            string carrier = slot.Carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (slot.RecordColumn is not int column || slot.Descriptor != plan.Captures[slot.Ordinal].Descriptor)
                throw RewriteVerifier.Invalid("The frozen value row disagrees with its declared record field.");
            members.Add($"internal readonly {orm}CapturedParameter<{carrier}> C{slot.Ordinal};");
            assign.Add($"C{slot.Ordinal} = {orm}Compilation.CompiledSqlReplay.ReadRecordTableCell<{carrier}>(rows[{slot.ElementIndex ?? 0}].Row.ValuesRow, {column});");
        }
        var replayCall = SyntaxFactory.ParseExpression(orm + "Sql.TableFrom(" + state + ".rows)");
        var replayRoot = root.ReplaceNode(call, replayCall);
        string callback = $"global::System.Func<Args,{orm}Query<{row}>>";
        string helper = $$"""
            internal readonly struct Args
            {
                internal readonly {{record}}[] rows;
                private readonly {{orm}}Execution.CompiledRelationCapture ids;
                private readonly {{callback}} replay;
                {{string.Join("\n", members)}}
                internal Args({{record}}[] rows, {{callback}} replay)
                {
                    this.rows = rows;
                    this.replay = replay;
                    {{string.Join("\n", assign)}}
                    ids = new(1);
                }
                internal {{orm}}Query<{{row}}> Replay() => ids.Replay(this, replay);
            }
            """;
        return ([new(root.Span, $"new {owner}.Args({source}, static {state} => {replayRoot})")], helper, "field.Replay()");
    }
    private static (IReadOnlyList<TextChange>, string, string) Retained(StructuralInputQuery input, CompiledSitePlan plan, string owner, string row)
    {
        const string orm = "global::Korda.Orm.";
        if (input.Call.Instance is not ILocalReferenceOperation receiver || input.RelationCount != 0 ||
            input.Slots.Length != plan.Captures.Length || input.SurroundingTables.Any(r => !SymbolEqualityComparer.Default.Equals(r.Local, receiver.Local)))
            throw RewriteVerifier.Invalid("The record column must belong to the retained VALUES source.");
        var root = (ExpressionSyntax)input.Root.Syntax;
        string state = "__kordaTable";
        while (root.DescendantTokens().Any(t => t.ValueText == state)) state += "_";
        var reads = input.SurroundingTables.Append(receiver).Select(r => r.Syntax.Span).ToHashSet();
        var references = root.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Where(n => reads.Contains(n.Span));
        var replayRoot = root.ReplaceNodes(references, (read, _) => SyntaxFactory.IdentifierName(state).WithTriviaFrom(read));
        var members = new List<string>();
        var assignments = new List<string>();
        foreach (var slot in input.Slots)
        {
            var carrier = slot.Carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            members.Add($"internal readonly {orm}CapturedParameter<{carrier}> C{slot.Ordinal};");
            assignments.Add($"C{slot.Ordinal} = {orm}Compilation.CompiledSqlReplay.ReadRetainedRecordInput<{carrier}>(table, {slot.Ordinal});");
        }
        string callback = $"global::System.Func<{orm}RecordTable,{orm}Query<{row}>>";
        string helper = $$"""
            internal readonly struct Args
            {
                private readonly {{orm}}RecordTable source;
                private readonly {{callback}} replay;
                {{string.Join("\n", members)}}
                internal Args({{orm}}RecordTable table, {{callback}} replay)
                {
                    source = table;
                    this.replay = replay;
                    {{string.Join("\n", assignments)}}
                }
                internal {{orm}}Query<{{row}}> Replay() => replay(source);
            }
            """;
        return ([new(root.Span, $"new {owner}.Args({receiver.Syntax}, static {state} => {replayRoot})")], helper, "field.Replay()");
    }

}
