using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitFrozenPage(ScalarExpressionPlan node, string type, string function)
    {
        var query = Emit(node.Operands.Single(), root: false);
        var slot = node.RawOperands.Single().CaptureOrdinal;
        if (site.Captures[slot].Descriptor != SqlTypes.Int32.Descriptor || site.Captures[slot].SnapshotSymbol.Name != "RequirePageCount")
            throw RewriteVerifier.Invalid("The pre-captured pagination guard changed.");
        var captures = new SortedDictionary<int, string>();
        foreach (var child in query.Ordinals) captures.Add(child, "@query.C" + child);
        captures.Add(slot, Orm + "Compilation.CompiledSqlReplay.RequirePageCount(in @count)");
        AppendGroup(type, function, [.. captures.Keys], [query.Type + " @query", "in " + Orm + "CapturedParameter<int> @count"], captures.Values);
        recipes.Add(node.Binding.ReplayRecipeId!);
        return new(type, [.. captures.Keys], $"global::{node.Binding.ReplayRecipeId}({query.Replay}, in field.C{slot})");
    }

    private Group EmitPagePair(ScalarExpressionPlan node, PageCountPair pair, string type, string function)
    {
        var children = node.Operands.Select(child => Emit(child, root: false)).ToArray();
        int childIndex = 0;
        var sources = new SortedDictionary<int, string>();
        var parameters = new List<string>();
        var replay = new List<string>();
        foreach (var parameter in node.Invocation.TargetMethod.Parameters)
        {
            string name = "@" + parameter.Name;
            var raw = node.RawOperands.SingleOrDefault(input => input.ParameterOrdinal == parameter.Ordinal);
            if (raw is null)
            {
                var child = children[childIndex++];
                parameters.Add(child.Type + " " + name);
                foreach (int ordinal in child.Ordinals) sources.Add(ordinal, name + ".C" + ordinal);
                replay.Add(child.Replay);
                continue;
            }
            var arg = node.Invocation.Arguments.Single(input => input.Parameter!.Ordinal == parameter.Ordinal);
            if (arg.Value is not IConversionOperation { OperatorMethod: { } op } ||
                op.OriginalDefinition.GetDocumentationCommentId() != pair.Conversions[parameter.Ordinal - 1].DocumentationId ||
                ScalarValueType.Find(op.Parameters[0].Type) is not { } scalar ||
                scalar.Carrier is not (SpecialType.System_Int32 or SpecialType.System_Int64))
                throw RewriteVerifier.Invalid("The page count lost its bound numeric conversion.");
            var slot = site.Captures[raw.CaptureOrdinal];
            if (slot.Descriptor != scalar.Descriptor || !SymbolEqualityComparer.Default.Equals(slot.ValueType, op.Parameters[0].Type))
                throw RewriteVerifier.Invalid("The page count capture differs from its SQL integer type.");
            string helper = function + "Count" + parameter.Ordinal;
            var span = RuntimeValuePlanner.SourceExpression(arg).Span;
            edits.Add(new(new TextSpan(span.Start, 0), owner + "." + helper + "("));
            edits.Add(new(new TextSpan(span.End, 0), ")"));
            string tokenType = Orm + "CapturedParameter<" + ScalarValueType.CaptureKeyword(slot) + ">";
            helpers.AppendLine($"    internal static {tokenType} {helper}({scalar.Keyword} value) {{ if (value < 0) _ = ({Orm}PageCount)value; return {Orm}ParameterCapture.Capture({Orm}SqlTypes.{scalar.Member}, value); }}");
            parameters.Add(tokenType + " " + name);
            sources.Add(slot.Ordinal, name);
            replay.Add($"global::{Frozen}(in field.C{slot.Ordinal})");
        }
        AppendGroup(type, function, [.. sources.Keys], parameters, sources.Values);
        recipes.AddRange(pair.Conversions.Select(binding => binding.ReplayRecipeId!));
        recipes.Add(node.Binding.ReplayRecipeId!);
        return new(type, [.. sources.Keys], $"global::{node.Binding.ReplayRecipeId}({string.Join(", ", replay)})");
    }
}
