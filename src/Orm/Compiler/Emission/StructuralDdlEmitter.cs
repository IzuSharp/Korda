using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralDdlEmitter
{
    private static (string Type, string Replay) Carrier(StaticDdl ddl) => ddl.Command is SqlStatement
        ? ("global::Korda.Orm.SqlStatement", "ReplayStatement")
        : ("global::Korda.Orm.DdlCommand", "Replay");
    private const string Capture = "global::Korda.Orm.Execution.CompiledDdlCapture";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers) Build(StaticDdl ddl, ExpressionSyntax query, string qualified)
    {
        // The static factory lives in the source scope, including its aliases and constants.
        // A hit reserves ordinary relation identities without constructing any SQL nodes.
        if (!ddl.TableReads.IsEmpty) return WithTables(ddl, query, qualified);
        var (command, method) = Carrier(ddl);
        bool reserve = ddl.RelationCount != 0;
        string declaration = reserve ? $"{Capture} ids, " : "";
        string argument = (reserve ? $"new {Capture}({ddl.RelationCount}), " : "") + $"static () => {query}";
        string invoke = reserve ? $"ids.{method}(source, static factory => factory())" : "source()";
        string helpers = $"    internal readonly struct Args({declaration}global::System.Func<{command}> source) {{ internal {command} Replay() => {invoke}; }}";
        return ([new(query.Span, $"new {qualified}.Args({argument})")], helpers);
    }

    private static (IReadOnlyList<TextChange> Edits, string Helpers) WithTables(StaticDdl ddl,
        ExpressionSyntax query, string qualified)
    {
        const string table = "global::Korda.Orm.Table";
        var (command, method) = Carrier(ddl);
        var groups = ddl.TableReads.GroupBy(read => read.Local, SymbolEqualityComparer.Default).ToArray();
        var names = groups.Select(group => group.First().Syntax.ToString()).ToArray();
        var members = groups.Select((_, i) => "Table" + i).ToArray();
        string stateType = groups.Length == 1 ? table : "(" + string.Join(", ", members.Select(m => table + " " + m)) + ")";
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
        string callback = $"global::System.Func<{stateType}, {command}>";
        bool reserve = ddl.RelationCount != 0;
        string declaration = reserve ? $"{Capture} ids, " : "";
        string argument = reserve ? $"new {Capture}({ddl.RelationCount}), " : "";
        string invoke = reserve ? $"ids.{method}(state, factory)" : "factory(state)";
        string helpers = $"    internal readonly struct Args({declaration}{stateType} state, {callback} factory) {{ internal {command} Replay() => {invoke}; }}";
        return ([new(query.Span, $"new {qualified}.Args({argument}{state}, {factory})")], helpers);
    }
}
