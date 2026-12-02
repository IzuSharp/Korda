using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class StructuralInputPlanner
{
    internal static StructuralInputQuery? ProveOuterPage(IInvocationOperation call, MethodBinding method, KnownMethodMatcher matcher)
    {
        if (method is not { ResultRuleId: "query.tail", ParameterRoles: [{ Role: ArgumentRole.SqlChild }, { Role: ArgumentRole.RuntimeValue }] } ||
            method.OperationId is not ("query.limit" or "query.offset") || call.TargetMethod.Parameters[1].Type.SpecialType != SpecialType.System_Int32 ||
            method.SemanticRecipeId != $"Korda.Orm.QueryOperations.{call.TargetMethod.Name}" ||
            method.ReplayRecipeId != $"Korda.Orm.Compilation.CompiledSqlReplay.{call.TargetMethod.Name}") return null;
        var receiver = call.Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
        var count = call.Arguments.Single(argument => argument.Parameter!.Ordinal == 1);
        if (receiver.Value is not IInvocationOperation querySource || matcher.Match(querySource.TargetMethod).Binding is not { } queryMethod ||
            !StructuralQueryCompiler.IsStructural(querySource, queryMethod, matcher, out var inputs) || !inputs.IsEmpty ||
            StructuralQueryCompiler.Prove(querySource, matcher, out _) is not { Statement: Query<object> query } source ||
            !ReferenceEquals(query.Captured, ParameterValues.Empty)) return null;
        var type = SqlTypes.Int32;
        var parameter = new Field<int>(type, SqlSemanticBuilder.Parameter(new SlotId(1), type.Descriptor), ParameterValues.Empty);
        var result = method.OperationId == "query.limit" ? query.Limit(parameter) : query.Offset(parameter);
        return new(call, call, method, call.Arguments, [new(0, count, type.Descriptor, StructuralInputType.PageCount)],
            result, source.Recipes.Add(method.ReplayRecipeId))
        {
            RelationCount = source.RelationCount, SurroundingTables = source.TableReads, ReceiverOperations = source.ReceiverOperations
        };
    }

    internal static StructuralInputQuery? Prove(IInvocationOperation root, ImmutableArray<IInvocationOperation> calls, KnownMethodMatcher matcher,
        SemanticModel model, out ScalarProblem? problem)
    {
        problem = new(root, "ORMPC004", "The query requires one reachable fixed-layout invocation and closed surrounding expressions.");
        if (calls.Length == 0) return null;
        var call = calls[0];
        if (calls.Length == 1 && matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "reference.records" } navigation)
            return NameInspectionLiteral.NavigationInputs(root, call, navigation, matcher, model, out problem);
        SamplingInputPair? sample = null;
        SubqueryRecordLower? recordLower = null;
        if (calls.Length != 1)
        {
            if (calls is not [var last, var first] || !ReferenceEquals(last.Instance, first) ||
                matcher.Match(first.TargetMethod).Binding is not { } firstMethod) return null;
            var lastRule = matcher.Match(last.TargetMethod).Binding?.ResultRuleId;
            if (lastRule == "relation.captured-seed" && firstMethod.ResultRuleId == "relation.captured-sample")
                sample = new(first, firstMethod);
            else if (lastRule == "subquery.record-comparison" && firstMethod.ResultRuleId == "subquery.record-comparison" &&
                last.TargetMethod.Name == nameof(SelectBetweenStep<int>.And) && first.TargetMethod.Name is
                    nameof(ExtendedRelationalOperations.Between) or nameof(ExtendedRelationalOperations.NotBetween) or
                    nameof(ExtendedRelationalOperations.BetweenSymmetric) or nameof(ExtendedRelationalOperations.NotBetweenSymmetric))
                recordLower = new(first, firstMethod);
            else return null;
        }
        if (call.Syntax.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(lambda => root.Syntax.Span.Contains(lambda.Span)) ||
            StructuralQueryCompiler.InputBinding(call, matcher) is not { ResultRuleId: "window.captured" or "relation.record-column" or "relation.record-values" or "relation.array-values" or "subquery.record-comparison" or "aggregate.captured-separator" or "subquery.captured-comparison" or "relation.captured-series" or "relation.captured-sample" or "relation.captured-seed" or "comparison.fixed-records" or "conditional.captured" or "text.captured" or "comparison.fixed-values" or "comparison.fixed-tokens" or "comparison.staged-upper" or "aggregate.captured-percentile" or "document.table-input" or "comparison.captured" or "comparison.captured-array" or "temporal.captured" or "array.captured-value" or "array.captured" or "atom.erased-value" or "atom.frozen-value" or "atom.converted-value" or "atom.replaced-value" or "atom.replaced-converted" or "document.captured-access" or "document.captured-change" or "document.captured-query" or "document.captured-constructor" or "xml.captured-text" or "xml.captured-value" or "sequence.captured-size" } binding) return null;
        if (binding.ResultRuleId is "atom.erased-value" or "atom.frozen-value" or "atom.converted-value" or "atom.replaced-value" or "atom.replaced-converted" &&
            (matcher.Match(root.TargetMethod).Binding?.OperationId != "select.projection" ||
                root.Arguments is not [var projection] || !ReferenceEquals(projection.Value, call))) return null;
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes) { CapturedCall = call, RecordSourceModel = model, CapturedSampleSize = sample?.Size, CapturedRecordLower = recordLower?.Call };
        try
        {
            if (reader.Read(root, root.Type!) is not Query<object> query || !reader.IncludesStructuralQuery ||
                reader.CapturedSlots.IsDefault || !ReferenceEquals(query.Captured, ParameterValues.Empty)) return null;
            bool sampling = binding.ResultRuleId is "relation.captured-sample" or "relation.captured-seed";
            bool predicateSubject = binding is { ResultRuleId: "comparison.captured", EvaluationRecipeId: "capture.after-inputs" };
            bool externalTableReads = binding.ResultRuleId is "aggregate.captured-percentile" or "aggregate.captured-separator" or "document.captured-query" &&
                reader.TableReads.All(read => !call.Syntax.Span.Contains(read.Syntax.Span));
            if (!sampling && !externalTableReads && binding.ResultRuleId != "window.captured" && reader.TableReads.Count != 0 &&
                (binding.ResultRuleId != "relation.record-column" || call.Instance is not ILocalReferenceOperation retained ||
                 reader.TableReads.Any(read => !SymbolEqualityComparer.Default.Equals(read.Local, retained.Local)))) return null;
            if (sampling || predicateSubject && ids.Used != 0)
            {
                // The receiver runs in its original source position on a hit. It owns any relation IDs
                // it allocates. Any other allocation in this query needs a separately ordered barrier.
                var first = sample?.Size ?? call;
                var subject = first.Instance ?? first.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
                using var receiverIds = new RelationId.AllocationScope();
                var receiverReader = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>());
                var receiver = receiverReader.Read(subject, subject.Type!);
                if ((sampling ? receiver is not TableLike : receiver is not IField) || receiverIds.Used != ids.Used) return null;
            }
            else if (binding.ResultRuleId is "relation.captured-series" or "relation.array-values" or "relation.record-values")
            {
                // Each relation is allocated once, after all raw operands have been frozen.
                if (ids.Used != 1) return null;
            }
            else if (binding.ResultRuleId == "document.table-input")
            {
                // As allocates the row source after its document has been evaluated and captured.
                // No other allocation may cross this capture boundary.
                if (ids.Used != 1 || call.Parent is not IInvocationOperation alias ||
                    matcher.Match(alias.TargetMethod).Binding?.ReplayRecipeId != "Korda.Orm.DocumentTableSource.As") return null;
            }
            else if (ids.Used != 0 && (binding.ResultRuleId != "sequence.captured-size" || !ReferenceEquals(root, call))) return null;
            foreach (var slot in reader.CapturedSlots)
                if (ClrIdentityBuilder.FromSymbol(slot.Carrier, model.Compilation) != slot.Descriptor.ClrIdentity)
                    return null;
            if (reader.IncludesArrayLambda || reader.IncludesTypedAtom) QueryValidator.Validate(query.Node);
            problem = null;
            return new(root, call, binding, [.. call.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue)],
                reader.CapturedSlots, query, recipes.ToImmutable()) { ReceiverOperations = reader.ReceiverOperations.ToImmutable(), ClosedComparisonType = predicateSubject && ids.Used == 0 && reader.CapturedSlots is [var onlySlot] &&
                    ScalarValueType.Find(onlySlot.Carrier) is { } scalar && onlySlot.Descriptor == scalar.Descriptor ? scalar.Member : null,
                RelationCount = sampling || predicateSubject ? 0 : ids.Used, MembershipList = reader.MembershipList, SamplingPair = sample, RecordLower = recordLower,
                SurroundingTables = [.. reader.TableReads.Where(local => !call.Syntax.Span.Contains(local.Syntax.Span))] };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        {
            problem = new(call, "ORMPC008", error.Message);
        }
        return null;
    }
}

