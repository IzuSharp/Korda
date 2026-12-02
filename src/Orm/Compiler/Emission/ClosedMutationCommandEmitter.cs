using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Lowering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class ClosedMutationCommandEmitter
{
    internal static (IReadOnlyList<TextChange>, string, string) Build(ClosedMutationCommand command, string qualified, string siteId,
        ImmutableArray<CaptureSlot> captures)
    {
        const string mutation = "global::Korda.Orm.Mutation";
        var locals = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        var declarations = new List<string>();
        var inputs = new List<string>();
        var members = new List<string>();
        var source = command.Call.Syntax.SyntaxTree.GetText();
        var expression = SourceText.From(source.ToString(command.Call.Syntax.Span));
        var replacements = new List<TextChange>();
        // Keep the ordinary builder at the application site for profile misses. A static delegate
        // can use only its explicit snapshot, even if the caller changes a local while opening a session.
        string snapshot = "__korda_args_" + siteId;
        foreach (var read in command.Reads.OrderBy(r => r.Syntax.SpanStart))
        {
            if (!locals.TryGetValue(read.Local, out int index))
            {
                index = locals.Count;
                locals.Add(read.Local, index);
                string type = read.Local.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                    .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
                declarations.Add(type + " arg" + index);
                inputs.Add(read.Syntax.ToString());
                members.Add($"        internal readonly {type} V{index} = arg{index};");
            }
            replacements.Add(new(new(read.Syntax.SpanStart - command.Call.Syntax.SpanStart, read.Syntax.Span.Length), snapshot + ".V" + index));
        }
        string replayType = $"global::System.Func<Args, {mutation}>";
        declarations.Add(replayType + " replay");
        members.Add($"        internal readonly {replayType} Replay = replay;");
        var valueArguments = new List<(int Position, string Source)>();
        var groupTypes = new List<string>();
        int slotIndex = 0;
        for (int groupIndex = 0; groupIndex < command.AssignmentGroups.Length; groupIndex++)
        {
            var group = command.AssignmentGroups[groupIndex];
            string typeName = "SetInputs" + groupIndex, parameter = "set" + groupIndex;
            declarations.Add(typeName + " " + parameter);
            var parameters = new List<string>();
            var arguments = new List<string>();
            var tokens = new List<string>();
            foreach (var cell in group.Cells)
            {
                var capture = captures[slotIndex++];
                string carrier = ScalarValueType.CaptureKeyword(capture), name = "v" + capture.Ordinal;
                var sqlType = ScalarValueType.Of(cell.Descriptor).DescriptorMember(cell.Descriptor);
                parameters.Add(carrier + " " + name);
                arguments.Add(source.ToString(cell.Expression.Syntax.Span));
                string token = "global::Korda.Orm.CapturedParameter<" + carrier + ">";
                tokens.Add($"        internal readonly {token} C{capture.Ordinal} = global::Korda.Orm.ParameterCapture.Capture(global::Korda.Orm.SqlTypes.{sqlType}, {name});");
                members.Add($"        internal readonly {token} C{capture.Ordinal} = {parameter}.C{capture.Ordinal};");
                Replace(cell.Expression.Syntax.Span, $"global::Korda.Orm.Compilation.CompiledSqlValues.FromCaptured({snapshot}.C{capture.Ordinal})");
            }
            groupTypes.Add($"    internal readonly struct {typeName}({string.Join(", ", parameters)})\n    {{\n" +
                string.Join("\n", tokens) + "\n    }");
            // Inner receivers finish before later fluent calls, including their argument getters.
            valueArguments.Add((group.Call.Syntax.Span.End, parameter + ": new " + qualified + "." + typeName +
                "(" + string.Join(", ", arguments) + ")"));
        }
        if (command.Values is { } values)
        {
            foreach (var argument in values.Arguments)
            {
                string name = "raw" + argument.Parameter!.Ordinal;
                var relevant = captures.Where(c => c.ParameterOrdinal == argument.Parameter.Ordinal && c.Operation.SourceSpan == (values.InputCall ?? command.Call).Syntax.Span).ToArray();
                var span = RuntimeValuePlanner.SourceExpression(argument).Span;
                string parameterType = argument.Parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                    .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
                declarations.Add(parameterType + " " + name);
                valueArguments.Add((span.Start, name + ": " + source.ToString(span)));

                bool records = FixedRowComparison.DynamicRecordSequence(argument.Parameter.Type);
                bool dynamic = records || FixedRowComparison.IsDynamicRecord(argument.Parameter.Type);
                var collection = FixedRowComparison.CollectionElement(argument.Parameter.Type);
                bool vector = collection is not null || FixedRowComparison.ObjectSequence(argument.Parameter.Type);
                var frozen = new List<string>();
                for (int i = 0; i < relevant.Length; i++)
                {
                    var capture = relevant[i];
                    string value = name;
                    if (values.Record is { } row)
                    {
                        if (values.Sequence)
                            value = $"(({row.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}[]){name})[{i / row.Arity}]";
                        value += ".Value" + (i % row.Arity + 1);
                    }
                    string carrier = ScalarValueType.CaptureKeyword(capture);
                    var type = ScalarValueType.Of(capture.Descriptor);
                    string sqlType = $"global::Korda.Orm.SqlTypes.{type.Member}";
                    if (dynamic)
                    {
                        int degree = values.Types.Length, column = i % degree;
                        string rowSource = records ? $"((global::Korda.Orm.DynamicRecord[]){name})[{i / degree}]" : name;
                        if (column == 0) rowSource = $"global::Korda.Orm.Compilation.CompiledSqlReplay.RequireMutationRecord({rowSource}, {degree})";
                        value = $"{rowSource}.Get({column}, {sqlType})";
                    }
                    else if (vector)
                    {
                        var arrayType = collection is null ? "object?[]" :
                            collection.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "[]";
                        value = $"({carrier})(({arrayType}){name})[{i}]!";
                    }
                    string token = $"global::Korda.Orm.ParameterCapture.Capture({sqlType}, {value})";
                    bool limit = values.Binding.ResultRuleId == "mutation.captured-limit";
                    bool frozenLimit = limit && argument.Parameter.Type is INamedTypeSymbol { Name: nameof(CapturedParameter<int>) };
                    if (limit)
                    {
                        if (frozenLimit) token = $"global::Korda.Orm.Compilation.CompiledSqlReplay.RequireMutationLimit({value})";
                        else if (argument.Parameter.Type.SpecialType == SpecialType.System_Int32)
                            token = $"global::Korda.Orm.ParameterCapture.NonNegativeInt32({sqlType}, {value}, \"count\")";
                        else token = $"global::Korda.Orm.Compilation.CompiledSqlReplay.RequireMutationLimit({token})";
                    }
                    members.Add($"        internal readonly global::Korda.Orm.CapturedParameter<{carrier}> C{capture.Ordinal} = {token};");
                    frozen.Add(frozenLimit ? $"{snapshot}.C{capture.Ordinal}" :
                        $"global::Korda.Orm.Compilation.CompiledSqlValues.FromCaptured({snapshot}.C{capture.Ordinal})");
                }

                string replayInput;
                if (dynamic || vector)
                {
                    string fields = "new global::Korda.Orm.IField[] { " + string.Join(", ", frozen) + " }";
                    replayInput = fields;
                    var inputCall = (InvocationExpressionSyntax)(values.InputCall ?? command.Call).Syntax;
                    if (collection is not null && inputCall.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax method })
                        Replace(method.TypeArgumentList.Span, "");
                    if (records)
                    {
                        var rows = frozen.Chunk(values.Types.Length).Select(cells =>
                            "global::Korda.Orm.Sql.Row(new global::Korda.Orm.IField[] { " + string.Join(", ", cells) + " })");
                        replayInput = "new global::Korda.Orm.RowExpressionN[] { " + string.Join(", ", rows) + " }";
                        RenameRecordSequence();
                    }
                    if (RuntimeValuePlanner.SourceExpression(argument).Parent is ArgumentSyntax { NameColon: { } label })
                        Replace(label.Span, "");
                }
                else if (values.Record is { } record)
                {
                    string[] rows = [.. frozen.Chunk(record.Arity).Select(cells => "global::Korda.Orm.Sql.Row(" + string.Join(", ", cells) + ")")];
                    replayInput = values.Sequence ? "new[] { " + string.Join(", ", rows) + " }" : rows.Single();
                    if (values.Sequence)
                    {
                        RenameRecordSequence();
                        if (RuntimeValuePlanner.SourceExpression(argument).Parent is ArgumentSyntax { NameColon: { } named })
                            Replace(named.Span, "");
                    }
                }
                else replayInput = frozen.Single();
                Replace(span, replayInput);
            }
        }
        // The constructor receives the C# arguments in lexical order. Its typed fields snapshot them
        // in parameter order, after every getter/conversion has completed, just like the Fluent body.
        inputs.Add("static " + snapshot + " => " + expression.WithChanges(replacements.OrderBy(r => r.Span.Start)));
        inputs.AddRange(valueArguments.OrderBy(v => v.Position).Select(v => v.Source));
        string args = "new " + qualified + ".Args(" + string.Join(", ", inputs) + ")";
        string helpers = $"    internal readonly struct Args({string.Join(", ", declarations)})\n    {{\n" +
            string.Join("\n", members) + "\n    }";
        if (groupTypes.Count != 0) helpers += "\n" + string.Join("\n", groupTypes);
        return ([new(command.Call.Syntax.Span, args)], helpers, "field.Replay(field)");

        void RenameRecordSequence()
        {
            var invocation = (InvocationExpressionSyntax)(command.Values!.InputCall ?? command.Call).Syntax;
            var callee = (MemberAccessExpressionSyntax)invocation.Expression;
            Replace(callee.Name.Span, "ValuesOfRows");
        }

        void Replace(TextSpan range, string sourceValue) =>
            replacements.Add(new(new(range.Start - command.Call.Syntax.SpanStart, range.Length), sourceValue));
    }
}
