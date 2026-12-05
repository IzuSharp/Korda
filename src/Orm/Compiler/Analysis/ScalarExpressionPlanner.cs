using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record ScalarProblem(IOperation Origin, string Code, string Reason);

internal sealed partial class ScalarExpressionPlanner(SemanticModel model, QuerySite site, KnownMethodMatcher matcher, CancellationToken token, DtoProjection? dto = null)
{
    internal bool RetainsCaptureTypeAtSource { get; init; }

    internal SqlTypeDescriptor Int32Descriptor { get; } = Metadata(model.Compilation.GetSpecialType(SpecialType.System_Int32), model.Compilation);
    internal SqlTypeDescriptor TextDescriptor { get; } = Metadata(model.Compilation.GetSpecialType(SpecialType.System_String), model.Compilation);

    private static SqlTypeDescriptor Metadata(ITypeSymbol carrier, Microsoft.CodeAnalysis.Compilation compilation, SqlTypeDescriptor? builtin = null)
    {
        builtin ??= (ScalarValueType.Find(carrier) ?? DocumentScalar.Find(carrier))!.Descriptor;
        var identity = ClrIdentityBuilder.FromSymbol(carrier, compilation);
        return SqlTypeDescriptor.FromMetadata(builtin.Id, identity, builtin.Nullability, builtin.Facets);
    }

    internal ImmutableArray<EvaluationStep>.Builder Steps { get; } = ImmutableArray.CreateBuilder<EvaluationStep>();
    internal ImmutableArray<CaptureSlot>.Builder Captures { get; } = ImmutableArray.CreateBuilder<CaptureSlot>();
    private readonly List<EvaluationGroup> groups = [];
    internal ImmutableArray<EvaluationGroup> Groups => [.. groups.OrderBy(g => g.GroupId)];
    internal ScalarProblem? Problem { get; private set; }
    private int nextGroup;

    internal void TerminalArgument(IArgumentOperation argument) =>
        Steps.Add(new(Steps.Count, EvaluationStepKind.TerminalArgument, RuntimeValuePlanner.SourceExpression(argument).Span,
            [], argument.Parameter!.Type));

