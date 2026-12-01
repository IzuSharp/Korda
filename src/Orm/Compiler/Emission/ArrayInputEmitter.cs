using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;

namespace Korda.Orm.Compiler.Emission;

internal static class ArrayInputEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private static readonly SymbolDisplayFormat TypeName = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
        SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static (IReadOnlyList<TextChange>, string, string) Build(ArrayInputQuery input, CompiledSitePlan site, string owner, string row)
    {
        if (input.Call.Syntax is not InvocationExpressionSyntax original || input.Root.Syntax is not ExpressionSyntax query ||
            !query.Span.Contains(original.Span) || input.Slots.Length != site.Captures.Length)
            throw RewriteVerifier.Invalid("The SQL array capture does not belong to the proved query.");

        var tokens = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
            .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaArray";
        while (tokens.Contains(state)) state += "_";

        var names = new Dictionary<int, string>();
        var declarations = new List<string>();
        var callArguments = new List<string>();
        var fields = new List<string>();
        var assignments = new List<string>();
        var replayArguments = new List<ArgumentSyntax>();
        string declaredType = input.Declaration.Parameter!.Type.ToDisplayString(TypeName);
        foreach (var argument in input.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal;
            string source = RuntimeValuePlanner.SourceExpression(argument).ToString();
            if (ordinal == 0)
            {
                declarations.Add(declaredType + " declaration");
                callArguments.Add("declaration: " + source);
                names[ordinal] = state + ".Declaration";
            }
            else if (ArrayInputQuery.IsRaw(input.Method.ParameterRoles[ordinal].Role))
            {
                var slots = input.Slots.Where(s => s.Argument.Parameter!.Ordinal == ordinal).ToArray();
                bool sequence = argument.Parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T };
                if (slots.Length == 0 && !sequence)
                {
                    names[ordinal] = "null";
                    continue;
                }
                string name = "raw" + ordinal;
                declarations.Add(argument.Parameter.Type.ToDisplayString(TypeName) + " " + name);
                callArguments.Add(name + ": " + source);
                string Field(ArrayInputSlot slot) => $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{slot.Ordinal})";
                if (sequence)
                {
                    var item = ((INamedTypeSymbol)argument.Parameter.Type).TypeArguments[0].ToDisplayString(TypeName);
                    names[ordinal] = $"new {Orm}Field<{item}>[] {{ {string.Join(", ", slots.Select(Field))} }}";
                }
                else if (slots is [var slot])
                    names[ordinal] = slot.ElementIndex is null ? Field(slot) : $"{Orm}Sql.Array({Orm}Sql.ArrayType({Orm}SqlTypes.Int32), {Field(slot)})";
                else throw RewriteVerifier.Invalid("The scalar array input has an unexpected number of snapshots.");
            }
            else names[ordinal] = source;
        }
        fields.Add($"internal readonly {declaredType} Declaration;");
        assignments.Add("Declaration = declaration;");
        if (input.Arguments.FirstOrDefault(a => a.Parameter!.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }) is { } sequenceInput)
            assignments.Add($"using var elements = raw{sequenceInput.Parameter!.Ordinal}.GetEnumerator();");
        foreach (var slot in input.Slots)
        {
            string sqlType = slot.TypeSource switch
            {
                ArrayInputType.ArrayType => "declaration.Type",
                ArrayInputType.ElementType => "declaration.Element",
                ArrayInputType.Int32 => Orm + "SqlTypes.Int32",
                ArrayInputType.Text => Orm + "SqlTypes.Text",
                _ => throw RewriteVerifier.Invalid("Unknown SQL array snapshot type.")
            };
            var capture = site.Captures[slot.Ordinal];
            if (capture.Descriptor != slot.Descriptor || capture.ParameterOrdinal != slot.Argument.Parameter!.Ordinal || capture.Ordinal != slot.Ordinal)
                throw RewriteVerifier.Invalid("The array replay input differs from the original capture.");
            string carrier = ScalarValueType.CaptureKeyword(capture);
            fields.Add($"internal readonly {Orm}CapturedParameter<{carrier}> C{slot.Ordinal};");
            string raw = "raw" + slot.Argument.Parameter!.Ordinal;
            if (slot.ElementIndex is not null)
            {
                if (slot.Argument.Parameter.Type is IArrayTypeSymbol) raw += "![" + slot.ElementIndex + "]";
                else
                {
                    assignments.Add("elements.MoveNext();");
                    raw = "elements.Current";
                }
            }
            else if (slot.TypeSource == ArrayInputType.Text && slot.Argument.Parameter.IsOptional)
                raw += "!"; // The fixed marker branch proves a non-null string constant.
            assignments.Add($"C{slot.Ordinal} = {Orm}ParameterCapture.Capture({sqlType}, {raw});");
        }

        // The field overload may name its predicate or mapper differently. Rebuild its
        // positional arguments only after user expressions have been evaluated and frozen.
        foreach (var key in names.Keys.Order())
        {
            if (key != replayArguments.Count) throw RewriteVerifier.Invalid("The array field replay requires consecutive explicit arguments.");
            replayArguments.Add(SyntaxFactory.Argument(SyntaxFactory.ParseExpression(names[key])));
        }
        var replayCall = original.WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(replayArguments)));
        var body = query.ReplaceNode(original, replayCall);
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        declarations.Add(callback + " replay");
        callArguments.Add($"replay: static {state} => {body}");
        fields.Add($"private readonly {callback} replay;");
        assignments.Add("this.replay = replay;");
        fields.Add($"internal {Orm}Query<{row}> Replay() => replay(this);");
        string helpers = "internal readonly struct Args {\n" + string.Join("\n", fields) + "\ninternal Args(" +
            string.Join(", ", declarations) + ") {\n" + string.Join("\n", assignments) + "\n}\n}";
        return ([new(query.Span, $"new {owner}.Args({string.Join(", ", callArguments)})")], helpers, "field.Replay()");
    }
}
