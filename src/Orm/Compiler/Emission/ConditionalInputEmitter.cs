using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class ConditionalInputEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private static readonly SymbolDisplayFormat SourceType = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
        SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, CompiledSitePlan plan, string owner, string row)
    {
        if (input.Call.Syntax is not InvocationExpressionSyntax call || input.Root.Syntax is not ExpressionSyntax root ||
            !root.Span.Contains(call.Span) || input.RelationCount != 0 || input.Slots.Length != plan.Captures.Length)
            throw RewriteVerifier.Invalid("The conditional argument group no longer belongs to its query.");
        string state = "__kordaCase";
        var used = root.SyntaxTree.GetRoot().DescendantTokens().Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        while (used.Contains(state)) state += "_";
        var declarations = new List<string>();
        var arguments = new List<string>();
        var fields = new List<string>();
        var assignments = new List<string>();
        if (input.Call.Instance is { } instance) Keep("Receiver", instance.Type!, instance.Syntax.ToString(), true);
        foreach (var arg in input.Arguments)
        {
            var parameter = arg.Parameter!;
            string source = RuntimeValuePlanner.SourceExpression(arg).ToString();
            if (arg.ArgumentKind == ArgumentKind.ParamArray && arg.Value is IArrayCreationOperation { Initializer: { } list } &&
                parameter.Type is IArrayTypeSymbol array)
                source = $"new {array.ElementType.ToDisplayString(SourceType)}[] {{ {string.Join(", ", list.ElementValues.Select(e => e.Syntax))} }}";
            Keep("A" + parameter.Ordinal, parameter.Type, source, !StructuralInputQuery.IsRaw(input.Method.ParameterRoles[parameter.Ordinal].Role));
        }
        if (input.Call.TargetMethod.Name == "MapValues" && input.Arguments.Single(a => a.Parameter!.Type is INamedTypeSymbol
            { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }) is { } sequence)
            assignments.Add($"using var elements = a{sequence.Parameter!.Ordinal}.GetEnumerator();");
        foreach (var slot in input.Slots)
        {
            var capture = plan.Captures[slot.Ordinal];
            if (capture.ParameterOrdinal != slot.Argument.Parameter!.Ordinal || capture.Descriptor != slot.Descriptor || slot.TypeSource != StructuralInputType.Conditional)
                throw RewriteVerifier.Invalid("The conditional capture changed type or position.");
            string carrier = ScalarValueType.CaptureKeyword(capture);
            string descriptor = ScalarValueType.Of(slot.Descriptor).DescriptorMember(slot.Descriptor);
            string type = input.Call.TargetMethod.Name == nameof(Sql.Field) ? "a0.Type" : $"{Orm}SqlTypes.Define<{carrier}>({Orm}SqlTypes.{descriptor}.Descriptor)";
            string raw = "a" + slot.Argument.Parameter.Ordinal;
            if (slot.ElementIndex is { } index)
            {
                if (slot.Argument.Parameter.Type is IArrayTypeSymbol array)
                {
                    raw += "[" + index + "]";
                    if (slot.PairMember is { } member) raw += "." + member;
                    if (array.ElementType.SpecialType == SpecialType.System_Object)
                        // The proof requires exactly this boxed CLR carrier, or an admissible null.
                        raw = $"({carrier})({raw})!";
                }
                else
                {
                    if (slot.PairMember == "Key") assignments.Add("elements.MoveNext();");
                    raw = "elements.Current." + slot.PairMember;
                }
            }
            fields.Add($"internal readonly {Orm}CapturedParameter<{carrier}> C{slot.Ordinal};");
            assignments.Add($"C{slot.Ordinal} = {Orm}ParameterCapture.Capture({type}, {raw});");
        }
        string A(int i) => state + ".A" + i;
        string F(StructuralInputSlot slot) => $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{slot.Ordinal})";
        StructuralInputSlot[] Slots(int ordinal) => [.. input.Slots.Where(s => s.Argument.Parameter!.Ordinal == ordinal)];
        string Scalar(int ordinal) => Slots(ordinal) is [var single] ? F(single) : A(ordinal);
        string Joined(int ordinal) => string.Join(", ", Slots(ordinal).Select(F));
        string Pairs(int ordinal, bool tuples)
        {
            var slots = Slots(ordinal);
            var first = input.Call.TargetMethod.TypeArguments[0].ToDisplayString(SourceType);
            var second = input.Call.TargetMethod.TypeArguments[^1].ToDisplayString(SourceType);
            if (input.Call.Instance is not null) first = input.Call.TargetMethod.ContainingType.TypeArguments[0].ToDisplayString(SourceType);
            string key = $"{Orm}Field<{first}>", result = $"{Orm}Field<{second}>";
            string declaration = tuples ? $"({key},{result})" : $"global::System.Collections.Generic.KeyValuePair<{key},{result}>";
            var elements = slots.Chunk(2).Select(pair => (tuples ? "(" : "new(") + F(pair[0]) + ", " + F(pair[1]) + ")");
            return $"new {declaration}[] {{ {string.Join(", ", elements)} }}";
        }
        var method = input.Call.TargetMethod;
        var types = method.TypeArguments.Select(t => t.ToDisplayString(SourceType)).ToArray();
        string target = Orm + "Sql." + method.Name + "<" + string.Join(", ", types) + ">";
        string body = method.Name switch
        {
            nameof(Sql.Field) => $"{target}({A(0)}, new {Orm}Field<{types[0]}>[] {{ {Joined(1)} }})",
            nameof(Sql.Choose) => $"{target}({Scalar(0)}, {A(2)}, new {Orm}Field<{types[0]}>[] {{ {Joined(3)} }})",
            nameof(Sql.Decode) when input.Arguments.Length == 5 => $"{target}({Scalar(0)}, {Scalar(2)}, {Pairs(4, true)})",
            nameof(Sql.Decode) or nameof(Sql.DecodeReference) when input.Arguments.Length == 3 => $"{target}({Scalar(0)}, {Scalar(1)}, {Scalar(2)})",
            nameof(Sql.Decode) or nameof(Sql.DecodeReference) => $"{target}({Scalar(0)}, {Scalar(1)}, {Scalar(2)}, new {Orm}IField[] {{ {Joined(3)} }})",
            "MapValues" when input.Call.Instance is not null => $"{state}.Receiver.MapFields({Pairs(0, false)})",
            "MapValues" => $"{Orm}CaseOperations.MapFields({A(0)}, {Pairs(1, false)})",
            _ => throw RewriteVerifier.Invalid("Unknown captured conditional operation.")
        };
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        var replay = root.ReplaceNode(call, SyntaxFactory.ParseExpression(body));
        declarations.Add(callback + " replay");
        arguments.Add($"replay: static {state} => {replay}");
        fields.Add("private readonly " + callback + " replay;");
        assignments.Add("this.replay = replay;");
        string definition = "internal readonly struct Args {\n" + string.Join("\n", fields) + "\ninternal Args(" +
            string.Join(", ", declarations) + ") {\n" + string.Join("\n", assignments) + "\n}\ninternal " +
            Orm + "Query<" + row + "> Replay() => replay(this);\n}";
        return ([new(root.Span, $"new {owner}.Args({string.Join(", ", arguments)})")], definition, "field.Replay()");

        void Keep(string name, ITypeSymbol type, string source, bool retain)
        {
            var local = name.ToLowerInvariant();
            string declared = type.ToDisplayString(SourceType);
            arguments.Add(local + ": " + source);
            declarations.Add(declared + " " + local);
            if (!retain) return;
            fields.Add("internal readonly " + declared + " " + name + ";");
            assignments.Add(name + " = " + local + ";");
        }
    }
}
