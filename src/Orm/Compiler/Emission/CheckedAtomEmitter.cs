using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Emission;

internal static class CheckedAtomEmitter
{
    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, string owner, string row)
    {
        if (input.Slots is not [var slot] || input.Root.Arguments is not [var projection] || !ReferenceEquals(projection.Value, input.Call))
            throw RewriteVerifier.Invalid("The frozen scalar no longer forms a direct scalar projection.");
        const string orm = "global::Korda.Orm.";
        var type = slot.Carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
        var original = input.Arguments.FirstOrDefault(a => a.Parameter?.Name == "original");
        var inline = original?.Value as IInvocationOperation;
        var declaredType = inline is null ? "original.Type" : orm + "SqlTypes." + ScalarValueType.Find(slot.Carrier)!.DescriptorMember(slot.Descriptor);
        var arguments = input.Arguments.Select(a =>
        {
            string value = ReferenceEquals(a, original) && inline is not null
                ? $"{orm}ParameterCapture.Capture({declaredType}, {RuntimeValuePlanner.SourceExpression(inline.Arguments.Single())})"
                : RuntimeValuePlanner.SourceExpression(a).ToString();
            return "@" + a.Parameter!.Name + ": " + value;
        });
        var signature = string.Join(", ", input.Call.TargetMethod.Parameters.Select(p =>
            (p.Name == "original" && inline is not null ? $"{orm}CapturedParameter<{type}>" : p.Type.ToDisplayString(
                SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                    SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier))) + " @" + p.Name));
        string assignment = input.Method.ResultRuleId switch
        {
            "atom.frozen-value" => "value",
            "atom.erased-value" => $"{orm}ParameterCapture.Capture(type, Read(value, type))",
            "atom.converted-value" => $"{orm}ParameterCapture.Capture(conversion.UserType, conversion.ConvertFromStore(value))",
            "atom.replaced-value" => $"{orm}ParameterCapture.Capture({declaredType}, value)",
            "atom.replaced-converted" => $"{orm}ParameterCapture.Capture({declaredType}, conversion.ConvertFromStore(replacement))",
            _ => throw RewriteVerifier.Invalid("Unexpected parameter capture recipe.")
        };
        var convert = input.Method.ResultRuleId != "atom.erased-value" ? "" : $$"""
            private static T Read<T>(object? value, {{orm}}SqlType<T> type) {
                if (value is T exact) return exact;
                if (value is null && type.Descriptor.Nullability == {{orm}}SqlNullability.Nullable) return default!;
                _ = {{orm}}Sql.ValueAs(value, type);
                throw new global::System.InvalidOperationException();
            }
            """;
        string helper = $$"""
            internal readonly struct Args {
                internal readonly {{orm}}CapturedParameter<{{type}}> C0;
                internal Args({{signature}}) { C0 = {{assignment}}; }
                internal {{orm}}Query<{{row}}> Replay() => {{orm}}Sql.Select({{orm}}Compilation.CompiledSqlValues.FromCaptured(in C0));
                {{convert}}
            }
            """;
        return ([new(input.Root.Syntax.Span, $"new {owner}.Args({string.Join(", ", arguments)})")], helper, "field.Replay()");
    }
}
