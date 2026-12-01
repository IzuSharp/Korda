using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitConditionalValues(ScalarExpressionPlan node, InvocationExpressionSyntax syntax, string function, string type)
    {
        var call = node.Invocation;
        var method = call.TargetMethod;
        string recipe = node.Binding.ReplayRecipeId!;
        var child = node.Operands.IsEmpty ? null : Emit(node.Operands.Single(), root: false);
        var valueType = method.TypeArguments.Single();
        var scalar = ScalarValueType.Find(valueType)!;
        string keyword = scalar.SourceKeyword(valueType);
        var descriptor = (SqlTypeDescriptor)node.ConstantValue!;
        var parameters = new List<string>();
        var replay = new List<string>();
        var sources = new SortedDictionary<int,string>();
        foreach (var parameter in method.Parameters)
        {
            int ordinal = parameter.Ordinal;
            string name = "@" + parameter.Name;
            switch (node.Binding.ParameterRoles[ordinal].Role)
            {
                case ArgumentRole.SqlTypeReference:
                    parameters.Add(Orm + "SqlType<" + keyword + "> " + name);
                    break;
                case ArgumentRole.SqlChild:
                    parameters.Add(child!.Type + " " + name);
                    foreach (int slot in child.Ordinals) sources.Add(slot, name + ".C" + slot);
                    replay.Add(child.Replay);
                    break;
                default:
                    var argument = call.Arguments.Single(a => a.Parameter?.Ordinal == ordinal);
                    int count = parameter.IsParams ? FixedRowComparison.SequenceElements(argument.Value)?.Length ?? -1 : 1;
                    var raw = node.RawOperands.Where(r => r.ParameterOrdinal == ordinal).ToArray();
                    if (count != raw.Length) throw RewriteVerifier.Invalid("The conditional argument lost its proved length.");
                    parameters.Add(parameter.IsParams ? "params " + keyword + "[] " + name : keyword + " " + name);
                    var frozen = new List<string>();
                    for (int i = 0; i < count; i++)
                    {
                        int slot = raw[i].CaptureOrdinal;
                        if ((uint)slot >= (uint)site.Captures.Length || site.Captures[slot] is not { CaptureGuard: null } capture ||
                            capture.ParameterOrdinal != ordinal || capture.Descriptor != descriptor || capture.Operation.SourceSpan != syntax.Span ||
                            !SymbolEqualityComparer.Default.Equals(capture.ValueType, valueType) ||
                            !site.EvaluationGroups.Any(g => g.SourceSpan == syntax.Span && g.Result.Slots.Any(s => s.CaptureOrdinal == slot)))
                            throw RewriteVerifier.Invalid("The conditional argument does not own its typed capture.");
                        string value = parameter.IsParams ? name + "[" + i + "]" : name;
                        sources.Add(slot, Orm + "ParameterCapture.Capture(" + Orm + "SqlTypes." + scalar.DescriptorMember(descriptor) + ", " + value + ")");
                        frozen.Add("global::" + Frozen + "(in field.C" + slot + ")");
                    }
                    replay.Add(parameter.IsParams ? "new " + Orm + "Field<" + keyword + ">[] { " + string.Join(", ", frozen) + " }" : frozen.Single());
                    break;
            }
        }
        recipes.Add(recipe);
        AppendGroup(type, function, [.. sources.Keys], parameters, sources.Values);
        return new(type, [.. sources.Keys], "global::" + recipe + "<" + keyword + ">(" + string.Join(", ", replay) + ")");
    }
}
