using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralReplayEmitter
{
    private const string Capture = "global::Korda.Orm.Execution.CompiledRelationCapture";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers) Build(int relationCount, ImmutableArray<ILocalReferenceOperation> tableReads,
        ExpressionSyntax query, string qualified, string resultType)
    {
        // The static factory lives in the source scope, including its aliases and constants.
        // A hit reserves ordinary relation identities without constructing any SQL nodes.
        if (!tableReads.IsEmpty) return WithTables(relationCount, tableReads, query, qualified, resultType);
        string replay = $"static () => {query}";
        bool reserve = relationCount != 0;
        string argument = reserve ? $"new {Capture}({relationCount}), {replay}" : replay;
        string ids = reserve ? $"{Capture} ids, " : "";
        string invoke = reserve ? "ids.Replay(source, static f => f())" : "source()";
        string helpers = $"    internal readonly struct Args({ids}global::System.Func<{resultType}> source) {{ internal {resultType} Replay() => {invoke}; }}";
        return ([new(query.Span, $"new {qualified}.Args({argument})")], helpers);
    }

    private static (IReadOnlyList<TextChange> Edits, string Helpers) WithTables(int relationCount,
        ImmutableArray<ILocalReferenceOperation> tableReads, ExpressionSyntax query, string qualified, string resultType)
    {
        var groups = tableReads.GroupBy(read => read.Local, SymbolEqualityComparer.Default).ToArray();
        var names = groups.Select(group => group.First().Syntax.ToString()).ToArray();
        var members = groups.Select((_, i) => "Table" + i).ToArray();
        var types = groups.Select(group => group.First().Local.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).ToArray();
        string stateType = groups.Length == 1 ? types[0] : "(" + string.Join(", ", types.Zip(members, (type, member) => type + " " + member)) + ")";
        string state = groups.Length == 1 ? names[0] : "(" + string.Join(", ", names) + ")";
        string parameter = "__kordaTables";
        var identifiers = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
            .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        while (identifiers.Contains(parameter)) parameter += "_";
        var substitutions = groups.SelectMany((group, i) => group.Select(read =>
            (read.Syntax.Span, Value: groups.Length == 1 ? parameter : parameter + "." + members[i])))
            .ToDictionary(p => p.Span, p => p.Value);
        var reads = query.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Where(node => substitutions.ContainsKey(node.Span));
        var body = query.ReplaceNodes(reads, (node, _) => SyntaxFactory.ParseExpression(substitutions[node.Span]).WithTriviaFrom(node));
        string factory = $"static {parameter} => {body}";
        string callback = $"global::System.Func<{stateType}, {resultType}>";
        bool reserve = relationCount != 0;
        string declaration = reserve ? $"{Capture} ids, " : "";
        string argument = reserve ? $"new {Capture}({relationCount}), " : "";
        string invoke = reserve ? "ids.Replay(state, factory)" : "factory(state)";
        string helpers = $"    internal readonly struct Args({declaration}{stateType} state, {callback} factory) {{ internal {resultType} Replay() => {invoke}; }}";
        return ([new(query.Span, $"new {qualified}.Args({argument}{state}, {factory})")], helpers);
    }
}
