using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;

namespace Korda.Orm.Compiler.Emission;

internal static class StructuralInputEmitter
{
    private const string Orm = "global::Korda.Orm.";
    internal static readonly SymbolDisplayFormat TypeName = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
        SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static (IReadOnlyList<TextChange>, string, string) Build(StructuralInputQuery input, CompiledSitePlan site, string owner, string row)
    {
        if ((!input.NavigationCells.IsDefault || input.RetainedValuesTable is not null) && input.Root.Syntax is ExpressionSyntax navigation)
        {
            var (navEdits, navHelpers) = StructuralReplayEmitter.Build(input.RelationCount, input.SurroundingTables, navigation, owner,
                $"global::Korda.Orm.Query<{row}>", recordInputs: input);
            return (navEdits, navHelpers, "field.Replay()");
        }
        if (input.Method.ResultRuleId is "relation.record-column" or "relation.record-values") return RecordTableEmitter.Build(input, site, owner, row);
        if (input.Method.ResultRuleId == "conditional.captured") return ConditionalInputEmitter.Build(input, site, owner, row);
        if (input.Method.ResultRuleId == "subquery.record-comparison") return SubqueryRecordEmitter.Build(input, site, owner, row);
        if (input.Method.ResultRuleId is "atom.frozen-value" or "atom.erased-value" or "atom.converted-value" or "atom.replaced-value" or "atom.replaced-converted") return CheckedAtomEmitter.Build(input, owner, row);
        if (!input.RoutineValues.IsEmpty) return RoutineValueEmitter.Build(input, site, owner, row);
        if (input.MembershipList is not null || input.Method.ResultRuleId == "comparison.fixed-records") return FixedMembershipEmitter.Build(input, site, owner, row);
        if (input.Call.Syntax is not InvocationExpressionSyntax original || input.Root.Syntax is not ExpressionSyntax query ||
            !query.Span.Contains(original.Span) || input.Slots.Length != site.Captures.Length)
            throw RewriteVerifier.Invalid("The captured SQL operands do not belong to the proved query.");

        if (input.SamplingPair is { } pair)
            return SamplingPairEmitter.Build(input, pair, original, query, owner, row);

        var tokens = query.SyntaxTree.GetRoot().DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken))
            .Select(t => t.ValueText).ToHashSet(StringComparer.Ordinal);
        string state = "__kordaInput";
        while (tokens.Contains(state)) state += "_";

        var names = new Dictionary<int, string>();
        var declarations = new List<string>();
        var callArguments = new List<string>();
        var fields = new List<string>();
        var assignments = new List<string>();
        var replayArguments = new List<ArgumentSyntax>();
        var declaration = input.Declaration;
        string? declaredType = declaration?.Parameter!.Type.ToDisplayString(TypeName);
        if (input.Method.ResultRuleId == "relation.captured-seed" && input.Call.Instance is { Type: { } receiver } sampleReceiver)
        {
            string type = receiver.ToDisplayString(TypeName);
            declarations.Add(type + " sample");
            callArguments.Add("sample: " + sampleReceiver.Syntax);
            fields.Add("internal readonly " + type + " Sample;");
            assignments.Add("Sample = sample;");
        }
        if (input.Method.ResultRuleId == "array.captured-value" && input.Call.Instance is { Type: { } arrayType } arrayReceiver)
        {
            declarations.Add(arrayType.ToDisplayString(TypeName) + " declaration");
            callArguments.Add("declaration: " + arrayReceiver.Syntax);
        }
        foreach (var argument in input.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal;
            string source = RuntimeValuePlanner.SourceExpression(argument).ToString();
            if (input.Method.ResultRuleId == "text.captured" && argument.ArgumentKind == ArgumentKind.ParamArray)
            {
                var array = (IArrayTypeSymbol)argument.Parameter.Type;
                var elements = original.ArgumentList.Arguments.Skip(ordinal).Select(a => a.Expression.ToString());
                source = $"new {array.ElementType.ToDisplayString(TypeName)}[] {{ {string.Join(", ", elements)} }}";
            }
            if (input.Slots.FirstOrDefault(s => ReferenceEquals(s.Argument, argument) && s.DocumentValue is not null) is { DocumentValue: { } nested } document)
            {
                string carrier = ScalarValueType.CaptureKeyword(site.Captures[document.Ordinal]);
                string name = "document" + ordinal;
                string raw = RuntimeValuePlanner.SourceExpression(nested).ToString();
                declarations.Add($"{Orm}CapturedParameter<{carrier}> {name}");
                callArguments.Add($"{name}: {Orm}ParameterCapture.Capture({Orm}Sql.GetDataType<{carrier}>(), {raw})");
                names[ordinal] = $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{document.Ordinal})";
                continue;
            }
            if (input.ClosedComparisonType is not null && ReferenceEquals(argument, declaration))
            {
                // The pure, closed receiver contributes only its canonical type on a template hit.
                names[ordinal] = source;
                continue;
            }
            if (ReferenceEquals(argument, declaration))
            {
                declarations.Add(declaredType + " declaration");
                callArguments.Add("declaration: " + source);
                if (input.Method.ResultRuleId is "relation.array-values" or "comparison.captured-array")
                    names[ordinal] = $"{Orm}Sql.ArrayType({state}.Declaration)";
                else if (input.Method.ResultRuleId is "array.captured" or "comparison.captured" or "subquery.captured-comparison")
                    names[ordinal] = state + ".Declaration";
            }
            else if (StructuralInputQuery.IsRaw(input.Method.ParameterRoles[ordinal].Role))
            {
                var slots = input.Slots.Where(s => s.Argument.Parameter!.Ordinal == ordinal).ToArray();
                bool sequence = argument.Parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T };
                bool textArray = input.Method.ResultRuleId == "text.captured" && argument.Parameter.Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String };
                if (slots.Length == 0 && !sequence && !textArray && input.Method.ResultRuleId != "relation.array-values")
                {
                    names[ordinal] = "null";
                    continue;
                }
                string name = "raw" + ordinal;
                declarations.Add(argument.Parameter.Type.ToDisplayString(TypeName) + " " + name);
                if (input.Method.ResultRuleId is "relation.array-values" or "comparison.captured-array" && argument.ArgumentKind == ArgumentKind.ParamArray)
                {
                    // The original params call creates one typed array before its SQL body reads it.
                    // Preserve each source argument, including its enclosing checked conversion.
                    var array = (IArrayTypeSymbol)argument.Parameter.Type;
                    var elements = original.ArgumentList.Arguments.Skip(1).Select(a => a.Expression.ToString());
                    source = $"new {array.ElementType.ToDisplayString(TypeName)}[] {{ {string.Join(", ", elements)} }}";
                }
                callArguments.Add(name + ": " + source);
                string Field(StructuralInputSlot slot) => $"{Orm}Compilation.CompiledSqlValues.FromCaptured(in {state}.C{slot.Ordinal})";
                if (input.Method.ResultRuleId == "relation.array-values")
                {
                    var item = input.Call.TargetMethod.TypeArguments.Single().ToDisplayString(TypeName);
                    names[ordinal] = $"{Orm}Sql.Array({Orm}Sql.ArrayType({state}.Declaration), new {Orm}Field<{item}>[] {{ {string.Join(", ", slots.Select(Field))} }})";
                }
                else if (input.Method.ResultRuleId == "advanced.array-position")
                {
                    fields.Add("internal readonly int Position;");
                    assignments.Add("Position = " + name + ";");
                    names[ordinal] = state + ".Position";
                }
                else if (textArray)
                    names[ordinal] = $"new {Orm}Field<string?>[] {{ {string.Join(", ", slots.Select(Field))} }}";
                else if (sequence)
                {
                    var item = ((INamedTypeSymbol)argument.Parameter.Type).TypeArguments[0].ToDisplayString(TypeName);
                    names[ordinal] = $"new {Orm}Field<{item}>[] {{ {string.Join(", ", slots.Select(Field))} }}";
                }
                else if (slots is [var slot])
                    names[ordinal] = slot.ElementIndex is null ? Field(slot) : $"{Orm}Sql.Array({Orm}Sql.ArrayType({Orm}SqlTypes.Int32), {Field(slot)})";
                else throw RewriteVerifier.Invalid("The scalar array input has an unexpected number of snapshots.");
            }
            else if (input.Method.ResultRuleId is "advanced.array-position" or "window.captured" or "aggregate.captured-separator" or "subquery.captured-comparison" or "text.captured" or "comparison.captured" or "relation.captured-sample" or "relation.captured-series")
            {
                string type = argument.Parameter!.Type.ToDisplayString(TypeName);
                string local = "argument" + ordinal;
                string member = "A" + ordinal;
                declarations.Add(type + " " + local);
                callArguments.Add(local + ": " + source);
                fields.Add($"internal readonly {type} {member};");
                assignments.Add(member + " = " + local + ";");
                names[ordinal] = state + "." + member;
            }
            else names[ordinal] = source;
        }
        if (input.ClosedComparisonType is null && declaredType is not null && input.Method.ResultRuleId is "relation.array-values" or "array.captured" or "comparison.captured" or "comparison.captured-array" or "subquery.captured-comparison")
        {
            fields.Add($"internal readonly {declaredType} Declaration;");
            assignments.Add("Declaration = declaration;");
        }
        if (input.Arguments.FirstOrDefault(a => a.Parameter!.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }) is { } sequenceInput)
            assignments.Add($"using var elements = raw{sequenceInput.Parameter!.Ordinal}.GetEnumerator();");
        foreach (var slot in input.Slots)
        {
            string? sqlType = slot.TypeSource switch
            {
                StructuralInputType.Temporal => null,
                StructuralInputType.StagedUpper => Orm + "SqlTypes." + ScalarValueType.Find(slot.Carrier)!.DescriptorMember(slot.Descriptor),
                StructuralInputType.ArrayType => "declaration.Type",
                StructuralInputType.ElementType => "declaration.Element",
                StructuralInputType.DeclaredType => "declaration",
                StructuralInputType.ReceiverType => "argument0.Type",
                StructuralInputType.NullableText => Orm + "SqlTypes.NullableText",
                StructuralInputType.Characters => Orm + "SqlTypes.Text",
                StructuralInputType.QuantifiedArray => Orm + "Sql.ArrayType(declaration).Type",
                StructuralInputType.QueryColumn => $"(({Orm}Field<{slot.Carrier.ToDisplayString(TypeName)}>){Orm}ProjectionMetadata.Fields(declaration.Projection)[0]).Type",
                StructuralInputType.FieldType => input.ClosedComparisonType is { } member ? Orm + "SqlTypes." + member : "declaration.Type",
                StructuralInputType.Numeric => Orm + "SqlTypes." + ScalarValueType.Of(slot.Descriptor).Member,
                StructuralInputType.Int32 => Orm + "SqlTypes.Int32",
                StructuralInputType.Text => Orm + "SqlTypes.Text",
                StructuralInputType.Binary => Orm + "SqlTypes.Binary",
                StructuralInputType.Xml => Orm + "SqlXml.Type",
                StructuralInputType.Json => Orm + "Sql.GetDataType<" + Orm + "JsonText>()",
                StructuralInputType.Jsonb => Orm + "Sql.GetDataType<" + Orm + "JsonbText>()",
                _ => throw RewriteVerifier.Invalid("Unknown SQL snapshot type.")
            };
            var capture = site.Captures[slot.Ordinal];
            if (capture.Descriptor != slot.Descriptor || capture.ParameterOrdinal != slot.Argument.Parameter!.Ordinal || capture.Ordinal != slot.Ordinal)
                throw RewriteVerifier.Invalid("The replay operand differs from the original capture.");
            string carrier = ScalarValueType.CaptureKeyword(capture);
            fields.Add($"internal readonly {Orm}CapturedParameter<{carrier}> C{slot.Ordinal};");
            if (slot.DocumentValue is not null)
            {
                assignments.Add($"C{slot.Ordinal} = document{slot.Argument.Parameter.Ordinal};");
                continue;
            }
            string raw = "raw" + slot.Argument.Parameter!.Ordinal;
            if (slot.TypeSource == StructuralInputType.Characters)
                raw = $"new string({raw} ?? throw new global::System.ArgumentNullException(\"characters\"))";
            else if (slot.TypeSource == StructuralInputType.QuantifiedArray)
                raw = $"{carrier}.Create(declaration, {raw})";
            else if (slot.ElementIndex is not null)
            {
                if (slot.Argument.Parameter.Type is IArrayTypeSymbol) raw += "![" + slot.ElementIndex + "]";
                else
                {
                    assignments.Add("elements.MoveNext();");
                    raw = "elements.Current";
                }
            }
            else if (slot.TypeSource == StructuralInputType.Text && slot.Argument.Parameter.IsOptional)
                raw += "!"; // The fixed marker branch proves a non-null string constant.
            string frozen = slot.TypeSource == StructuralInputType.Temporal
                ? TemporalSnapshot(input.Call.TargetMethod.Name, raw)
                : $"{Orm}ParameterCapture.Capture({sqlType}, {raw})";
            if (input.Method.ResultRuleId == "advanced.array-position")
                frozen = $"{Orm}Compilation.CompiledSqlValues.CaptureArrayPosition({raw})";
            assignments.Add($"C{slot.Ordinal} = {frozen};");
        }

        // The field overload may name its predicate or mapper differently. Rebuild its
        // positional arguments only after user expressions have been evaluated and frozen.
        foreach (var key in names.Keys.Order())
        {
            if (key != replayArguments.Count) throw RewriteVerifier.Invalid("The field overload replay requires consecutive explicit arguments.");
            replayArguments.Add(SyntaxFactory.Argument(SyntaxFactory.ParseExpression(names[key])));
        }
        var target = original.Expression;
        if (input.Method.ResultRuleId == "temporal.captured" && input.Call.TargetMethod.Name is
            (nameof(Sql.Date) or nameof(Sql.LocalDate) or nameof(Sql.Time) or nameof(Sql.LocalTime) or
             nameof(Sql.Timestamp) or nameof(Sql.LocalDateTime) or nameof(Sql.Instant) or nameof(Sql.OffsetDateTime)))
        {
            var name = SyntaxFactory.IdentifierName(input.Call.TargetMethod.Name + "Nullable");
            target = target is MemberAccessExpressionSyntax member ? member.WithName(name) : name.WithTriviaFrom(target);
        }
        if (input.Method.ResultRuleId is "relation.array-values" or "comparison.captured-array")
            target = SyntaxFactory.ParseExpression(Orm + "Sql." + input.Call.TargetMethod.Name);
        if (input.Method.ResultRuleId == "xml.captured-value")
        {
            if (input.Call.TargetMethod.ContainingType.Name == nameof(XmlQueryPassingStep))
                replayArguments.Add(SyntaxFactory.Argument(SyntaxFactory.ParseExpression(Orm + "SqlTypes.NullableReference(" + Orm + "SqlXml.Type)")));
            else if (input.Call.TargetMethod.ContainingType.Name == nameof(XmlExistsPassingStep) &&
                input.Call.TargetMethod.Name == nameof(XmlExistsPassingStep.PassingByValue) && target is MemberAccessExpressionSyntax member)
                // The original lexical PassingByValue overload delegates to the reference passing operation.
                target = member.WithName(SyntaxFactory.IdentifierName(nameof(XmlExistsPassingStep.PassingByRef)));
        }
        if (input.Method.ResultRuleId == "relation.array-values")
            target = SyntaxFactory.ParseExpression(Orm + "Sql." + input.Call.TargetMethod.Name);
        var replayCall = original.WithExpression(target).WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(replayArguments)));
        if (input.Method.ResultRuleId is "aggregate.captured-separator" or "subquery.captured-comparison" or "text.captured" or "comparison.captured" or "relation.captured-sample" && input.Call.TargetMethod.IsExtensionMethod)
        {
            string name = original.Expression switch
            {
                MemberAccessExpressionSyntax member => member.Name.ToString(),
                SimpleNameSyntax simple => simple.ToString(),
                _ => throw RewriteVerifier.Invalid("The original extension method cannot be named for field replay.")
            };
            if (input.Method.ResultRuleId == "subquery.captured-comparison" &&
                input.Call.TargetMethod.Name is nameof(ExtendedRelationalOperations.IsDistinctFrom) or nameof(ExtendedRelationalOperations.IsNotDistinctFrom))
            {
                // The query API exposes its field operand through Compare for these two conveniences.
                var kind = SyntaxFactory.Argument(SyntaxFactory.ParseExpression(Orm + "ComparisonKind." + input.Call.TargetMethod.Name));
                replayCall = replayCall.WithArgumentList(replayCall.ArgumentList.WithArguments(replayCall.ArgumentList.Arguments.Insert(1, kind)));
                name = nameof(ExtendedRelationalOperations.Compare);
            }
            string containing = input.Call.TargetMethod.ContainingType.ToDisplayString(TypeName);
            replayCall = replayCall.WithExpression(SyntaxFactory.ParseExpression(containing + "." + name));
        }
        if (input.Method.ResultRuleId == "relation.captured-seed" && original.Expression is MemberAccessExpressionSyntax seed)
            replayCall = replayCall.WithExpression(seed.WithExpression(SyntaxFactory.ParseExpression(state + ".Sample")));
        ExpressionSyntax replay = input.Method.ResultRuleId == "array.captured-value" ? SyntaxFactory.ParseExpression(names[0]) : replayCall;
        var body = ReplayBody(input, original, query, replay, state, callArguments, declarations, fields, assignments);
        string callback = $"global::System.Func<Args, {Orm}Query<{row}>>";
        declarations.Add(callback + " replay");
        callArguments.Add($"replay: static {state} => {body}");
        fields.Add($"private readonly {callback} replay;");
        assignments.Add("this.replay = replay;");
        if (input.RelationCount != 0)
        {
            const string capture = "global::Korda.Orm.Execution.CompiledRelationCapture";
            fields.Add($"private readonly {capture} ids;");
            assignments.Add($"ids = new {capture}({input.RelationCount});");
            fields.Add($"internal {Orm}Query<{row}> Replay() => ids.Replay(this, replay);");
        }
        else fields.Add($"internal {Orm}Query<{row}> Replay() => replay(this);");
        string helpers = "internal readonly struct Args {\n" + string.Join("\n", fields) + "\ninternal Args(" +
            string.Join(", ", declarations) + ") {\n" + string.Join("\n", assignments) + "\n}\n}";
        return ([new(query.Span, $"new {owner}.Args({string.Join(", ", callArguments)})")], helpers, "field.Replay()");
    }

    internal static ExpressionSyntax ReplayBody(StructuralInputQuery input, InvocationExpressionSyntax original, ExpressionSyntax query,
        ExpressionSyntax replayCall, string state, List<string> callArguments, List<string> declarations, List<string> fields, List<string> assignments)
    {
        var retained = new Dictionary<TextSpan, ExpressionSyntax>();
        int relations = 0;
        foreach (var group in input.SurroundingTables.GroupBy(t => t.Local, SymbolEqualityComparer.Default))
        {
            var table = group.First();
            string member = "R" + relations++;
            string type = table.Local.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(TypeName);
            declarations.Add(type + " " + member);
            callArguments.Add(member + ": " + table.Syntax);
            fields.Add("internal readonly " + type + " " + member + ";");
            assignments.Add("this." + member + " = " + member + ";");
            foreach (var reference in group) retained[reference.Syntax.Span] = SyntaxFactory.ParseExpression(state + "." + member);
        }
        var operands = query.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Where(node => node == original || retained.ContainsKey(node.Span));
        return retained.Count == 0 ? query.ReplaceNode(original, replayCall) : query.ReplaceNodes(operands, (node, updated) =>
            node == original ? replayCall : retained[node.Span].WithTriviaFrom(updated));
    }

    private static string TemporalSnapshot(string method, string value)
    {
        string freeze = method switch
        {
            nameof(Sql.Date) or nameof(Sql.LocalDate) => $"Date({value})",
            nameof(Sql.Time) => $"Time({value}, legacy: true)",
            nameof(Sql.LocalTime) => $"Time({value}, legacy: false)",
            nameof(Sql.Timestamp) => $"Timestamp({value}, legacy: true)",
            nameof(Sql.LocalDateTime) => $"Timestamp({value}, legacy: false)",
            nameof(Sql.Instant) => $"Zoned({value}, instant: true)",
            nameof(Sql.OffsetDateTime) => $"Zoned({value}, instant: false)",
            nameof(Sql.OffsetTime) => $"OffsetTime({value})",
            nameof(Sql.OffsetTimeNullable) => $"NullableOffsetTime({value})",
            nameof(Sql.CurrentTimestamp) or nameof(Sql.CurrentLocalDateTime) => $"Precision({value})",
            _ => throw RewriteVerifier.Invalid("Unknown temporal capture operation.")
        };
        return Orm + "Compilation.CompiledTemporalValues." + freeze;
    }

}
