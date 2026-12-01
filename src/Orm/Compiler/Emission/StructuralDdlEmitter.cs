using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralDdlEmitter
{
    private const string Command = "global::Korda.Orm.DdlCommand";
    private const string TableType = "global::Korda.Orm.Table";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers) Build(StaticDdl ddl, ExpressionSyntax query, string qualified)
    {
        string factory = "";
        string argument;
        if (ddl.Tables.IsEmpty)
            argument = $"new {qualified}.Args(static () => {query})";
        else
        {
            // A physical table allocates a public relation identity. Evaluate each such declaration at the
            // original query argument and lend the same table to fallback, even for named terminal arguments.
            string local = "__kordaDdlTables";
            var identifiers = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
                .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
            while (identifiers.Contains(local)) local += "_";
            bool one = ddl.Tables.Length == 1;
            string tupleType = one ? TableType : "(" + string.Join(", ", ddl.Tables.Select((_, i) => TableType + " T" + i)) + ")";
            string inputs = string.Join(", ", ddl.Tables.Select(t => t.Syntax.ToString()));
            var spans = ddl.Tables.Select((table, i) => (table.Syntax.Span, Name: one ? local : local + ".T" + i))
                .ToDictionary(t => t.Span, t => t.Name);
            var declarations = query.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(n => spans.ContainsKey(n.Span));
            var replay = query.ReplaceNodes(declarations, (node, _) => SyntaxFactory.ParseExpression(spans[node.Span]).WithTriviaFrom(node));
            factory = $" internal static Args Capture({tupleType} tables, global::System.Func<{tupleType}, {Command}> replay) => new(() => replay(tables));";
            argument = $"{qualified}.Args.Capture({(one ? inputs : "(" + inputs + ")")}, static {local} => {replay})";
        }
        string helpers = $"    internal readonly struct Args(global::System.Func<{Command}> replay) {{ internal {Command} Replay() => replay();{factory} }}";
        return ([new(query.Span, argument)], helpers);
    }
}