internal sealed partial class ScalarExpressionPlanner
{
    internal void FreezeStructuralInputs(StructuralInputQuery source)
    {
        if (!source.RoutineValues.IsEmpty)
        {
            foreach (var value in source.RoutineValues)
                if (Build(value) is null) throw new InvalidOperationException("A previously proved routine input lost its capture.");
            return;
        }
        int? previousCapture = null, sizeGroup = null;
        if ((source.SamplingPair?.Size ?? source.RecordLower?.Call) is { } prior)
        {
            sizeGroup = nextGroup;
            FreezeStructuralInputs(source with { SamplingPair = null, RecordLower = null, Call = prior, Method = source.SamplingPair?.SizeMethod ?? source.RecordLower!.Binding,
                Arguments = prior.Arguments, Slots = [source.Slots[0]] });
            previousCapture = Steps.Count - 1;
            source = source with { Slots = [source.Slots[1]] };
        }
        var operation = RuntimeValuePlanner.Describe(source.Call, source.Method, model, token);
        var raw = source.Method.ParameterRoles.Where(r => StructuralInputQuery.IsRaw(r.Role)).Select(r => r.ParameterOrdinal).ToHashSet();
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        if ((source.Method.ResultRuleId is "relation.record-column" or "relation.captured-seed" or "array.captured-value" || source.RecordLower is not null) && source.Call.Instance is { Type: { } receiverType } receiver &&
            receiver.Syntax is ExpressionSyntax expression)
        {
            int index = Steps.Count;
            Steps.Add(new(index, EvaluationStepKind.Value, expression.Span, previousCapture.HasValue ? [previousCapture.Value] : [], receiverType));
            inputs.Add(new(0, index, sizeGroup.HasValue ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier, receiverType, receiver, expression.Span,
                model.GetConversion(expression, token), -1, null, sizeGroup, null));
        }
        foreach (var argument in source.Arguments)
        {
            var kind = !raw.Contains(argument.Parameter!.Ordinal) ? EvaluationInputKind.Barrier :
                source.Method.ResultRuleId is "atom.frozen-value" or "relation.record-values" or "comparison.fixed-tokens" ? EvaluationInputKind.ExistingCapture : EvaluationInputKind.RawValue;
            if (argument is { ArgumentKind: ArgumentKind.ParamCollection, Value: ICollectionExpressionOperation expanded } &&
                source.Method.ResultRuleId == "comparison.fixed-values" && argument.Parameter!.Type is INamedTypeSymbol { TypeArguments: [var item] })
            {
                for (int i = 0; i < expanded.Elements.Length; i++)
                {
                    var element = expanded.Elements[i];
                    var elementSyntax = RuntimeValuePlanner.ExpandedExpression(argument, element);
                    int step = Steps.Count;
                    Steps.Add(new(step, EvaluationStepKind.Value, elementSyntax.Span, [], item));
                    inputs.Add(new(inputs.Count, step, kind, item, element, elementSyntax.Span, model.GetConversion(elementSyntax, token),
                        argument.Parameter.Ordinal, i, null, null));
                }
                continue;
            }
            if (source.Slots.FirstOrDefault(s => ReferenceEquals(s.Argument, argument) && s.DocumentValue is not null)?.DocumentValue is { } nestedDocument)
            {
                // Sql.Value freezes the document while this argument is evaluated, before later named arguments.
                int index = Steps.Count;
                Steps.Add(new(index, EvaluationStepKind.Capture, nestedDocument.Value.Syntax.Span, [], nestedDocument.Parameter!.Type));
                inputs.Add(new(inputs.Count, index, EvaluationInputKind.ExistingCapture, nestedDocument.Parameter.Type,
                    nestedDocument.Value, nestedDocument.Value.Syntax.Span, model.GetConversion(RuntimeValuePlanner.SourceExpression(nestedDocument), token),
                    argument.Parameter.Ordinal, null, null, null));
                continue;
            }
            inputs.Add(Input(argument, operation, inputs.Count, kind, [], null));
        }
        // Each fresh sequence is a single C# operand. Its elements are snapshotted
        // only after all C# arguments, in the order used by the ordinary array body.
        var contracts = model.Compilation.SourceModule.ReferencedAssemblySymbols.Single(a => a.Name == "Korda.Orm.Contracts");
        bool pageCount = source.Slots is [{ TypeSource: StructuralInputType.PageCount }];
        string snapshot = pageCount ? nameof(ParameterCapture.NonNegativeInt32) :
            source.Method.ResultRuleId == "comparison.fixed-tokens" ? nameof(ParameterCapture.FreezeList) : nameof(ParameterCapture.Capture);
        var capture = source.NavigationCells.IsDefault ? contracts.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers(snapshot).OfType<IMethodSymbol>().Single() :
            model.Compilation.GetTypeByMetadataName("Korda.Orm.Compilation.CompiledSqlValues")!.GetMembers(nameof(Korda.Orm.Compilation.CompiledSqlValues.RecordParameter)).OfType<IMethodSymbol>().Single(m => m.Arity == 2);
        var steps = ImmutableArray.CreateBuilder<int>();
        var result = ImmutableArray.CreateBuilder<GroupResultSlot>();
        foreach (var slot in source.Slots)
        {
            var carrier = slot.Carrier;
            int index = Captures.Count, step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Capture, source.Call.Syntax.Span, [.. inputs.Select(i => i.EvaluationStepOrdinal), .. steps], carrier));
            var descriptor = Metadata(carrier, model.Compilation, slot.Descriptor);
            string? reader = source.RetainedValuesTable is not null ? nameof(Korda.Orm.Compilation.CompiledSqlReplay.ReadRetainedValuesInput) :
                source.Method.ResultRuleId switch
                {
                    "relation.record-column" => nameof(Korda.Orm.Compilation.CompiledSqlReplay.ReadRetainedRecordInput),
                    "relation.record-values" => nameof(Korda.Orm.Compilation.CompiledSqlReplay.ReadRecordTableCell),
                    _ => null
                };
            var captureMethod = reader is null ? capture : model.Compilation.GetTypeByMetadataName("Korda.Orm.Compilation.CompiledSqlReplay")!
                .GetMembers(reader).OfType<IMethodSymbol>().Single();
            var closedCapture = pageCount ? captureMethod : source.NavigationCells.IsDefault ? captureMethod.Construct(carrier) :
                captureMethod.Construct(((INamedTypeSymbol)source.NavigationCells[index].Record.Local.Type).TypeArguments[0], carrier);
            int ordinal = slot.Argument.Parameter!.Ordinal;
            IOperation capturedExpression = slot.DocumentValue?.Value ?? slot.Argument.Value;
            if (source.RetainedValuesTable is { } retained)
            {
                capturedExpression = retained;
                ordinal = source.Arguments.Single().Parameter!.Ordinal;
            }
            else if (source.Method.ResultRuleId == "relation.record-column")
            {
                capturedExpression = source.Call.Instance!;
                ordinal = -1;
            }
            else if (slot.Argument is { ArgumentKind: ArgumentKind.ParamCollection, Value: ICollectionExpressionOperation collection } && slot.ElementIndex is int element)
                capturedExpression = collection.Elements[element];
            Captures.Add(new(index, carrier, descriptor, capturedExpression, operation, ordinal, closedCapture, null, step, result.Count));
            result.Add(new(result.Count, index, carrier, descriptor));
            steps.Add(step);
        }
        int group = nextGroup++;
        groups.Add(new(group, operation, source.Call.Syntax.Span, null, inputs.ToImmutable(), source.Method.EvaluationRecipeId,
            steps.ToImmutable(), new(group, GroupName(group), result.ToImmutable())));
    }
}
