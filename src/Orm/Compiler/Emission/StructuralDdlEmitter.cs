using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralDdlEmitter
{
    private const string Command = "global::Korda.Orm.DdlCommand";
    private const string Capture = "global::Korda.Orm.Execution.CompiledDdlCapture";

    internal static (IReadOnlyList<TextChange> Edits, string Helpers) Build(StaticDdl ddl, ExpressionSyntax query, string qualified)
    {
        // The static factory lives in the source scope, including its aliases and constants.
        // A hit reserves ordinary relation identities without constructing any SQL nodes.
        string replay = $"static () => {query}";
        bool reserve = ddl.RelationCount != 0;
        string argument = reserve ? $"new {Capture}({ddl.RelationCount}, {replay})" : replay;
        string type = reserve ? Capture : $"global::System.Func<{Command}>";
        string invoke = reserve ? "source.Replay()" : "source()";
        string helpers = $"    internal readonly struct Args({type} source) {{ internal {Command} Replay() => {invoke}; }}";
        return ([new(query.Span, $"new {qualified}.Args({argument})")], helpers);
    }
}