    internal ScalarExpressionPlan? Build(IOperation expression, int? parentGroup = null)
    {
        token.ThrowIfCancellationRequested();
        if (expression is not IInvocationOperation call)
            return Reject(expression, "ORMPC003", "The SQL field has no proved construction.");
        var (binding, error) = matcher.Match(call.TargetMethod);
        if (error == "ORMPC002" && FluentFrontend.IsApplicationOperation(model, call))
            return Reject(call, "ORMPC003", "An application call owns the field construction.");
        if (error is not null) return Reject(call, error, "The field needs one exact catalogue binding.");
        if (binding!.ReplayRecipeId is null)
            return Reject(call, "ORMPC012", "The field has no frozen replay recipe.");

        var field = model.Compilation.GetTypeByMetadataName("Korda.Orm.Field`1");
        string? id = binding.OperationId;
        if (ArithmeticRecipe.IsUnaryPlus(binding))
            return Composite(call, binding, field, 1, false, parentGroup, scalarOperands: true);
        if (id == "query.order" && (call.Parent?.Parent?.Syntax == site.Root.Syntax ||
            call.Parent?.Parent is IInvocationOperation cursor && QueryOrderProof.Cursor(cursor.TargetMethod) && cursor.Parent?.Parent?.Syntax == site.Root.Syntax) &&
            NameInspectionLiteral.ReadOrderedQuery(call, matcher) is { } ordered)
        {
            foreach (var read in ordered.Reads.OrderBy(r => r.Syntax.SpanStart))
                Steps.Add(new(Steps.Count, EvaluationStepKind.SchemaBarrier, read.Syntax.Span, [], read.Type));
            return new(binding, call, ordered, null, [], []) { ConstantBindings = ordered.Methods };
        }
        if (id is "select.from" or "select.where" && NameInspectionLiteral.IsScopedRowQuery(call))
        {
            string reason = "ORMPC003";
            if (parentGroup is not null || NameInspectionLiteral.ReadScopedQuery(call, matcher, out reason) is not { } physical)
                return Reject(call, reason, "The physical columns and row comparison must belong to the same retained relation.");
            foreach (var read in physical.Reads.OrderBy(r => r.Syntax.SpanStart))
                Steps.Add(new(Steps.Count, EvaluationStepKind.SchemaBarrier, read.Syntax.Span, [], read.Type));
            return new(binding, call, physical, null, [], []) { ConstantBindings = physical.Methods.RemoveAt(physical.Methods.Length - 1) };
        }
        if (id is "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown" or "atom.a04.noCondition" && call.Arguments.IsEmpty)
            return new(binding, call, null, null, [], []);
        if ((id is "document.is-json" or "document.is-not-json" ||
            binding.SemanticRecipeId == "Korda.Orm.JsonModelOperations.WithIsJsonField") &&
            call.TargetMethod.TypeArguments is [var documentOperand] && documentOperand.SpecialType != SpecialType.System_String && DocumentScalar.Find(documentOperand) is null)
            return Reject(call, "ORMPC012", "The JSON test requires a proved text or document operand.");
        if (id is "atom.a04.isTrue" or "atom.a04.isFalse" &&
            (call.TargetMethod.TypeArguments is not [var truthCarrier] || ScalarValueType.Find(truthCarrier)?.Descriptor.Id.Value
                is not ("boolean" or "int16" or "int32" or "int64" or "float64" or "decimal" or "text")))
            return Reject(call, "ORMPC012", "This truth test requires a proved Boolean, numeric or text operand.");
        if (id == "model.a04.operatormetadata.identity.connective")
        {
            var argument = call.Arguments.Single();
            if (argument.Value.ConstantValue is not { HasValue: true, Value: int value })
                return Reject(argument.Value, "ORMPC004", "The Boolean identity requires a constant connective.");
            if (!Enum.IsDefined((ConditionOperator)value))
                return Reject(argument.Value, "ORMPC008", "The connective has no SQL Boolean identity.");
            var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
            var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
            inputs.Add(Input(argument, operation, 0, EvaluationInputKind.Barrier, [], null));
            FinishGroup(call, binding, operation, inputs, nextGroup++, parentGroup);
            return new(binding, call, (ConditionOperator)value, null, [], []);
        }
        if (binding.ResultRuleId == "window.captured" || binding.ResultRuleId == "window.closed" && call.TargetMethod.Name == "Over")
            return BuildValueWindow(call, binding, parentGroup);
        if (ScalarModelSlot.Operand(binding) is not null)
            return Composite(call, binding, field, 1, false, parentGroup, scalarOperands: true);
        if (id is "model.a00.field-operand.typed" or "declared.condition") return Witness(call, binding, parentGroup);
        if (BooleanRecipe.HasSubquery(id) && (call.TargetMethod.TypeArguments is not [var row] ||
            ScalarValueType.Find(row) is null && !(id is "atom.a05.exists" or "atom.a05.notExists" && FixedRowComparison.IsDynamicRecord(row))))
            return Reject(call, "ORMPC012", "The subquery requires a proved scalar row identity.");
        if (id?.StartsWith("model.a03.castmodel.", StringComparison.Ordinal) == true) return CastModel(call, binding, parentGroup);
        if (ScalarFieldModel.Matches(binding))
        {
            if (call.TargetMethod.TypeArguments is not [var modelCarrier] || ScalarValueType.Find(modelCarrier) is not { } modelType)
                return Reject(call, "ORMPC012", "This conditional model requires a closed SQL field type.");
            var operands = Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
            return operands is null ? null : operands with { ConstantValue = new ScalarFieldModel(modelType) };
        }
        if (ScalarCaseStage.Matches(id)) return CaseStage(call, binding, parentGroup);
        if (ConditionalFieldRecipe.Matches(binding))
        {
            if (call.TargetMethod.TypeArguments.Any(t => ScalarValueType.Find(t) is null))
                return Reject(call, "ORMPC012", "The conditional operation requires known scalar input and result carriers.");
            var plan = ConditionalFieldRecipe.Raw(binding) ? RawConditional(call, binding, parentGroup) :
                Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup, scalarOperands: true);
            if (plan is null || call.Type is not INamedTypeSymbol { TypeArguments: [{ SpecialType: SpecialType.System_String }] }) return plan;
            try
            {
                var compiler = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
                return plan with { ConditionalResult = compiler.Text(plan).TypeDescriptor };
            }
            catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
        }
        if (ScalarConditional.Matches(id)) return Conditional(call, binding, parentGroup);
        if (id == "comparison.quantified" && call.TargetMethod.Name is "Any" or "All" && call.TargetMethod.TypeArguments is [{ SpecialType: SpecialType.System_String }])
        {
            var q = Composite(call, binding, null, 1, false, parentGroup);
            if (q is null || q.Operands[0].IsQuery) return q;
            return Reject(call, "ORMPC004", "A quantified pattern needs a proved scalar query.");
        }
        if (ScalarPattern.Matches(binding)) return Pattern(call, binding, parentGroup);
        if (ScalarConversion.IsOperation(id)) return Conversion(call, binding, parentGroup);
        if (id == "model.a04.sql.condition") return Record(call, binding, parentGroup);
        if (BooleanRecipe.IsMap(binding)) return Map(call, binding, parentGroup);
        if (BooleanRecipe.IsFold(binding) || BooleanRecipe.IsDeclaredText(id)) return Fold(call, binding, parentGroup);
        if (BooleanRecipe.Arity(id) is int arity)
            return Composite(call, binding, null, arity, false, parentGroup);
        if (id is "select.projection" or "select.distinct-projection" && binding.ResultRuleId == "projection.row" &&
            FixedRowComparison.RowSubqueryKind(call.TargetMethod.ReturnType) == "Query")
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id is "select.projection" or "select.distinct-projection" or "select.where")
            return Composite(call, binding, null, id == "select.where" ? 2 : 1, false, parentGroup);
        if (id == "advanced.range.contains")
        {
            var plan = Composite(call, binding, null, 2, false, parentGroup);
            if (plan is null) return null;
            return plan.Operands[0].Declaration?.Member is nameof(AdvancedTypeCatalog.Int4Range) or nameof(AdvancedTypeCatalog.Int8Range)
                ? plan : Reject(call, "ORMPC012", "Range membership requires a proved integer range declaration.");
        }
        if (id == "pg-type.range-contains")
        {
            var descriptor = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var declaration = PostgresDeclarationFactory.Resolve(descriptor.Value, matcher, model.Compilation, out var factory);
            if (declaration is null || ScalarValueType.Find(call.TargetMethod.TypeArguments[1]) is null)
                return Reject(call, "ORMPC012", "The PostgreSQL range declaration and element must have closed recipes.");
            if (declaration.DriverRange is null && declaration.Member is not (nameof(AdvancedTypeCatalog.Int4Range) or nameof(AdvancedTypeCatalog.Int8Range)))
                return Reject(call, "ORMPC008", SqlSemanticBuilder.TypeMismatch("RangeContains").Message);
            var planned = Composite(call, binding, null, 3, false, parentGroup, rangeDeclaration: declaration);
            return planned is null ? null : planned with { ConstantBindings = factory };
        }
        if (id == "row.record" && call.TargetMethod.ContainingType is { Name: "SqlTableRow", Arity: 1 } &&
            call.TargetMethod.Name == nameof(SqlTableRow<int>.Record))
            return BuildTableRecord(call, binding, parentGroup);
        if (id == "nested.multiset" && NameInspectionLiteral.TableCollection(call.TargetMethod))
        {
            if (dto?.OutputFields is not [{ Field: var member }] || member.Syntax != call.Syntax)
                return Reject(call, "ORMPC003", "A retained table collection requires its mapped source projection.");
            if (NameInspectionLiteral.ReadTableBag(call, matcher, out var diagnostic) is not { } bag)
                return Reject(call, diagnostic, "The nested collection needs a closed, unchanged table row declaration.");
            Steps.Add(new(Steps.Count, EvaluationStepKind.SchemaBarrier, bag.Source.Syntax.Span, [], bag.Source.Type!));
            return new(binding, call, bag, null, [], []);
        }
        if (id == "select.projection" && call.TargetMethod.Name == nameof(Sql.SelectDynamic) &&
            call.TargetMethod.Parameters is [var dynamicFields] && FixedRowComparison.FieldSequence(dynamicFields.Type) is not null)
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id == "model.n01.multisetsource.read-query" && NestedQueryProof.Recovery(call.TargetMethod))
        {
            if (NestedQueryProof.OriginalQuery(call, matcher) is null || call.Arguments is not [{ Value: IInvocationOperation suppliedProjection }] ||
                matcher.Match(suppliedProjection.TargetMethod).Binding?.OperationId != "select.projection-shape")
                return Reject(call, "ORMPC003", "Recovering a multiset requires its original query and an explicit projection.");
            return Composite(call, binding, null, 1, false, parentGroup);
        }
        if (id == "model.n01.multiset.read-table" && call.Arguments is [{ Value: IInvocationOperation nested }] && NestedQueryProof.Collection(nested.TargetMethod))
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id == "select.projection-shape" && call.Parent is IArgumentOperation { Parent: IInvocationOperation recovery } &&
            NestedQueryProof.Recovery(recovery.TargetMethod))
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id == "select.projection-shape" && (dto?.WholeProject?.Syntax == call.Syntax || dto is not null && dto.NestedProjects.Any(p => p.Syntax == call.Syntax)))
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id == "select.projection-shape" && call.TargetMethod.TypeArguments is [INamedTypeSymbol shape] &&
            FixedRowComparison.IsRecord(shape) && shape.Arity == 1 && call.TargetMethod.Parameters is [var allFields] &&
            FixedRowComparison.FieldSequence(allFields.Type) is not null)
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id is "select.projection" or "select.distinct-projection" && binding.ResultRuleId == "projection.row" &&
            FixedRowComparison.RowSubqueryKind(call.TargetMethod.ReturnType) == "Query")
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id is "select.projection" or "select.distinct-projection" or "select.where" or "atom.a04.and" or "atom.a04.or" or "atom.a04.not")
            return Composite(call, binding, null, id is "select.projection" or "select.distinct-projection" or "atom.a04.not" ? 1 : 2, false, parentGroup);
        if (id is "query.limit" or "query.offset" && call.TargetMethod.ContainingType.Name == "CompiledSqlReplay")
            return BuildFrozenPage(call, binding, parentGroup);
        if (id == "query.limit" && call.TargetMethod.ContainingType.Name == nameof(QueryOrderModel) &&
            call.TargetMethod.Parameters is [_, { Type.Name: nameof(PageCount) }, { Type.Name: nameof(PageCount) }])
            return BuildPagePair(call, binding, parentGroup);
        if (QueryOrderProof.Page(id))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (QueryOrderProof.Set(id)) return Composite(call, binding, null, 2, false, parentGroup);
        if (id == "query.seek" && QueryOrderProof.Cursor(call.TargetMethod))
        {
            if (!QueryOrderProof.ErasedCursor(call.TargetMethod) && call.TargetMethod.Parameters.Skip(1).Any(p => !QueryOrderProof.ScalarCursorInput(p.Type) &&
                FixedRowComparison.FieldSequence(p.Type) is null && p.Type is not INamedTypeSymbol { Name: "Field", Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts" }))
                return Reject(call, "ORMPC012", "The cursor needs a statically typed SQL field or scalar.");
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        }
        if (id == "order.preference") return BuildPreference(call, binding, parentGroup);
        if (id == "order.key" || id == "query.order" && QueryOrderProof.Supported(call.TargetMethod))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id is "nested.multiset" or "nested.collect" && NestedQueryProof.Collection(call.TargetMethod))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id == "row.components" && ScalarFieldCompiler.OperandRead(call.TargetMethod))
        {
            bool multisetFields = call.Instance is IPropertyReferenceOperation { Property.GetMethod: { } getter, Instance: IInvocationOperation get } &&
                matcher.Match(getter).Binding?.OperationId == "model.n01.multisetsource.read-fields" &&
                matcher.Match(get.TargetMethod).Binding?.OperationId == "model.n01.multiset.read-table";
            if (!multisetFields && (call.Instance is not IInvocationOperation receiver || receiver.TargetMethod.ContainingType.Name != nameof(ExtendedRowOperations) ||
                receiver.TargetMethod.Name is not (nameof(ExtendedRowOperations.GetNullTestRow) or nameof(ExtendedRowOperations.GetRow))))
                return Reject(call, "ORMPC003", "The typed operand requires a proved original set of row fields.");
            return Composite(call, binding, null, 2, false, parentGroup);
        }
        if (id is "model.n01.rowisnull.read-field" or "model.n01.multisetagg.read-row")
        {
            if (call.Arguments is not [{ Value: IInvocationOperation source }]) return Reject(call, "ORMPC003", "The original row was not proved.");
            bool supported = id == "model.n01.rowisnull.read-field" ? matcher.Match(source.TargetMethod).Binding?.OperationId == "row.null-test" :
                FixedRowComparison.PositionalAggregate(source.TargetMethod) || ScalarFieldCompiler.VariableAggregate(source.TargetMethod) ||
                RowMappingProof.Positional(source.TargetMethod) || RowMappingProof.RuntimeDegree(source.TargetMethod);
            if (!supported) return Reject(call, "ORMPC012", "This row-model source has no frozen field proof.");
            return Composite(call, binding, null, 1, false, parentGroup);
        }
        if (id == "model.e07.withAggregateFields" && DtoProjectionProof.CollectionFields(call, matcher))
            return Composite(call, binding, null, 2, false, parentGroup);
        if (id is "nested.multiset-agg" or "nested.multiset-agg-distinct" && ScalarFieldCompiler.VariableAggregate(call.TargetMethod))
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id == "metadata.a01.field.as" && call.TargetMethod.Parameters is [_, { Type.SpecialType: SpecialType.System_String }] &&
            call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is IInvocationOperation aliased &&
            (RowMappingProof.RuntimeDegree(aliased.TargetMethod) || call.Parent?.Parent is IInvocationOperation projection &&
                matcher.Match(projection.TargetMethod).Binding?.OperationId is "select.projection" or "select.distinct-projection" &&
                call.TargetMethod.TypeArguments is [var projectedCarrier] && ScalarValueType.Find(projectedCarrier) is not null))
            return Composite(call, binding, null, 2, false, parentGroup);
        if (id == "row.static-mapping" && RowMappingProof.Matches(call.TargetMethod) ||
            id == "metadata.a01.row.field" && (RowMappingProof.Positional(call.TargetMethod) || RowMappingProof.RuntimeDegree(call.TargetMethod)))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (binding.ReplayRecipeId == "Korda.Orm.Nested.Optional")
            return Reject(call, "ORMPC004", "A keyed optional row requires a proved FROM relation.");
        if (id is "nested.row" or "nested.optional-row" or "nested.multiset-agg" or "nested.multiset-agg-distinct" && DtoProjectionProof.DeclaredNested(call.TargetMethod))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id is "nested.multiset-agg" or "nested.multiset-agg-distinct" && FixedRowComparison.PositionalAggregate(call.TargetMethod))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id == "row.collector") return Collector(call, binding, parentGroup);
        if (FixedRowComparison.IsOperation(id))
        {
            if (!FixedRowComparison.Supports(binding, call.TargetMethod))
                return Reject(call, "ORMPC012", "The row operation requires fixed SQL fields with typed scalar recipes.");
            var plannedRow = Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
            if (plannedRow is null || !FixedRowComparison.DegreeAccessor(call.TargetMethod)) return plannedRow;
            var fields = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            try { return plannedRow with { ConstantValue = fields.Row(plannedRow.Operands.Single()).Types.Length }; }
            catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
        }
        if (DocumentScalar.HasOperandRoutes(binding))
        {
            var modelPlan = Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
            if (modelPlan is null) return null;
            var source = modelPlan.Operands[0].Binding.OperationId;
            string? documentReceiver = source switch
            {
                "document.json-array-length" or "document.json-key-exists" or
                "model.e13.jsonarraylength.replace-field" or "model.e13.jsonkeyexists.replace-key" or
                "model.e13.jsonkeyexists.replace-json" => "json",
                "document.jsonb-array-length" or "document.jsonb-key-exists" or
                "model.e13.jsonbarraylength.replace-field" or "model.e13.jsonbkeyexists.replace-key" or
                "model.e13.jsonbkeyexists.replace-json" => "jsonb",
                "document.is-json" or "model.e13.isjson.replace-field" => "isjson",
                "document.is-not-json" or "model.e13.isnotjson.replace-field" => "isnotjson",
                _ => null
            };
            var route = binding.ReceiverOperations.SingleOrDefault(item => item.ReceiverKind == documentReceiver);
            if (route is null) return Reject(call, "ORMPC008", "This document accessor cannot inspect the proved receiver.");
            return modelPlan with { Binding = binding with { OperationId = route.OperationId, AvailabilityId = route.AvailabilityId } };
        }
        if (DocumentScalar.ModelRead(id) || DocumentScalar.ModelReplace(id))
        {
            if (call.TargetMethod.TypeArguments.Any(t => (ScalarValueType.Find(t) ?? DocumentScalar.Find(t)) is null))
                return Reject(call, "ORMPC012", "The document accessor requires statically typed operands.");
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        }
        if (DocumentOption.Matches(id) || DocumentOption.StartsDefault(call.TargetMethod))
        {
            bool staged = DocumentOption.DefaultStep(call.TargetMethod);
            if (staged && (call.Instance is not IInvocationOperation builder || !DocumentOption.StartsDefault(builder.TargetMethod)))
                return Reject(call, "ORMPC003", "The JSON_VALUE default requires its original fallback construction.");
            var carrierType = staged ? call.TargetMethod.ContainingType.TypeArguments[0] : call.TargetMethod.TypeArguments.FirstOrDefault();
            if (carrierType is null ||
                (ScalarValueType.Find(carrierType) ?? DocumentScalar.Find(carrierType)) is not { } source)
                return Reject(call, "ORMPC012", "The document option requires a known input carrier.");
            string? member = null;
            if (id == "document.returning")
            {
                var descriptor = call.Arguments.Single(a => a.Parameter?.Ordinal == 1);
                if (ScalarValueType.Find(call.TargetMethod.TypeArguments[^1]) is not { } target)
                    return Reject(descriptor.Value, "ORMPC012", "The SQL/JSON result carrier has no static descriptor.");
                member = target.Carrier == SpecialType.System_String && KnownDescriptor(model, descriptor.Value, nameof(SqlTypes.NullableText))
                    ? nameof(SqlTypes.NullableText) : target.Member;
                if (!KnownDescriptor(model, descriptor.Value, member))
                    return Reject(descriptor.Value, "ORMPC004", "SQL/JSON RETURNING needs a known SQL type.");
            }
            var option = Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
            if (option is null) return null;
            string? receiverOperation = null;
            if (id == "document.returning")
            {
                var compiler = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
                try
                {
                    var receiver = compiler.ProjectedField(option.Operands[0], source, null);
                    var documentKind = StructuralDocumentConstructor.ReceiverKind(receiver, call);
                    var route = binding.ReceiverOperations.Single(item => item.ReceiverKind == documentKind);
                    receiverOperation = route.OperationId;
                }
                catch (StructuralSqlOperand.Unproved invalid) { return Reject(call, "ORMPC008", invalid.Message); }
                catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
            }
            return option with { ConstantValue = new DocumentOption(source, member, receiverOperation) };
        }
        if (DocumentScalar.Function(id).HasValue)
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (ScalarComparisonRecipe.Matches(id))
        {
            if (field is null || call.TargetMethod.TypeArguments is not [var operand] ||
                operand.SpecialType == SpecialType.None || ScalarValueType.Find(operand) is null)
                return Reject(call, "ORMPC012", "The comparison carrier has no proved scalar operand recipe.");
            return Composite(call, binding, field, 2, true, parentGroup, operand.SpecialType);
        }
        if (field is null || call.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } type ||
            !SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, field))
            return Reject(call, "ORMPC012", "Unexpected scalar field carrier.");
        if (binding.ReceiverRole == ReceiverRole.Descriptor && !binding.ReceiverOperations.IsEmpty)
        {
            var declaration = PostgresDeclarationFactory.Resolve(call.Instance, matcher, model.Compilation, out var factory);
            if (declaration is null || binding.EvaluationRecipeId != "postgres.declaration.capture" ||
                call.Arguments is not [{ Parameter: { RefKind: RefKind.None } parameter } argument] ||
                !SymbolEqualityComparer.Default.Equals(parameter.Type, carrier) ||
                call.Instance?.Syntax is not ExpressionSyntax receiver ||
                !binding.ReceiverOperations.Contains(new(declaration.ReceiverKind, declaration.OperationId, declaration.AvailabilityId)))
                return Reject(call, "ORMPC012", "The PostgreSQL value requires a proved closed declaration and capture policy.");
            var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
            int receiverStep = Steps.Count;
            Steps.Add(new(receiverStep, EvaluationStepKind.Value, receiver.Span, [], call.Instance.Type));
            var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
            inputs.Add(new(0, receiverStep, EvaluationInputKind.Barrier, call.Instance.Type!, call.Instance,
                receiver.Span, model.GetConversion(receiver, token), -1, null, null, null));
            var valueInput = Input(argument, operation, 0, EvaluationInputKind.RawValue, [receiverStep], null);
            inputs.Add(valueInput with { InputIndex = 1 });
            int captured = FinishGroup(call, binding, operation, inputs, nextGroup++, parentGroup, scalarType: declaration.ValueType.Descriptor).Single().CaptureOrdinal;
            return new ScalarExpressionPlan(binding, call, null, captured, [], []) { Declaration = declaration, ConstantBindings = factory };
        }
        if (binding.ResultRuleId == "parameter.named-capture" && ScalarValueType.Find(carrier) is { } named)
            return NamedParameter(call, binding, parentGroup, named);
        if (RetainsCaptureTypeAtSource && id == "atom.a02.value" && DocumentScalar.Find(carrier) is { } document &&
            call.Arguments.Length == 2 && call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is IInvocationOperation witness &&
            witness.TargetMethod.TypeArguments is [var actual] && DocumentScalar.Find(actual) == document &&
            matcher.Match(witness.TargetMethod).Binding is { OperationId: "metadata.a01.type.closed", ReplayRecipeId: "Korda.Orm.Sql.GetDataType" })
            return ScalarLeaf(call, binding, parentGroup, document, document.Descriptor);
        if (id is "atom.a02.value" or "atom.a02.literal" && ScalarValueType.DocumentAtom(carrier) is { } documentType)
        {
            if (call.TargetMethod.Parameters.Length == 1 || binding.ResultRuleId == "atom.field-witness")
                return Leaf(call, binding, parentGroup, documentType);
            if (id == "atom.a02.value" && call.Arguments.SingleOrDefault(a => a.Parameter?.Ordinal == 1) is { } descriptor &&
                ClosedDocumentType(descriptor.Value, carrier) is { } proved)
            {
                var leaf = ScalarLeaf(call, binding, parentGroup, documentType, documentType.Descriptor);
                return leaf is null ? null : leaf with { ConstantBindings = [proved] };
            }
        }
        if (id is "atom.a02.value" or "atom.a02.literal" && ScalarValueType.Find(carrier) is { } captureType)
            return Leaf(call, binding, parentGroup, captureType);
        if ((TemporalFieldRecipes.Function(binding).HasValue || AggregateFieldRecipes.Function(binding).HasValue ||
            ScalarModelSlot.Replacement(binding) is not null) &&
            ScalarValueType.Find(carrier) is not null)
            return Composite(call, binding, field, call.TargetMethod.Parameters.Length, false, parentGroup, scalarOperands: true);
        if (ScalarFunctionRecipes.TryGet(binding, out var function) && ScalarFunctionRecipes.Signature(function, call.TargetMethod) is { } signature)
        {
            if (call.Arguments.Length < signature.MinimumArguments || (!signature.Variadic && call.Arguments.Length > signature.Inputs.Length) ||
                !MatchesScalarType(carrier, signature.Result))
                return Reject(call, "ORMPC012", "The scalar signature does not match the registered function.");
            return Composite(call, binding, field, call.Arguments.Length, false, parentGroup, signature: signature);
        }
        if (carrier.SpecialType == SpecialType.System_String && TextFieldRecipes.Has(binding) ||
            carrier.SpecialType == SpecialType.System_Int32 && TextFieldRecipes.IsMeasure(binding))
            return Composite(call, binding, field, binding.ParameterRoles.Length, false, parentGroup, SpecialType.System_String);
        if (ArithmeticRecipe.Kind(binding) is { } kind)
        {
            var input = ArithmeticRecipe.Input(call.TargetMethod);
            if (input is null || ScalarValueType.Find(input) is not { } operand)
                return Reject(call, "ORMPC012", "The arithmetic input has no typed field recipe.");
            var promoted = operand.Carrier switch
            {
                SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 => SpecialType.System_Int64,
                SpecialType.System_Single or SpecialType.System_Double => SpecialType.System_Double,
                SpecialType.System_Decimal => SpecialType.System_Decimal,
                _ => SpecialType.None
            };
            if (promoted == SpecialType.None || ScalarValueType.Find(carrier)?.Carrier != promoted)
                return Reject(call, "ORMPC012", "The promoted arithmetic result does not match the field.");
            int count = kind is ArithmeticKind.Abs or ArithmeticKind.Negate ? 1 : 2;
            return Composite(call, binding, field, count, true, parentGroup, operand.Carrier, liftedArithmetic: true);
        }
        if (carrier.SpecialType != SpecialType.System_Int32)
            return Reject(call, "ORMPC012", "This scalar carrier has no typed result recipe.");
        if (id is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two" && call.Arguments.IsEmpty)
            return new(binding, call, id == "atom.a02.zero" ? 0 : id == "atom.a02.one" ? 1 : 2, null, [], []);
        if (IntegerFieldRecipe.TryGet(binding, out var recipe))
            return Composite(call, binding, field, recipe.Arity, allowRawRight: false, parentGroup);
        return Reject(call, "ORMPC012", "This scalar operation has no typed lowering recipe.");
    }

    private ScalarExpressionPlan? Conditional(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        if (call.Type is not INamedTypeSymbol { TypeArguments: [var row] } || ScalarValueType.Find(row) is not { } result ||
            ScalarValueType.Find(call.TargetMethod.TypeArguments[^1]) is not { } inputType)
            return Reject(call, "ORMPC012", "The conditional function requires closed scalar carriers.");
        bool hasTest = ScalarConditional.HasTest(binding.OperationId);
        if (binding.OperationId == "atom.a07.nvl2" && ScalarValueType.Find(call.TargetMethod.TypeArguments[0]) is null)
            return Reject(call, "ORMPC012", "The tested field has no proved scalar carrier.");
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        var children = new ScalarExpressionPlan?[call.Arguments.Length];
        SqlTypeDescriptor? declared = null;
        foreach (var argument in call.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal, start = Steps.Count, nested = nextGroup;
            var kind = EvaluationInputKind.Barrier;
            switch (binding.ParameterRoles[ordinal].Role)
            {
                case ArgumentRole.RuntimeValue:
                    if (ScalarValueType.Find(argument.Parameter.Type) is null)
                        return Reject(argument.Value, "ORMPC012", "The captured conditional operand has no proved scalar carrier.");
                    kind = EvaluationInputKind.RawValue;
                    break;
                case ArgumentRole.SqlTypeReference:
                    if (KnownDescriptor(model, argument.Value, inputType.Member)) declared = inputType.Descriptor;
                    else if (inputType.Carrier == SpecialType.System_String && KnownDescriptor(model, argument.Value, nameof(SqlTypes.NullableText)))
                        declared = SqlTypes.NullableText.Descriptor;
                    else return Reject(argument.Value, "ORMPC004", "The conditional branch descriptor must be known.");
                    break;
                default:
                    if ((children[ordinal] = Build(argument.Value, id)) is null) return null;
                    if (nested != nextGroup) kind = EvaluationInputKind.NestedResult;
                    break;
            }
            inputs.Add(Input(argument, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)],
                kind == EvaluationInputKind.NestedResult ? nested : null));
        }
        int first = hasTest ? 1 : 0;
        var branch = children[first] ?? children[first + 1];
        var rawArg = call.Arguments.FirstOrDefault(a => binding.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.RuntimeValue);
        var rawCarrier = rawArg is null ? inputType : ScalarValueType.Find(rawArg.Parameter!.Type)!;
        var rawType = declared ?? (rawCarrier.Carrier == SpecialType.System_String
            ? branch is null ? SqlTypes.NullableText.Descriptor : ScalarFieldCompiler.TextType(branch).Descriptor
            : rawCarrier.Descriptor);
        var raw = FinishGroup(call, binding, operation, inputs, id, parentGroup, scalarType: rawType);
        var resultMember = result.Member;
        if (result.Carrier == SpecialType.System_String)
        {
            var a = children[first] is { } left ? ScalarFieldCompiler.TextType(left).Descriptor : rawType;
            var b = children[first + 1] is { } right ? ScalarFieldCompiler.TextType(right).Descriptor : rawType;
            if (binding.OperationId == "atom.a07.nullIf" || a.Nullability == SqlNullability.Nullable &&
                (hasTest || b.Nullability == SqlNullability.Nullable)) resultMember = nameof(SqlTypes.NullableText);
        }
        string rawMember = rawType == SqlTypes.NullableText.Descriptor ? nameof(SqlTypes.NullableText) : rawCarrier.Member;
        return new(binding, call, new ScalarConditional(resultMember, rawMember), null, [.. children.OfType<ScalarExpressionPlan>()], raw);
    }

    private ScalarExpressionPlan? Pattern(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        var children = new ScalarExpressionPlan?[call.Arguments.Length];
        char? escape = null;
        foreach (var argument in call.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal, start = Steps.Count, nested = nextGroup;
            var kind = EvaluationInputKind.Barrier;
            switch (binding.ParameterRoles[ordinal].Role)
            {
                case ArgumentRole.RuntimeValue:
                    kind = EvaluationInputKind.RawValue;
                    break;
                case ArgumentRole.StructuralConstant:
                    if (binding.OperationId == "model.a06.patternmodel.withpatternescape" && argument.Value.ConstantValue is { HasValue: true, Value: null }) break;
                    var escapeValue = argument.Value is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion ? conversion.Operand : argument.Value;
                    if (escapeValue.ConstantValue is not { HasValue: true, Value: char character })
                        return Reject(argument.Value, "ORMPC004", "The pattern escape must be a constant character.");
                    escape = character;
                    break;
                default:
                    var input = argument.Value;
                    if (argument.Parameter.Type.Name == nameof(IField) && input is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } erased)
                        input = erased.Operand;
                    if ((children[ordinal] = Build(input, id)) is null) return null;
                    if (nextGroup != nested) kind = EvaluationInputKind.NestedResult;
                    break;
            }
            inputs.Add(Input(argument, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)],
                kind == EvaluationInputKind.NestedResult ? nested : null));
        }
        var rawType = inputs.Any(i => i.Kind == EvaluationInputKind.RawValue) ? ScalarFieldCompiler.TextType(children[0]!) : null;
        var raw = FinishGroup(call, binding, operation, inputs, id, parentGroup, scalarType: rawType?.Descriptor);
        var member = rawType is null ? null : rawType.Descriptor == SqlTypes.Text.Descriptor ? nameof(SqlTypes.Text) : nameof(SqlTypes.NullableText);
        return new(binding, call, new ScalarPattern(escape, member), null, [.. children.OfType<ScalarExpressionPlan>()], raw);
    }

    private ScalarExpressionPlan? CastModel(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var receiver = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        if (receiver.Parameter!.Type is not INamedTypeSymbol { TypeArguments: [var sourceCarrier] } ||
            ScalarValueType.Find(sourceCarrier) is not { } source)
            return Reject(receiver.Value, "ORMPC012", "The cast model requires a closed scalar receiver.");
        var descriptor = call.Arguments.SingleOrDefault(a => binding.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.SqlTypeReference);
        string? member = null;
        if (descriptor is not null)
        {
            var target = ScalarValueType.Find(call.TargetMethod.TypeArguments[^1]);
            if (target is null) return Reject(descriptor.Value, "ORMPC012", "The replacement requires a closed scalar carrier.");
            member = target.Carrier == SpecialType.System_String && KnownDescriptor(model, descriptor.Value, nameof(SqlTypes.NullableText))
                ? nameof(SqlTypes.NullableText) : target.Member;
            if (!KnownDescriptor(model, descriptor.Value, member))
                return Reject(descriptor.Value, "ORMPC004", "The replacement requires a known scalar descriptor.");
        }
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        ScalarExpressionPlan? original = null, replacement = null;
        ScalarValueType? replacementType = null;
        foreach (var arg in call.Arguments)
        {
            int start = Steps.Count, group = nextGroup;
            if (arg == receiver)
            {
                original = Build(arg.Value, id);
                if (original is null) return null;
                if (original.ConstantValue is not (ScalarConversion or ScalarCastModel))
                    return Reject(arg.Value, "ORMPC008", "Cast.Model requires a cast, try-cast or coercion.");
            }
            else if (arg != descriptor)
            {
                var value = arg.Value is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } erased ? erased.Operand : arg.Value;
                if (value.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } || (replacementType = ScalarValueType.Find(carrier)) is null)
                    return Reject(value, "ORMPC004", "The replacement field has no proved scalar type.");
                if ((replacement = Build(value, id)) is null) return null;
            }
            bool nested = group != nextGroup;
            inputs.Add(Input(arg, operation, inputs.Count, nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier,
                [.. Enumerable.Range(start, Steps.Count - start)], nested ? group : null));
        }
        member ??= original!.ConstantValue is ScalarConversion conversion ? conversion.TargetMember : ((ScalarCastModel)original.ConstantValue!).TargetMember;
        FinishGroup(call, binding, operation, inputs, id, parentGroup);
        return new(binding, call, new ScalarCastModel(source, member, replacementType), null,
            replacement is null ? [original!] : [original!, replacement], []);
    }

    private ScalarExpressionPlan? Conversion(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        if (call.Type is not INamedTypeSymbol { TypeArguments: [var targetCarrier] } || ScalarValueType.Find(targetCarrier) is not { } target)
            return Reject(call, "ORMPC012", "This conversion requires a closed scalar result carrier.");
        var sourceArg = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        bool raw = binding.ParameterRoles[0].Role == ArgumentRole.RuntimeValue;
        var sourceOperation = sourceArg.Value is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } erased
            ? erased.Operand : sourceArg.Value;
        var carrier = raw ? sourceArg.Parameter!.Type :
            sourceOperation.Type is INamedTypeSymbol { TypeArguments: [var inner] } ? inner : null;
        if (carrier is null || ScalarValueType.Find(carrier) is not { } source)
            return Reject(sourceOperation, "ORMPC004", "The conversion source requires a proved scalar carrier.");
        var inputType = call.Arguments.SingleOrDefault(a => a.Parameter!.Name == "source");
        var targetArg = call.Arguments.SingleOrDefault(a => a.Parameter!.Ordinal > 0 && a != inputType);
        bool witness = targetArg is not null && binding.ParameterRoles[targetArg.Parameter!.Ordinal].Role == ArgumentRole.SqlChild;
        bool modelType = targetArg?.Value is IInvocationOperation getter && matcher.Match(getter.TargetMethod).Binding?.OperationId == "model.a03.castmodel.getcasttype";
        string Descriptor(ScalarValueType scalar, IArgumentOperation? argument) =>
            scalar.Carrier == SpecialType.System_String && (argument is null || KnownDescriptor(model, argument.Value, nameof(SqlTypes.NullableText)))
                ? nameof(SqlTypes.NullableText) : scalar.Member;
        string member = Descriptor(target, targetArg);
        string rawMember = Descriptor(source, inputType);
        if (targetArg is not null && !witness && !modelType && !KnownDescriptor(model, targetArg.Value, member) ||
            inputType is not null && !KnownDescriptor(model, inputType.Value, rawMember))
            return Reject(call, "ORMPC004", "The conversion types require known scalar descriptors.");

        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        ScalarExpressionPlan? field = null, targetField = null;
        foreach (var arg in call.Arguments)
        {
            int start = Steps.Count, group = nextGroup;
            if (arg == sourceArg && !raw && (field = Build(sourceOperation, id)) is null) return null;
            if (arg == targetArg && (witness || modelType) && (targetField = Build(arg.Value, id)) is null) return null;
            bool nested = group != nextGroup;
            var kind = arg == sourceArg && raw ? EvaluationInputKind.RawValue :
                nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier;
            inputs.Add(Input(arg, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)], nested ? group : null));
        }
        if (modelType) member = ((ScalarCastModel)targetField!.ConstantValue!).TargetMember;
        if (targetField is not null && target.Carrier == SpecialType.System_String &&
            (ScalarValueType.UsesInferredText(targetField.Binding, targetField.Invocation.TargetMethod) ||
             targetField.ConstantValue is ScalarConversion { TargetMember: nameof(SqlTypes.NullableText) } or ScalarCastModel { TargetMember: nameof(SqlTypes.NullableText) })) member = nameof(SqlTypes.NullableText);
        var rawType = rawMember == nameof(SqlTypes.NullableText) ? SqlTypes.NullableText.Descriptor : source.Descriptor;
        var captured = FinishGroup(call, binding, operation, inputs, id, parentGroup, scalarType: rawType);
        return new(binding, call, new ScalarConversion(source, member, raw ? rawMember : null, witness), null,
            [.. new[] { field, targetField }.OfType<ScalarExpressionPlan>()], captured);
    }

    private ScalarExpressionPlan? Record(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var list = call.Arguments.Single(a => a.Parameter!.Ordinal == 1);
        if (list.Value is not IArrayCreationOperation { Initializer: { ElementValues.IsEmpty: false } items })
            return Reject(list.Value, "ORMPC004", "The record predicate requires a non-empty fixed array of source fields.");
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var children = ImmutableArray.CreateBuilder<ScalarExpressionPlan>();
        var types = ImmutableArray.CreateBuilder<RecordPredicateField>();
        var carriers = new List<ITypeSymbol>();
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        var row = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        foreach (var argument in call.Arguments)
        {
            if (argument == row)
            {
                inputs.Add(Input(row, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            foreach (var element in items.ElementValues)
            {
                var field = element is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } conversion
                    ? conversion.Operand : element;
                if (field.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } || !carrier.IsValueType ||
                    ScalarValueType.Find(carrier) is not { Descriptor.Nullability: SqlNullability.NonNull } type)
                    return Reject(element, "ORMPC004", "Nullable record values may omit a predicate and change the SQL shape.");
                int start = Steps.Count, group = nextGroup;
                var operand = Build(field, id);
                if (operand is null) return null;
                string? conversionId = null;
                if (operand is { Binding.OperationId: "atom.a03.cast", ConstantValue: ScalarConversion })
                    conversionId = SqlSemanticBuilder.CheckedIntegerConversion(type.Descriptor);
                else if (operand.Binding.OperationId is not ("atom.a02.value" or "atom.a02.literal" or "atom.a02.one" or "atom.a02.zero" or "atom.a02.two"))
                    return Reject(element, "ORMPC012", "The record column needs a proved scalar representation.");
                int step = Steps.Count;
                Steps.Add(new(step, EvaluationStepKind.Value, field.Syntax.Span, [.. Enumerable.Range(start, step - start)], field.Type));
                bool nested = nextGroup != group;
                inputs.Add(new(inputs.Count, step, nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier,
                    field.Type, field, field.Syntax.Span, model.GetConversion((ExpressionSyntax)field.Syntax, token),
                    1, children.Count, nested ? group : null, null));
                children.Add(operand);
                types.Add(new(type, conversionId));
                carriers.Add(carrier);
            }
        }

        var freeze = model.Compilation.GetTypeByMetadataName("Korda.Orm.Compilation.CompiledSqlReplay")!
            .GetMembers("CaptureRequiredRecordCell").OfType<IMethodSymbol>().Single(m => m.Parameters.Length == 5);
        var raw = ImmutableArray.CreateBuilder<RawOperandCapture>();
        var steps = ImmutableArray.CreateBuilder<int>();
        var slots = ImmutableArray.CreateBuilder<GroupResultSlot>();
        for (int i = 0; i < types.Count; i++)
        {
            var carrier = carriers[i];
            var descriptor = Metadata(carrier, model.Compilation, types[i].Type.Descriptor);
            int ordinal = Captures.Count, step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Capture, call.Syntax.Span, [.. inputs.Select(input => input.EvaluationStepOrdinal), .. steps], carrier));
            Captures.Add(new(ordinal, carrier, descriptor, row.Value, operation, 0, freeze.Construct(carrier), "record.required-cell", step, i));
            raw.Add(new(0, ordinal));
            slots.Add(new(i, ordinal, carrier, descriptor));
            steps.Add(step);
        }
        groups.Add(new(id, operation, call.Syntax.Span, parentGroup, inputs.ToImmutable(), binding.EvaluationRecipeId,
            steps.ToImmutable(), new(id, GroupName(id), slots.ToImmutable())));
        return new(binding, call, new RecordPredicate(types.ToImmutable()), null, children.ToImmutable(), raw.ToImmutable());
    }

    private ScalarExpressionPlan? Map(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var list = call.Arguments.Single();
        var sequence = list.Value;
        if (sequence is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } converted) sequence = converted.Operand;
        if (call.TargetMethod.TypeArguments is not [var carrier] || ScalarValueType.Find(carrier) is not { } type ||
            sequence is not IArrayCreationOperation { Type: IArrayTypeSymbol { ElementType: INamedTypeSymbol pair }, Initializer: { } items } ||
            !SymbolEqualityComparer.Default.Equals(pair.OriginalDefinition, model.Compilation.GetTypeByMetadataName("System.Collections.Generic.KeyValuePair`2")))
            return Reject(list.Value, "ORMPC004", "The condition map requires a fresh finite sequence of typed field/value pairs.");
        int id = nextGroup++;
        var keys = ImmutableArray.CreateBuilder<ScalarExpressionPlan>(items.ElementValues.Length);
        var descriptors = new List<SqlTypeDescriptor>();
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        for (int index = 0; index < items.ElementValues.Length; index++)
        {
            var pairSource = items.ElementValues[index];
            // Roslyn wraps target-typed new(...) in an implicit object-creation conversion.
            if (pairSource is IConversionOperation { IsImplicit: true, OperatorMethod: null,
                    Syntax: ImplicitObjectCreationExpressionSyntax, Operand: IObjectCreationOperation created }) pairSource = created;
            var arguments = pairSource switch
            {
                IObjectCreationOperation { Constructor: { } constructor, Arguments: var args } when
                    SymbolEqualityComparer.Default.Equals(constructor.ContainingType, pair) => args,
                IInvocationOperation { TargetMethod: { IsStatic: true, Name: "Create" } create, Arguments: var args } when
                    SymbolEqualityComparer.Default.Equals(create.ContainingType, model.Compilation.GetTypeByMetadataName("System.Collections.Generic.KeyValuePair")) => args,
                _ => default
            };
            if (arguments.IsDefault || arguments.Length != 2)
                return Reject(pairSource, "ORMPC004", "Each condition map element requires a direct key/value construction.");
            foreach (var arg in arguments)
            {
                var syntax = RuntimeValuePlanner.SourceExpression(arg);
                int start = Steps.Count, group = nextGroup;
                bool key = arg.Parameter!.Ordinal == 0;
                if (key)
                {
                    var operand = Build(arg.Value, id);
                    if (operand is null) return null;
                    keys.Add(operand);
                    descriptors.Add(ScalarValueType.UsesInferredText(operand.Binding, operand.Invocation.TargetMethod)
                        ? SqlTypes.NullableText.Descriptor : type.Descriptor);
                }
                bool nested = nextGroup != group;
                int step = Steps.Count;
                var kind = !key ? EvaluationInputKind.RawValue : nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier;
                Steps.Add(new(step, EvaluationStepKind.Value, syntax.Span, [.. Enumerable.Range(start, step - start)], arg.Parameter.Type));
                inputs.Add(new(inputs.Count, step, kind, arg.Parameter.Type, arg.Value, syntax.Span, model.GetConversion(syntax, token), 0,
                    index, nested ? group : null, null));
            }
        }
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var raw = FinishGroup(call, binding, operation, inputs, id, parentGroup, descriptors);
        return new(binding, call, new ConditionMap(type, items.ElementValues), null, keys.MoveToImmutable(), raw);
    }

    private ScalarExpressionPlan? Witness(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var descriptor = call.Arguments.SingleOrDefault();
        if (call.Instance is not { Syntax: ExpressionSyntax source } instance)
            return Reject(call, "ORMPC012", "The operand requires a proved source.");
        MethodBinding? closedDocument = null;
        if (binding.OperationId == "model.a00.field-operand.typed")
        {
            if (descriptor is null || call.TargetMethod.TypeArguments is not [var carrier])
                return Reject(call, "ORMPC012", "The operand requires an exact SQL type.");
            if (ClosedDocumentType(descriptor.Value, carrier) is { } proved)
                closedDocument = proved;
            else if (ScalarValueType.Find(carrier) is not { } type || !KnownDescriptor(model, descriptor.Value, type.Member))
                return Reject(call, "ORMPC012", "The operand requires a proved source and its exact built-in SQL type.");
        }
        int id = nextGroup++, group = nextGroup, start = Steps.Count;
        var operand = Build(instance, id);
        if (operand is null) return null;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        int step = Steps.Count;
        bool nested = group != nextGroup;
        Steps.Add(new(step, EvaluationStepKind.Value, source.Span, [.. Enumerable.Range(start, step - start)], instance.Type));
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        inputs.Add(new(0, step, nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier, instance.Type!,
            instance, source.Span, model.GetConversion(source, token), -1, null, nested ? group : null, null));
        if (descriptor is not null) inputs.Add(Input(descriptor, operation, 1, EvaluationInputKind.Barrier, [], null));
        FinishGroup(call, binding, operation, inputs, id, parentGroup);
        return new ScalarExpressionPlan(binding, call, null, null, [operand], []) { ConstantBindings = closedDocument is null ? [] : [closedDocument] };
    }

    private MethodBinding? ClosedDocumentType(IOperation input, ITypeSymbol carrier) =>
        DocumentScalar.Find(carrier) is { } document && input is IInvocationOperation { Arguments: [], TargetMethod.TypeArguments: [var actual] } getter &&
        DocumentScalar.Find(actual) == document && matcher.Match(getter.TargetMethod).Binding is
            { OperationId: "metadata.a01.type.closed", ReplayRecipeId: "Korda.Orm.Sql.GetDataType" } proved ? proved : null;

    private ScalarExpressionPlan? Fold(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        var list = call.Arguments.Single(a => binding.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.SqlChildList);
        bool declared = BooleanRecipe.IsDeclaredText(binding.OperationId);
        DeclaredPredicate? fragment = null;
        if (declared)
        {
            var owner = call.Arguments.Single(a => a.Parameter!.Name == "profile");
            var profile = SessionProfileFacts.ExactFactoryProfile(owner.Value, model, token);
            if (profile is null) return Reject(owner.Value, "ORMPC004", "The SQL fragment needs an exact provider profile.");
            var spelling = call.Arguments.Single(a => a.Parameter!.Name is "text" or "sql");
            if (spelling.Value.ConstantValue is not { HasValue: true, Value: string text })
                return Reject(spelling.Value, "ORMPC004", "The declared SQL text must be constant.");
            if (System.Text.Encoding.UTF8.GetByteCount(text) > site.MaxSqlBytes)
                return Reject(spelling.Value, "ORMPC010", "The declared SQL text exceeds the configured byte limit.");
            fragment = new(profile, text);
        }
        var value = list.Value;
        if (value is IConversionOperation { Conversion.IsReference: true, OperatorMethod: null } converted &&
            SymbolEqualityComparer.Default.Equals(converted.Type, list.Parameter!.Type))
            value = converted.Operand;
        if (value is not IArrayCreationOperation { Type: IArrayTypeSymbol array, Initializer: { } initializer } ||
            !SymbolEqualityComparer.Default.Equals(array.ElementType, model.Compilation.GetTypeByMetadataName(declared ? "Korda.Orm.SqlTemplatePart" : "Korda.Orm.Condition")))
            return Reject(list.Value, "ORMPC004", "The SQL operation requires a statically known sequence of operands.");

        ConditionOperator? connective = null;
        var structural = declared ? null : call.Arguments.SingleOrDefault(a => binding.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.StructuralConstant);
        if (structural is not null)
        {
            if (structural.Value.ConstantValue is not { HasValue: true, Value: int number })
                return Reject(structural.Value, "ORMPC004", "A condition fold requires a constant connective.");
            if (!Enum.IsDefined((ConditionOperator)number))
                return Reject(structural.Value, binding.OperationId == "model.a04.conditionoperations.addconditions" ? "ORMPC004" : "ORMPC008",
                    "The declared condition connective is outside the supported fold domain.");
            connective = (ConditionOperator)number;
        }

        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var children = ImmutableArray.CreateBuilder<ScalarExpressionPlan>();
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        ScalarExpressionPlan? receiver = null;
        foreach (var argument in call.Arguments)
        {
            if (argument == structural || declared && binding.ParameterRoles[argument.Parameter!.Ordinal].Role == ArgumentRole.StructuralConstant)
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (argument == list)
            {
                foreach (var element in initializer.ElementValues)
                {
                    var child = Operand(element, argument.Parameter!, array.ElementType, children.Count);
                    if (child is null) return null;
                    children.Add(child);
                }
            }
            else if ((receiver = Operand(argument.Value, argument.Parameter!, argument.Parameter!.Type, null)) is null)
                return null;
        }
        FinishGroup(call, binding, operation, inputs, id, parentGroup);
        if (receiver is not null) children.Insert(0, receiver);
        return new(binding, call, (object?)fragment ?? connective, null, children.ToImmutable(), []);

        ScalarExpressionPlan? Operand(IOperation element, IParameterSymbol parameter, ITypeSymbol type, int? elementIndex)
        {
            if (element.Syntax is not ExpressionSyntax syntax)
                return Reject(element, "ORMPC004", "A condition fold operand requires a bound source expression.");
            int start = Steps.Count, group = nextGroup;
            var child = Build(element, id);
            if (child is null) return null;
            bool nested = nextGroup != group;
            int step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Value, syntax.Span, [.. Enumerable.Range(start, step - start)], type));
            inputs.Add(new(inputs.Count, step, nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier,
                type, element, syntax.Span, model.GetConversion(syntax, token), parameter.Ordinal, elementIndex, nested ? group : null, null));
            return child;
        }
    }

    private ScalarExpressionPlan? Leaf(IInvocationOperation call, MethodBinding binding, int? parentGroup, ScalarValueType type)
    {
        AtomTypeWitness? witness = null;
        if (binding.ResultRuleId == "atom.field-witness")
        {
            var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == 1);
            witness = NameInspectionLiteral.ReadAtomWitness(argument.Value, type, matcher);
            if (witness is null) return Reject(argument.Value, "ORMPC004", "The field witness needs a closed SQL descriptor.");
        }
        var descriptor = call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 1)?.Value;
        bool nullableReference = witness is null && descriptor is not null &&
            type.Carrier is (SpecialType.System_String or SpecialType.System_Array) &&
            KnownDescriptor(model, descriptor, type.DescriptorMember(type.InferredDescriptor));
        var scalarDescriptor = nullableReference ? type.InferredDescriptor : witness?.Descriptor;
        var facets = ImmutableArray.CreateBuilder<MethodBinding>();
        if (RetainsCaptureTypeAtSource && binding.OperationId == "atom.a02.value" && descriptor is IInvocationOperation facet &&
            facet.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is { } source)
        {
            bool fixedFacet = (type.Carrier, facet.TargetMethod.Name, facet.Arguments.Length) switch
            {
                (SpecialType.System_String, nameof(DataTypeOperations.Length), 2) =>
                    KnownDescriptor(model, source, nameof(SqlTypes.Text)) || KnownDescriptor(model, source, nameof(SqlTypes.NullableText)),
                (SpecialType.System_Decimal, nameof(DataTypeOperations.Precision), 2 or 3) =>
                    KnownDescriptor(model, source, type.Member),
                (_, nameof(DataTypeOperations.Precision), 2) when type.Descriptor.Id.Value is "time" or "timestamp" or "timestamptz" =>
                    KnownDescriptor(model, source, type.Member),
                _ => false
            };
            if (fixedFacet)
            {
                scalarDescriptor = TypeInspectionLiteral.Descriptor(facet, matcher, facets, out var diagnostic);
                if (diagnostic is not null) return Reject(facet, diagnostic, "The captured SQL type facets must be valid.");
            }
        }
        var leaf = ScalarLeaf(call, binding, parentGroup, type, scalarDescriptor);
        return leaf is null ? null : leaf with { AtomWitness = witness, ExplicitNullableReference = nullableReference,
            ConstantBindings = leaf.ConstantBindings.AddRange(facets) };
    }

    private ScalarExpressionPlan? ScalarLeaf(IInvocationOperation call, MethodBinding binding, int? parentGroup, ScalarValueType type,
        SqlTypeDescriptor? witness)
    {
        var arguments = call.Arguments;
        var value = arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0);
        bool character = binding.ResultRuleId == "literal.char-text" && value?.Parameter?.Type.SpecialType == SpecialType.System_Char && type.Descriptor == SqlTypes.Text.Descriptor;
        if (arguments.Length is not (1 or 2) || value?.Parameter is null || !character && (ScalarValueType.Find(value.Parameter.Type) ?? ScalarValueType.DocumentAtom(value.Parameter.Type)) != type ||
            arguments.Any(a => a.Parameter?.RefKind != RefKind.None) ||
            arguments.Length == 2 && witness is null &&
                !KnownDescriptor(model, arguments.Single(a => a.Parameter!.Ordinal == 1).Value, type.Member) &&
                !(binding.OperationId == "atom.a02.value" && FixedProjectionCapture(call, arguments.Single(a => a.Parameter!.Ordinal == 1).Value, type.Member)))
            return Reject(call, "ORMPC012", "The built-in scalar descriptor and capture policy must be proved.");

        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        int id = binding.OperationId == "atom.a02.value" ? nextGroup++ : -1;
        ScalarExpressionPlan? degree = null;
        foreach (var argument in arguments)
        {
            var kind = argument.Parameter!.Ordinal == 0 ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier;
            int start = Steps.Count;
            if (id >= 0 && kind == EvaluationInputKind.RawValue && argument.Value is IInvocationOperation size &&
                FixedRowComparison.DegreeAccessor(size.TargetMethod))
            {
                // An unproved receiver still works as a normal C# scalar value. Probe without
                // changing the existing captures or recording failures on that ordinary path.
                var probe = new ScalarExpressionPlanner(model, site, matcher, token);
                if (probe.Build(size) is { ConstantValue: int }) degree = Build(size, id);
            }
            inputs.Add(Input(argument, operation, inputs.Count, kind, [.. Enumerable.Range(start, Steps.Count - start)], null));
        }
        if (binding.OperationId == "atom.a02.literal")
        {
            if (ScalarValueType.DocumentAtom(value.Parameter.Type) is not null)
            {
                var document = DocumentLiteralConstant.Read(value.Value, matcher, site.MaxSqlBytes, out var used, out var diagnostic);
                if (!document.HasValue)
                    return Reject(value.Value, diagnostic ?? "ORMPC004", "The document literal needs a closed, valid lexical input within the SQL byte budget.");
                return new ScalarExpressionPlan(binding, call, document.Value, null, [], []) { ConstantBindings = used is null ? [] : [used] };
            }
            var constant = ScalarLiteralConstant.Read(value.Value, site.MaxSqlBytes, out bool exceedsLimit);
            if (exceedsLimit)
                return Reject(value.Value, "ORMPC010", $"The structural literal exceeds KordaOrmMaxSqlBytes={site.MaxSqlBytes}.");
            if (!constant.HasValue && type.Carrier is SpecialType.System_Int32 or SpecialType.System_Boolean or SpecialType.System_String)
            {
                var inspected = ParameterInspectionLiteral.Read(value.Value, matcher, out var inspectionFailure);
                if (inspectionFailure is not null) return Reject(value.Value, inspectionFailure, "The parameter inspection needs a proved source.");
                if (inspected is not null)
                {
                    if (inspected.Value is null && (witness ?? type.Descriptor).Nullability != SqlNullability.Nullable &&
                        !ScalarValueType.UsesInferredReference(binding, call.TargetMethod))
                        return Reject(value.Value, "ORMPC008", "A required structural literal cannot contain a null parameter name.");
                    if (inspected.Value is string name && System.Text.Encoding.UTF8.GetByteCount(name) > site.MaxSqlBytes)
                        return Reject(value.Value, "ORMPC010", "The parameter name exceeds the SQL literal budget.");
                    return new ScalarExpressionPlan(binding, call, inspected.Value, null, [], []) { ParameterInspection = inspected };
                }
                var metadata = StructuralMetadataLiteral.Read(value.Value, matcher, out string? diagnostic);
                if (diagnostic is not null) return Reject(value.Value, diagnostic, "The structural literal requires valid, closed SQL metadata.");
                if (metadata?.Value is string text && System.Text.Encoding.UTF8.GetByteCount(text) > site.MaxSqlBytes)
                    return Reject(value.Value, "ORMPC010", $"The structural text exceeds KordaOrmMaxSqlBytes={site.MaxSqlBytes}.");
                if (metadata is not null) return new ScalarExpressionPlan(binding, call, metadata.Value, null, [], [])
                    { ConstantBindings = metadata.Bindings };
            }
            if (!constant.HasValue)
                return Reject(value.Value, "ORMPC004", "A structural SQL literal requires a C# constant.");
            if (constant.Value is null && (witness ?? type.Descriptor).Nullability != SqlNullability.Nullable &&
                !ScalarValueType.UsesInferredReference(binding, call.TargetMethod))
                return Reject(value.Value, "ORMPC008", "NULL cannot be a structural literal of a required SQL type.");
            var literal = character && constant.Value is char ch ? ch.ToString() : constant.Value;
            if (literal is not null)
            {
                try { ParameterCapture.ValidateValue(witness ?? type.Descriptor, literal); }
                catch (KordaOrmException invalid) { return Reject(value.Value, "ORMPC008", invalid.Message); }
            }
            return new(binding, call, literal, null, [], []);
        }
        int captured = FinishGroup(call, binding, operation, inputs, id, parentGroup,
            scalarType: witness ?? (DocumentScalar.IsDocument(type) || type == ScalarValueType.NullableXml ? type.Descriptor : null)).Single().CaptureOrdinal;
        return new(binding, call, null, captured, degree is null ? [] : [degree], []);
    }

    private ScalarExpressionPlan? ProjectedField(IOperation expression, int parentGroup)
    {
        expression = FixedRowComparison.UnwrapField(expression);
        if (expression is not IInvocationOperation call || call.TargetMethod.Name != "As") return Build(expression, parentGroup);
        var (binding, error) = matcher.Match(call.TargetMethod);
        if (error is not null || binding?.OperationId != "metadata.a01.field.as" || call.TargetMethod.Parameters is not [_, var alias] ||
            alias.Type.SpecialType != SpecialType.System_String) return Build(expression, parentGroup);
        return Composite(call, binding, null, 2, false, parentGroup);
    }

    private static bool MatchesScalarType(ITypeSymbol carrier, ScalarType expected) =>
        ScalarValueType.Find(carrier) is { Descriptor: var descriptor } &&
        descriptor == ScalarFunctions.Descriptor(expected, descriptor.Nullability == SqlNullability.Nullable);

    private ScalarExpressionPlan? Composite(IInvocationOperation call, MethodBinding binding, INamedTypeSymbol? field,
        int arity, bool allowRawRight, int? parentGroup, SpecialType childCarrier = SpecialType.System_Int32,
        ScalarFunctionSignature? signature = null, bool liftedArithmetic = false, bool scalarOperands = false, PostgresDeclarationRecipe? rangeDeclaration = null)
    {
        if (call.Arguments.Length != arity || call.Arguments.Any(a => a.Parameter?.RefKind != RefKind.None))
            return Reject(call, "ORMPC012", "Unexpected scalar operation inputs.");
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        int receiverCount = FixedRowComparison.IsInstanceRangeEnd(call.TargetMethod) || ScalarFieldCompiler.OperandRead(call.TargetMethod) || NestedQueryProof.Recovery(call.TargetMethod) || DocumentOption.DefaultStep(call.TargetMethod) ? 1 : 0;
        var children = new ScalarExpressionPlan?[arity + receiverCount];
        MethodBinding? receiverProperty = null;
        if (receiverCount == 1)
        {
            var receiver = call.Instance!;
            var original = receiver;
            if (receiver is IPropertyReferenceOperation { Property.GetMethod: { } getter, Instance: { } instance })
            {
                receiverProperty = matcher.Match(getter).Binding;
                if (receiverProperty?.OperationId != "model.n01.multisetsource.read-fields" || receiverProperty.ReplayRecipeId is null)
                    return Reject(receiver, "ORMPC003", "This row operand has no bound source field list.");
                original = instance;
            }
            int start = Steps.Count, group = nextGroup;
            var stage = Build(original, id);
            if (stage is null) return null;
            children[0] = stage;
            int step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Value, receiver.Syntax.Span, [.. Enumerable.Range(start, step - start)], receiver.Type!));
            inputs.Add(new(0, step, EvaluationInputKind.NestedResult, receiver.Type!, receiver, receiver.Syntax.Span,
                model.GetConversion((ExpressionSyntax)receiver.Syntax, token), -1, null, group, null));
        }
        var rowList = ImmutableArray.CreateBuilder<ScalarExpressionPlan>();
        object? structural = null;
        SqlDatePart? unit = null;
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (parameter.Ordinal == 1 && (ScalarModelSlot.Replacement(binding) is { Optional: true } || DocumentScalar.OptionalDefault(binding.OperationId)) &&
                argument.Value.ConstantValue is { HasValue: true, Value: null })
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.ResultRuleId is "scalar.choose-fields" or "temporal.typed-extract" && binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.SqlTypeReference)
            {
                var type = ScalarValueType.Find(call.TargetMethod.TypeArguments[^1]);
                if (type is null) return Reject(argument.Value, "ORMPC004", "The scalar operation requires a statically known result type.");
                if (KnownDescriptor(model, argument.Value, type.Member)) structural = type.Descriptor;
                else if (type.Carrier == SpecialType.System_String && KnownDescriptor(model, argument.Value, nameof(SqlTypes.NullableText)))
                    structural = SqlTypes.NullableText.Descriptor;
                else return Reject(argument.Value, "ORMPC004", "The scalar operation requires a statically known result type.");
                if (binding.ResultRuleId == "temporal.typed-extract" && SqlSemanticBuilder.TemporalExtractNumericType(type.Descriptor) is null)
                    return Reject(argument.Value, "ORMPC008", "Extract requires a closed numeric SQL result.");
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (scalarOperands && binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.StructuralConstant)
            {
                if (!SymbolEqualityComparer.Default.Equals(parameter.Type, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlDatePart")) ||
                    argument.Value.ConstantValue is not { HasValue: true, Value: int number })
                    return Reject(argument.Value, "ORMPC004", "The temporal unit must be a compile-time SQL date part.");
                unit = (SqlDatePart)number;
                if (argument.ArgumentKind != ArgumentKind.DefaultValue)
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (QueryOrderProof.ErasedCursor(call.TargetMethod) && parameter.Ordinal == 1)
            {
                if (argument.Value.ConstantValue is not { HasValue: true, Value: bool before })
                    return Reject(argument.Value, "ORMPC004", "The direction of an erased cursor must be known.");
                structural = before;
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (QueryOrderProof.Page(binding.OperationId) &&
                (QueryOrderProof.FixedPageArgument(call.TargetMethod, parameter) || QueryOrderProof.ClearPage(argument)))
            {
                if (!argument.Value.ConstantValue.HasValue)
                    return Reject(argument.Value, "ORMPC004", "A structural FETCH flag or literal limit requires a C# constant.");
                structural = argument.Value.ConstantValue.Value;
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "query.order" && QueryOrderProof.Positions(parameter.Type))
            {
                if (FixedRowComparison.SequenceElements(argument.Value) is not { } elements ||
                    elements.Any(e => e.ConstantValue is not { HasValue: true, Value: int }))
                    return Reject(argument.Value, "ORMPC004", "Positional ordering requires known integer output positions.");
                structural = elements.Select(e => (int)e.ConstantValue.Value!).ToImmutableArray();
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "order.key" && QueryOrderProof.Enum(parameter.Type))
            {
                if (!argument.Value.ConstantValue.HasValue) return Reject(argument.Value, "ORMPC004", "The SQL sort direction or NULL order must be known.");
                if (argument.ArgumentKind != ArgumentKind.DefaultValue)
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (ScalarFieldCompiler.OperandRead(call.TargetMethod))
            {
                if (parameter.Ordinal == 0)
                {
                    if (argument.Value.ConstantValue is not { HasValue: true, Value: int index })
                        return Reject(argument.Value, "ORMPC004", "A typed row operand requires a constant zero-based index.");
                    structural = index;
                }
                else if (ScalarValueType.Find(call.TargetMethod.TypeArguments.Single()) is not { } declared || !KnownDescriptor(model, argument.Value, declared.Member))
                    return Reject(argument.Value, "ORMPC004", "The SQL type of the requested row field must be known.");
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "document.returning" && parameter.Ordinal == 1)
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "row.static-mapping" && parameter.Ordinal == 1)
            {
                if (RowMappingProof.Identity(call, out var diagnostic) is not { } mapping)
                    return Reject(argument.Value, diagnostic, "A row mapping requires its generated closed target identity.");
                structural = mapping;
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (parameter.Type.Name == nameof(NestedOptions) && NestedQueryProof.Collection(call.TargetMethod))
            {
                if (!NestedQueryProof.ReadOptions(argument, out var budget, out var diagnostic))
                    return Reject(argument.Value, diagnostic, "A nested collection requires a valid static budget.");
                structural = budget;
                if (argument.ArgumentKind != ArgumentKind.DefaultValue)
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if ((DtoProjectionProof.DeclaredNested(call.TargetMethod) || QueryOrderProof.Collection(call.TargetMethod) && NestedQueryProof.Collection(call.TargetMethod)) && parameter.Ordinal is 1 or 2)
            {
                if (argument.Value.ConstantValue is not { HasValue: true, Value: null })
                    return Reject(argument.Value, "ORMPC004", "A mapped nested projection requires known mapping and budget arguments.");
                if (argument.ArgumentKind != ArgumentKind.DefaultValue)
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (rangeDeclaration is not null && parameter.Ordinal == 0)
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId is "row.compare" or "row.quantified" or "row.subquery-compare" && binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.StructuralConstant)
            {
                if (argument.Value.ConstantValue is not { HasValue: true, Value: int comparatorValue })
                    return Reject(argument.Value, "ORMPC004", "A row comparator requires a C# constant.");
                var rowComparator = (ComparisonKind)comparatorValue;
                structural = rowComparator;
                if (!Enum.IsDefined(rowComparator))
                    return Reject(argument.Value, "ORMPC008", SqlSemanticBuilder.UnsupportedType("Row.Compare").Message);
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "nested.multiset" && parameter.Ordinal == 1 &&
                SymbolEqualityComparer.Default.Equals(parameter.Type, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlName")))
            {
                var name = NameInspectionLiteral.TryReadName(argument.Value, matcher, out var bindings, out var diagnostic);
                if (name is null) return Reject(argument.Value, diagnostic!, "A multiset alias requires a closed SQL identifier.");
                try { structural = new MultisetAlias(Sql.ColumnSegment(name), bindings); }
                catch (KordaOrmException invalid) { return Reject(argument.Value, "ORMPC008", invalid.Message); }
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if ((binding.OperationId == "metadata.a01.field.as" || binding.OperationId == "nested.multiset" && call.TargetMethod.Name == nameof(Sql.AsMultiset)) && parameter.Ordinal == 1 && parameter.Type.SpecialType == SpecialType.System_String)
            {
                if (argument.Value.ConstantValue is not { HasValue: true } constant)
                    return Reject(argument.Value, "ORMPC004", "A projected field alias requires a C# constant.");
                string? alias = (string?)constant.Value;
                try { _ = Sql.One().As(alias!); }
                catch (Exception invalid) when (invalid is KordaOrmException || invalid is ArgumentException && invalid.Data["KordaCode"] is string)
                { return Reject(argument.Value, "ORMPC008", invalid.Message); }
                structural = alias;
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "row.membership" && (FixedRowComparison.RecordSequence(parameter.Type) is not null ||
                FixedRowComparison.DynamicRecordSequence(parameter.Type)))
            {
                if (FixedRowComparison.RecordSequenceLength(argument.Value) is null)
                    return Reject(argument.Value, "ORMPC004", "A row list requires a statically proved finite array.");
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.RawValue, [], null));
                continue;
            }
            if (FixedRowComparison.ObjectSequence(parameter.Type) && binding.OperationId is "row.range" or "row.compare" or "row.constructor" or "query.seek")
            {
                if (FixedRowComparison.ObjectCarriers(argument.Value) is not { } carriers)
                    return Reject(argument.Value, "ORMPC004", "A finite row value array must prove each boxed CLR carrier.");
                if (binding.OperationId == "row.constructor" && carriers.Any(t => t.SpecialType is not
                    (SpecialType.System_Boolean or SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 or
                     SpecialType.System_Double or SpecialType.System_Decimal)))
                    return Reject(argument.Value, "ORMPC004", "The untyped value constructor requires a known non-null built-in carrier.");
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.RawValue, [], null));
                continue;
            }
            bool fieldSequence = FixedRowComparison.FieldSequence(parameter.Type) is not null || QueryOrderProof.Sequence(parameter.Type) is not null ||
                ConditionalFieldRecipe.ArrayElement(binding, parameter.Type) is not null;
            if (fieldSequence || binding.OperationId == "row.membership" && FixedRowComparison.SqlRowSequence(parameter.Type) is not null)
            {
                var converted = argument.Value is IConversionOperation { IsImplicit: true, OperatorMethod: null } c ? c.Operand : argument.Value;
                if (!fieldSequence && converted is IInvocationOperation collector && collector.TargetMethod.ContainingType.Name == nameof(SqlRows))
                {
                    int begin = Steps.Count, groupId = nextGroup;
                    var contribution = Build(collector, id);
                    if (contribution is null) return null;
                    if (contribution.Collector is null) return Reject(collector, "ORMPC004", "The collector has unproved selectors.");
                    children[parameter.Ordinal + receiverCount] = contribution;
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.NestedResult,
                        [.. Enumerable.Range(begin, Steps.Count - begin)], groupId));
                    continue;
                }
                if (fieldSequence && converted is IInvocationOperation getFields && FixedRowComparison.FieldAccessor(getFields.TargetMethod))
                {
                    int begin = Steps.Count, groupId = nextGroup;
                    var fields = Build(getFields, id);
                    if (fields is null) return null;
                    children[parameter.Ordinal + receiverCount] = fields;
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.NestedResult,
                        [.. Enumerable.Range(begin, Steps.Count - begin)], groupId));
                    continue;
                }
                if (FixedRowComparison.SequenceElements(argument.Value) is not { } elements)
                    return Reject(argument.Value, "ORMPC004", "A SQL row list requires a statically proved finite array.");
                int firstStep = Steps.Count;
                foreach (var element in elements)
                {
                    var row = fieldSequence ? ProjectedField(element, id) : Build(element, id);
                    if (row is null) return null;
                    if (!fieldSequence && row.Binding.OperationId != "row.constructor")
                        return Reject(element, "ORMPC003", "A SQL row list requires a proved row construction.");
                    rowList.Add(row);
                }
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier,
                    [.. Enumerable.Range(firstStep, Steps.Count - firstStep)], null));
                continue;
            }
            if (binding.OperationId == "model.a07.casemodel.withcaseelse" && parameter.Ordinal == 1 &&
                argument.Value.ConstantValue is { HasValue: true, Value: null })
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            bool MatchesCarrier(ITypeSymbol value) =>
                scalarOperands ? ScalarValueType.Find(value) is not null :
                signature is not null ? MatchesScalarType(value, ScalarFunctionRecipes.Input(signature, parameter.Ordinal)) :
                liftedArithmetic ? ScalarValueType.Find(value)?.Carrier == childCarrier : value.SpecialType == childCarrier;
            if (binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.RuntimeValue &&
                (QueryOrderProof.RawCount(call.TargetMethod, parameter) ||
                 DocumentScalar.Function(binding.OperationId).HasValue &&
                    (DocumentScalar.Find(parameter.Type) is not null || parameter.Type.SpecialType == SpecialType.System_String) ||
                 binding.OperationId == "query.seek" && QueryOrderProof.ScalarCursorInput(parameter.Type) ||
                 binding.OperationId is "row.constructor" or "row.compare" or "row.overlaps" or "row.range" or "row.record" ||
                 binding.OperationId == "atom.a04.condition" && ScalarValueType.Find(parameter.Type)?.Member == nameof(SqlTypes.NullableBoolean) ||
                 MatchesCarrier(parameter.Type) &&
                 (scalarOperands || signature is not null || childCarrier == SpecialType.System_String || allowRawRight && parameter.Ordinal == 1)))
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.RawValue, [], null));
                continue;
            }
            if (field is not null && (parameter.Type is not INamedTypeSymbol { TypeArguments: [var childValue] } childType || !MatchesCarrier(childValue) ||
                !SymbolEqualityComparer.Default.Equals(childType.OriginalDefinition, field)))
                return Reject(argument.Value, "ORMPC012", "The field operand must match the registered scalar type.");
            int start = Steps.Count;
            int group = nextGroup;
            var value = argument.Value;
            if ((binding.OperationId is "model.a00.field-operand.capture" or "declared.template-child" || ScalarFieldModel.Matches(binding)) &&
                value is IConversionOperation { IsImplicit: true, Conversion.IsReference: true, OperatorMethod: null } fieldConversion && fieldConversion.Operand.Type is
                    INamedTypeSymbol { TypeArguments: [var witnessed] } valueType &&
                SymbolEqualityComparer.Default.Equals(valueType.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.Field`1")) &&
                ScalarValueType.Find(witnessed) is not null)
                value = fieldConversion.Operand;
            MethodBinding? recordRowProperty = null, tableRecordRow = null;
            if (parameter.Ordinal == 0 && (binding.OperationId == "row.components" ||
                FixedRowComparison.IsVariableRow(parameter.Type)) && value is IPropertyReferenceOperation
                { Property.GetMethod: { } getter, Instance: { } owner })
            {
                recordRowProperty = matcher.Match(getter).Binding;
                if (owner is IPropertyReferenceOperation { Property.GetMethod: { ContainingType.Name: "SqlTableRecord" } rowGetter,
                        Instance: IInvocationOperation tableRecord } && matcher.Match(rowGetter).Binding is { OperationId: "row.record" } rowBinding)
                {
                    if (recordRowProperty?.OperationId != "model.n01.record.read-valuesrow")
                        return Reject(value, "ORMPC003", "Reading the table's physical fields requires their declaring SQL scope.");
                    tableRecordRow = rowBinding;
                    owner = tableRecord;
                }
                else if (owner is IInvocationOperation { Instance: IInvocationOperation tableRecordCall } key &&
                    matcher.Match(key.TargetMethod).Binding is { OperationId: "row.record-key" } keyBinding)
                {
                    if (recordRowProperty?.OperationId != "model.n01.record.read-valuesrow")
                        return Reject(value, "ORMPC003", "Reading the key's physical fields requires their declaring SQL scope.");
                    tableRecordRow = keyBinding;
                    owner = tableRecordCall;
                }
                if (owner is not IInvocationOperation record) return Reject(value, "ORMPC003", "The record must have a proved construction.");
                if (recordRowProperty?.OperationId is not ("model.n01.record.read-fieldsrow" or "model.n01.record.read-valuesrow") ||
                    matcher.Match(record.TargetMethod).Binding?.OperationId != "row.record")
                    return Reject(value, "ORMPC003", "The requested record row requires a closed record construction.");
                value = record;
            }
            var child = binding.OperationId == "row.constructor" || (binding.OperationId is "query.order" or "order.key" or "query.seek" || QueryOrderProof.Page(binding.OperationId)) && parameter.Ordinal > 0 ||
                binding.OperationId == "nested.multiset" && parameter.Type.Name == nameof(IField)
                ? ProjectedField(value, id) : Build(value, id);
            if (child is null) return null;
            if (recordRowProperty is not null) child = child with { RecordRowProperty = recordRowProperty, TableRecordRow = tableRecordRow };
            children[parameter.Ordinal + receiverCount] = child;
            bool nested = nextGroup != group;
            var kind = nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier;
            inputs.Add(Input(argument, operation, inputs.Count, kind,
                [.. Enumerable.Range(start, Steps.Count - start)], nested ? group : null));
        }
        // Ordinary scalar and row comparisons use the left field descriptors to snapshot raw operands.
        ImmutableArray<SqlTypeDescriptor> receiverTypes = default;
        ImmutableArray<string?> recordConversions = default;
        if (binding.OperationId == "query.seek" && inputs.Any(i => i.Kind == EvaluationInputKind.RawValue))
        {
            var fields = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            try
            {
                var raw = inputs.Where(input => input.Kind == EvaluationInputKind.RawValue).OrderBy(input => input.ParameterOrdinal).ToArray();
                bool erased = QueryOrderProof.ErasedCursor(call.TargetMethod);
                var carriers = erased ? FixedRowComparison.ObjectCarriers(raw.Single().Expression)!.Value : [.. raw.Select(input => input.ParameterType)];
                var witnesses = SeekOperations.CursorWitnesses(fields.Subquery(children[0]!), erased ? carriers.Length : arity - 1);
                var descriptors = ImmutableArray.CreateBuilder<SqlTypeDescriptor>();
                for (int index = 0; index < carriers.Length; index++)
                {
                    var input = erased ? raw[0] : raw[index];
                    var scalar = ScalarValueType.Find(carriers[index])!;
                    var witness = witnesses[erased ? index : input.ParameterOrdinal - 1];
                    if (erased && (witness is null || !QueryOrderProof.ScalarCursorInput(carriers[index])))
                        return Reject(input.Expression, "ORMPC004", "An erased cursor needs a projected SQL witness for each boxed scalar.");
                    var descriptor = witness?.TypeDescriptor ??
                        (scalar.Carrier == SpecialType.System_String ? SqlTypes.NullableText.Descriptor : scalar.Descriptor);
                    if (descriptor != scalar.Descriptor && !(scalar.Carrier == SpecialType.System_String && descriptor == SqlTypes.NullableText.Descriptor))
                        return Reject(input.Expression, "ORMPC012", "The ordered SQL witness needs its exact cursor carrier and codec.");
                    descriptors.Add(descriptor);
                }
                receiverTypes = descriptors.ToImmutable();
            }
            catch (ScalarValidationException failure) { return Reject(failure.Origin, "ORMPC008", failure.Message); }
            catch (Exception failure) when (failure is KordaOrmException || failure is ArgumentException && failure.Data["KordaCode"] is string)
            { return Reject(call, "ORMPC008", failure.Message); }
        }
        if (inputs.Any(i => i.Kind == EvaluationInputKind.RawValue) &&
            (binding.OperationId is "row.compare" or "row.overlaps" or "row.range" or "row.record" or "row.membership" || childCarrier == SpecialType.System_String && ScalarComparisonRecipe.Matches(binding.OperationId)))
        {
            var fields = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            try
            {
                var receiver = children[0]!;
                if (binding.OperationId == "row.range" && call.TargetMethod.Name == "And") receiver = receiver.Operands[0];
                if (binding.OperationId is "row.compare" or "row.overlaps" or "row.range" or "row.record" or "row.membership")
                {
                    var row = fields.Row(receiver);
                    receiverTypes = row.Types;
                    if (inputs.Any(input => FixedRowComparison.IsDynamicRecord(input.ParameterType) || FixedRowComparison.DynamicRecordSequence(input.ParameterType)))
                        recordConversions = row.ConversionIds;
                }
                else receiverTypes = [fields.Text(receiver).TypeDescriptor];
            }
            catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
        }
        foreach (var input in inputs.Where(input => !receiverTypes.IsDefault && FixedRowComparison.ObjectSequence(input.ParameterType)))
        {
            var carriers = FixedRowComparison.ObjectCarriers(input.Expression)!.Value;
            try { ExtendedRowOperations.RequireVariableDegree(receiverTypes.Length, carriers.Length); }
            catch (KordaOrmException invalid) { return Reject(input.Expression, "ORMPC008", invalid.Message); }
            for (int i = 0; i < carriers.Length; i++)
                if (ScalarValueType.Find(carriers[i])!.Descriptor.ClrIdentity != receiverTypes[i].ClrIdentity)
                    return Reject(input.Expression, "ORMPC004", "The boxed value does not prove the declared SQL field carrier.");
        }
        var rawCaptures = FinishGroup(call, binding, operation, inputs, id, parentGroup, receiverTypes: receiverTypes);
        if (rangeDeclaration is not null && children[1]?.Declaration != rangeDeclaration)
            return Reject(call, "ORMPC012", "The range operand must retain the proved PostgreSQL declaration.");
        return new ScalarExpressionPlan(binding, call, structural, null, [.. children.OfType<ScalarExpressionPlan>(), .. rowList], rawCaptures)
            { RangePredicate = rangeDeclaration, DatePart = unit, RecordConversions = recordConversions, ReceiverProperty = receiverProperty };
    }

    internal void FreezeWriteArguments(IInvocationOperation call, FrozenMutationValues values)
    {
        var operation = RuntimeValuePlanner.Describe(call, values.Binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in call.Arguments)
        {
            bool raw = values.Arguments.Any(a => a == argument);
            inputs.Add(Input(argument, operation, inputs.Count, raw ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier,
                [], null, raw ? EvaluationStepKind.Value : EvaluationStepKind.SchemaBarrier));
        }
        FinishGroup(call, values.Binding, operation, inputs, nextGroup++, null, receiverTypes: values.Types);
    }

    internal void CaptureColumnComparison(SchemaComparison comparison)
    {
        var call = comparison.Call;
        var operation = RuntimeValuePlanner.Describe(call, comparison.Binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in call.Arguments)
        {
            bool column = argument.Parameter!.Ordinal == 0;
            inputs.Add(Input(argument, operation, inputs.Count, column ? EvaluationInputKind.Barrier : EvaluationInputKind.RawValue,
                [], null, column ? EvaluationStepKind.SchemaBarrier : EvaluationStepKind.Value));
        }
        FinishGroup(call, comparison.Binding, operation, inputs, nextGroup++, null);
    }

    internal int SchemaBarrier(IPropertyReferenceOperation property)
    {
        int step = Steps.Count;
        Steps.Add(new(step, EvaluationStepKind.SchemaBarrier, property.Syntax.Span, [], property.Type));
        return step;
    }

    internal void CaptureAssignment(SchemaAssignment assignment, IPropertyReferenceOperation table)
    {
        var operation = RuntimeValuePlanner.Describe(assignment.Call, assignment.Binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        foreach (var argument in assignment.Call.Arguments)
        {
            int ordinal = argument.Parameter!.Ordinal;
            if (ordinal == 0)
            {
                int step = SchemaBarrier(table);
                inputs.Add(new(inputs.Count, step, EvaluationInputKind.Barrier, table.Type!, table, table.Syntax.Span,
                    operation.Conversions[inputs.Count], ordinal, null, null, null));
            }
            else
                inputs.Add(Input(argument, operation, inputs.Count, ordinal == 1 ? EvaluationInputKind.Barrier : EvaluationInputKind.RawValue,
                    [], null, ordinal == 1 ? EvaluationStepKind.SchemaBarrier : EvaluationStepKind.Value));
        }
        FinishGroup(assignment.Call, assignment.Binding, operation, inputs, nextGroup++, null);
    }

    private EvaluationGroupInput Input(IArgumentOperation argument, BoundOperation operation, int index,
        EvaluationInputKind kind, ImmutableArray<int> dependencies, int? nestedGroup, EvaluationStepKind valueKind = EvaluationStepKind.Value)
    {
        var parameter = argument.Parameter!;
        var span = RuntimeValuePlanner.SourceExpression(argument).Span;
        int step = Steps.Count;
        Steps.Add(new(step, valueKind, span, dependencies, parameter.Type));
        return new(index, step, kind, parameter.Type, argument.Value, span, operation.Conversions[operation.ParameterOrdinals.IndexOf(parameter.Ordinal)],
            parameter.Ordinal, null, nestedGroup, null);
    }

    private ImmutableArray<RawOperandCapture> FinishGroup(IInvocationOperation call, MethodBinding binding,
        BoundOperation operation, ImmutableArray<EvaluationGroupInput>.Builder inputs, int group, int? parentGroup,
        IReadOnlyList<SqlTypeDescriptor>? elementTypes = null, SqlTypeDescriptor? scalarType = null, IReadOnlyDictionary<int, SqlTypeDescriptor>? rawTypes = null,
        ImmutableArray<SqlTypeDescriptor> receiverTypes = default)
    {
        // All operands have been evaluated in C# source order. The registered Fluent body
        // snapshots its raw arguments in declared parameter order, even for named calls.
        var result = ImmutableArray.CreateBuilder<GroupResultSlot>();
        var steps = ImmutableArray.CreateBuilder<int>();
        var raw = ImmutableArray.CreateBuilder<RawOperandCapture>();
        foreach (var value in inputs.Where(i => i.Kind == EvaluationInputKind.RawValue).OrderBy(i => i.ParameterOrdinal))
        {
            var contracts = model.Compilation.SourceModule.ReferencedAssemblySymbols.Single(a => a.Name == "Korda.Orm.Contracts");
            var captureMethod = contracts.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture").OfType<IMethodSymbol>().Single();
            // The CLR row is one C# argument. Its readonly components are frozen after every argument was evaluated.
            var sequence = FixedRowComparison.RecordSequence(value.ParameterType);
            var record = sequence ?? (FixedRowComparison.IsRecord(value.ParameterType) ? (INamedTypeSymbol)value.ParameterType : null);
            var valueArray = ConditionalFieldRecipe.Raw(binding) && call.TargetMethod.Parameters[value.ParameterOrdinal].IsParams
                ? value.ParameterType as IArrayTypeSymbol : null;
            bool dynamicRows = FixedRowComparison.DynamicRecordSequence(value.ParameterType);
            bool dynamicRecord = dynamicRows || FixedRowComparison.IsDynamicRecord(value.ParameterType);
            ImmutableArray<ITypeSymbol> components = dynamicRecord
                ? [.. receiverTypes.Select(type => ScalarValueType.Of(type).Symbol(model.Compilation))]
                : FixedRowComparison.CollectionElement(value.ParameterType) is not null && binding.ResultRuleId == "mutation.typed-values"
                    ? FixedRowComparison.ObjectCarriers(FixedRowComparison.CollectionArray(value.Expression))!.Value
                : FixedRowComparison.ObjectSequence(value.ParameterType) ? FixedRowComparison.ObjectCarriers(value.Expression)!.Value
                : valueArray is not null ? [valueArray.ElementType] : record?.TypeArguments ?? [value.ParameterType];
            int count = sequence is null && !dynamicRows && valueArray is null ? 1 : FixedRowComparison.RecordSequenceLength(value.Expression)!.Value;
            for (int offset = 0; offset < count * components.Length; offset++)
            {
                int index = offset % components.Length;
                var component = binding.ResultRuleId == "mutation.captured-limit" && value.ParameterType is INamedTypeSymbol { Name: nameof(CapturedParameter<int>), TypeArguments: [var number] }
                    ? number : components[index];
                int ordinal = Captures.Count, step = Steps.Count;
                var parameter = call.TargetMethod.Parameters[value.ParameterOrdinal];
                var capture = QueryOrderProof.RawCount(call.TargetMethod, parameter) && parameter.Type.SpecialType == SpecialType.System_Int32
                    ? captureMethod.ContainingType.GetMembers(nameof(ParameterCapture.NonNegativeInt32)).OfType<IMethodSymbol>().Single()
                    : captureMethod.Construct(component);
                Steps.Add(new(step, EvaluationStepKind.Capture, call.Syntax.Span,
                    [.. inputs.Select(i => i.EvaluationStepOrdinal), .. steps], component));
                var descriptor = Metadata(component, model.Compilation,
                    elementTypes is not null ? elementTypes[value.ExpandedElementIndex!.Value] :
                    rawTypes?.GetValueOrDefault(value.ParameterOrdinal) ?? scalarType ??
                    (receiverTypes.IsDefault ?
                        ScalarFunctionRecipes.ReferenceCapture(binding, call.TargetMethod, call.TargetMethod.Parameters[value.ParameterOrdinal]) :
                        receiverTypes[record is not null || dynamicRecord ? index : result.Count]));
                Captures.Add(new(ordinal, component, descriptor, value.Expression, operation, value.ParameterOrdinal,
                    capture, null, step, result.Count));
                result.Add(new(result.Count, ordinal, component, descriptor));
                steps.Add(step);
                raw.Add(new(value.ParameterOrdinal, ordinal));
            }
        }
        groups.Add(new(group, operation, call.Syntax.Span, parentGroup, inputs.ToImmutable(), binding.EvaluationRecipeId,
            steps.ToImmutable(), new(group, GroupName(group), result.ToImmutable())));
        return raw.ToImmutable();
    }

    // The SQL layout depends on the immutable descriptor. Its copy policy still belongs
    // to the actual SqlType argument and must run at the original call boundary.
    private bool FixedProjectionCapture(IInvocationOperation value, IOperation input, string member)
    {
        if (RetainsCaptureTypeAtSource) return UsesFixedDescriptor(model, input, member);
        if (!UsesFixedDescriptor(model, input, member)) return false;
        if (value.Parent is not IArgumentOperation { Parent: IInvocationOperation projection } ||
            matcher.Match(projection.TargetMethod).Binding?.OperationId != "select.projection") return false;
        // A later raw field operation could inherit this policy. This route only consumes the
        // already frozen projection and independent pagination arguments.
        for (var parent = projection.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is not IInvocationOperation call) continue;
            if (call.Syntax == site.Root.Syntax) return true;
            if (matcher.Match(call.TargetMethod).Binding?.OperationId is not ("query.limit" or "query.offset")) return false;
        }
        return false;
    }

    // This only proves the descriptor. A caller can use this proof when it keeps the
    // actual runtime SqlType and its snapshot policy at the source binding boundary.
    internal static bool UsesFixedDescriptor(SemanticModel model, IOperation input, string member) =>
        KnownDescriptor(model, input, member) ||
        input is IInvocationOperation { TargetMethod: { Name: nameof(SqlTypes.Define), Arity: 1 } factory } define &&
        SymbolEqualityComparer.Default.Equals(factory.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlTypes")) &&
        define.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is IPropertyReferenceOperation
            { Instance: { } source, Property.Name: nameof(SqlType<int>.Descriptor) } descriptor &&
        SymbolEqualityComparer.Default.Equals(descriptor.Property.ContainingType.OriginalDefinition,
            model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlType`1")) && KnownDescriptor(model, source, member);

    internal static bool KnownDescriptor(SemanticModel model, IOperation input, string member) =>
        input is IPropertyReferenceOperation { Instance: null } property && property.Property.Name == member &&
        property.Property.ContainingAssembly.Name == "Korda.Orm.Types" &&
        SymbolEqualityComparer.Default.Equals(property.Property.ContainingType,
            model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlTypes"));

    private string GroupName(int id) => $"Tokens_{site.SiteId}_{id}";

    private ScalarExpressionPlan? Reject(IOperation origin, string code, string reason)
    {
        Problem = new(origin, code, reason);
        return null;
    }
}
