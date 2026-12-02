using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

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
        var arguments = input.Arguments.Select(a => "@" + a.Parameter!.Name + ": " + RuntimeValuePlanner.SourceExpression(a));
        var signature = input.Method.ResultRuleId == "atom.frozen-value" ? $"{orm}CapturedParameter<{type}> value" : $"object? value, {orm}SqlType<{type}> type";
        var assignment = input.Method.ResultRuleId == "atom.frozen-value" ? "value" : $"{orm}ParameterCapture.Capture(type, Read(value, type))";
        var convert = input.Method.ResultRuleId == "atom.frozen-value" ? "" : $$"""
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
