using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralPageEmitter
{
    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, string owner, string row)
    {
        var source = input.Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
        string resultType = $"global::Korda.Orm.Query<{row}>";
        var (edits, sourceHelper) = StructuralReplayEmitter.Build(input.RelationCount, input.SurroundingTables,
            RuntimeValuePlanner.SourceExpression(source), owner + ".PageSource", resultType);
        // Named static calls may evaluate the count before the query. NonNegativeInt32 runs
        // inside the ordinary method, after both arguments and before the terminal's session.
        var arguments = input.Arguments.Select(argument => argument.Parameter!.Ordinal == 0
            ? "query: " + edits.Single().NewText : "count: " + RuntimeValuePlanner.SourceExpression(argument));
        string replacement = $"new {owner}.Args({string.Join(", ", arguments)})";
        bool offset = input.Method.OperationId == "query.offset";
        string name = offset ? "offset" : "limit";
        string isOffset = offset ? "true" : "false";
        string helper = $$"""
            internal static class PageSource { {{sourceHelper}} }
            internal readonly struct Args
            {
                private readonly PageSource.Args source;
                private readonly global::Korda.Orm.Param<int> slot;
                internal readonly global::Korda.Orm.CapturedParameter<int> C0;
                internal Args(PageSource.Args query, int count)
                {
                    source = query;
                    C0 = global::Korda.Orm.ParameterCapture.NonNegativeInt32(global::Korda.Orm.SqlTypes.Int32, count, nameof(count));
                    slot = global::Korda.Orm.Sql.Param("{{name}}", global::Korda.Orm.SqlTypes.Int32);
                }
                internal {{resultType}} Replay() => global::Korda.Orm.Compilation.CompiledSqlReplay.ApplyCapturedPage(source.Replay(), slot, in C0, offset: {{isOffset}});
            }
            """;
        return ([new(input.Root.Syntax.Span, replacement)], helper, "field.Replay()");
    }
}
