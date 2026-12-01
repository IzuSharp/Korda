using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitValueWindow(ScalarExpressionPlan node, WindowValueCall call, string type, string function)
    {
        var children = node.Operands.Select(child => Emit(child, root: false)).ToArray();
        var captures = new SortedDictionary<int, string>();
        var parameters = new List<string>();
        var operands = new List<string>();
        int index = 0;
        foreach (var parameter in node.Invocation.TargetMethod.Parameters)
        {
            string name = "@" + parameter.Name;
            if (parameter.Ordinal == 1 && call.SpecificationReplay is { } spec)
            {
                parameters.Add(Orm + "WindowSpec " + name);
                operands.Add(spec);
            }
            else if (node.RawOperands.SingleOrDefault(raw => raw.ParameterOrdinal == parameter.Ordinal) is { } raw)
            {
                var slot = site.Captures[raw.CaptureOrdinal];
                var scalar = ScalarValueType.Find(parameter.Type)!;
                bool nullableText = slot.Descriptor == SqlTypes.NullableText.Descriptor;
                if ((!nullableText && scalar.Descriptor != slot.Descriptor) || slot.ParameterOrdinal != parameter.Ordinal ||
                    slot.Operation.SourceSpan != node.Invocation.Syntax.Span || slot.SnapshotSymbol.Name != nameof(ParameterCapture.Capture))
                    throw RewriteVerifier.Invalid("The window input no longer matches its typed snapshot.");
                parameters.Add(scalar.SourceKeyword(parameter.Type) + " " + name);
                var sqlType = nullableText ? "NullableText" : scalar.Member;
                captures.Add(raw.CaptureOrdinal, $"{Orm}ParameterCapture.Capture({Orm}SqlTypes.{sqlType}, {name})");
                operands.Add($"global::{Frozen}(in field.C{raw.CaptureOrdinal})");
            }
            else
            {
                var child = children[index++];
                parameters.Add(child.Type + " " + name);
                foreach (int ordinal in child.Ordinals) captures.Add(ordinal, name + ".C" + ordinal);
                operands.Add(child.Replay);
            }
        }
        AppendGroup(type, function, [.. captures.Keys], parameters, captures.Values);
        recipes.AddRange(node.ConstantBindings.Select(b => b.ReplayRecipeId!));
        recipes.Add(node.Binding.ReplayRecipeId!);
        return new(type, [.. captures.Keys], $"global::{node.Binding.ReplayRecipeId}({string.Join(", ", operands)})");
    }
}
