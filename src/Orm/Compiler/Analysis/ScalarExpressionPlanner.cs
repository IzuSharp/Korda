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
    internal SqlTypeDescriptor Int32Descriptor { get; } = Metadata(model.Compilation.GetSpecialType(SpecialType.System_Int32), model.Compilation);
    internal SqlTypeDescriptor TextDescriptor { get; } = Metadata(model.Compilation.GetSpecialType(SpecialType.System_String), model.Compilation);

    private static SqlTypeDescriptor Metadata(ITypeSymbol carrier, Microsoft.CodeAnalysis.Compilation compilation, SqlTypeDescriptor? builtin = null)
    {
        builtin ??= ScalarValueType.Find(carrier)!.Descriptor;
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
        if (id is "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown" && call.Arguments.IsEmpty)
            return new(binding, call, null, null, [], []);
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
        if (QueryOrderProof.Page(id))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (QueryOrderProof.Set(id)) return Composite(call, binding, null, 2, false, parentGroup);
        if (id == "query.seek" && QueryOrderProof.Cursor(call.TargetMethod))
        {
            if (call.TargetMethod.Parameters.Skip(1).Any(p => !QueryOrderProof.ScalarCursorInput(p.Type) &&
                FixedRowComparison.FieldSequence(p.Type) is null && p.Type is not INamedTypeSymbol { Name: "Field", Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts" }))
                return Reject(call, "ORMPC012", "The cursor needs a statically typed SQL field or scalar.");
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        }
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
                FixedRowComparison.PositionalAggregate(source.TargetMethod) || ScalarFieldCompiler.VariableAggregate(source.TargetMethod);
            if (!supported) return Reject(call, "ORMPC012", "This row-model source has no frozen field proof.");
            return Composite(call, binding, null, 1, false, parentGroup);
        }
        if (id is "nested.multiset-agg" or "nested.multiset-agg-distinct" && ScalarFieldCompiler.VariableAggregate(call.TargetMethod))
            return Composite(call, binding, null, 1, false, parentGroup);
        if (id == "row.static-mapping" && RowMappingProof.Matches(call.TargetMethod))
            return Composite(call, binding, null, 2, false, parentGroup);
        if (id is "nested.row" or "nested.multiset-agg" or "nested.multiset-agg-distinct" && DtoProjectionProof.DeclaredNested(call.TargetMethod))
            return Composite(call, binding, null, 3, false, parentGroup);
        if (id is "nested.multiset-agg" or "nested.multiset-agg-distinct" && FixedRowComparison.PositionalAggregate(call.TargetMethod))
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id == "row.collector") return Collector(call, binding, parentGroup);
        if (FixedRowComparison.IsOperation(id))
        {
            if (!FixedRowComparison.Supports(binding, call.TargetMethod))
                return Reject(call, "ORMPC012", "The row operation requires fixed SQL fields with typed scalar recipes.");
            int arity = call.TargetMethod.Parameters.Length;
            var row = Composite(call, binding, null, arity, false, parentGroup);
            if (row is null || !FixedRowComparison.DegreeAccessor(call.TargetMethod)) return row;
            var fields = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            try { return row with { ConstantValue = fields.Row(row.Operands.Single()).Types.Length }; }
            catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
        }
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
        if (id is "atom.a02.value" or "atom.a02.literal" && ScalarValueType.Find(carrier) is { } captureType)
            return Leaf(call, binding, parentGroup, captureType);
        if (ScalarFunctionRecipes.TryGet(binding, out var function) && ScalarFunctions.Signature(function) is { } signature)
        {
            if (call.Arguments.Length < signature.MinimumArguments || call.Arguments.Length > signature.Inputs.Length ||
                ScalarValueType.Find(carrier)?.Descriptor != ScalarFunctions.Descriptor(signature.Result, false))
                return Reject(call, "ORMPC012", "The scalar signature does not match the registered function.");
            return Composite(call, binding, field, call.Arguments.Length, false, parentGroup, signature: signature);
        }
        if (carrier.SpecialType == SpecialType.System_String && TextFieldRecipes.Has(binding) ||
            carrier.SpecialType == SpecialType.System_Int32 && TextFieldRecipes.IsMeasure(binding))
            return Composite(call, binding, field, binding.ParameterRoles.Length, false, parentGroup, SpecialType.System_String);
        if (ArithmeticRecipe.Kind(binding) is { } kind)
        {
            var input = ArithmeticRecipe.Input(call.TargetMethod)?.SpecialType ?? SpecialType.None;
            var result = input == SpecialType.System_Int32 ? SpecialType.System_Int64 : input;
            if (result is not (SpecialType.System_Int64 or SpecialType.System_Double or SpecialType.System_Decimal) ||
                carrier.SpecialType != result)
                return Reject(call, "ORMPC012", "The promoted arithmetic result does not match the field.");
            int count = kind is ArithmeticKind.Abs or ArithmeticKind.Negate ? 1 : 2;
            return Composite(call, binding, field, count, allowRawRight: true, parentGroup, input);
        }
        if (carrier.SpecialType != SpecialType.System_Int32)
            return Reject(call, "ORMPC012", "This scalar carrier has no typed result recipe.");
        if (id is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two" && call.Arguments.IsEmpty)
            return new(binding, call, id == "atom.a02.zero" ? 0 : id == "atom.a02.one" ? 1 : 2, null, [], []);
        if (IntegerFieldRecipe.TryGet(binding, out var recipe))
            return Composite(call, binding, field, recipe.Arity, allowRawRight: false, parentGroup);
        return Reject(call, "ORMPC012", "This scalar operation has no typed lowering recipe.");
    }

    private ScalarExpressionPlan? Leaf(IInvocationOperation call, MethodBinding binding, int? parentGroup, ScalarValueType type)
    {
        var arguments = call.Arguments;
        var value = arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0);
        if (arguments.Length is not (1 or 2) || value?.Parameter is null || ScalarValueType.Find(value.Parameter.Type) != type ||
            arguments.Any(a => a.Parameter?.RefKind != RefKind.None) ||
            arguments.Length == 2 && !KnownDescriptor(model, arguments.Single(a => a.Parameter!.Ordinal == 1).Value, type.Member))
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
            var constant = ScalarLiteralConstant.Read(value.Value, site.MaxSqlBytes, out bool exceedsLimit);
            if (exceedsLimit)
                return Reject(value.Value, "ORMPC010", $"The structural integer exceeds KordaOrmMaxSqlBytes={site.MaxSqlBytes}.");
            if (!constant.HasValue)
                return Reject(value.Value, "ORMPC004", "A structural SQL literal requires a C# constant.");
            if (constant.Value is null && type.Descriptor.Nullability != SqlNullability.Nullable &&
                !ScalarValueType.UsesInferredText(binding, call.TargetMethod))
                return Reject(value.Value, "ORMPC008", "NULL cannot be a structural literal of a required SQL type.");
            return new(binding, call, constant.Value, null, [], []);
        }
        int captured = FinishGroup(call, binding, operation, inputs, id, parentGroup).Single().CaptureOrdinal;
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

    private ScalarExpressionPlan? Composite(IInvocationOperation call, MethodBinding binding, INamedTypeSymbol? field,
        int arity, bool allowRawRight, int? parentGroup, SpecialType childCarrier = SpecialType.System_Int32,
        ScalarFunctionSignature? signature = null)
    {
        if (call.Arguments.Length != arity || call.Arguments.Any(a => a.Parameter?.RefKind != RefKind.None))
            return Reject(call, "ORMPC012", "Unexpected scalar operation inputs.");
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        int receiverCount = FixedRowComparison.IsInstanceRangeEnd(call.TargetMethod) || ScalarFieldCompiler.OperandRead(call.TargetMethod) || NestedQueryProof.Recovery(call.TargetMethod) ? 1 : 0;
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
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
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
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null, receiverInputs: 1));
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
            if ((DtoProjectionProof.DeclaredNested(call.TargetMethod) || QueryOrderProof.Collection(call.TargetMethod) && NestedQueryProof.Collection(call.TargetMethod)) && parameter.Ordinal is 1 or 2)
            {
                if (argument.Value.ConstantValue is not { HasValue: true, Value: null })
                    return Reject(argument.Value, "ORMPC004", "A mapped nested projection requires known mapping and budget arguments.");
                if (argument.ArgumentKind != ArgumentKind.DefaultValue)
                    inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId is "row.compare" or "row.quantified" or "row.subquery-compare" && binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.StructuralConstant)
            {
                if (argument.Value.ConstantValue is not { HasValue: true, Value: int value })
                    return Reject(argument.Value, "ORMPC004", "A row comparator requires a C# constant.");
                var rowComparator = (ComparisonKind)value;
                structural = rowComparator;
                if (!Enum.IsDefined(rowComparator))
                    return Reject(argument.Value, "ORMPC008", SqlSemanticBuilder.UnsupportedType("Row.Compare").Message);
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
            if (FixedRowComparison.ObjectSequence(parameter.Type) && binding.OperationId is "row.range" or "row.compare" or "row.constructor")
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
            bool fieldSequence = FixedRowComparison.FieldSequence(parameter.Type) is not null || QueryOrderProof.Sequence(parameter.Type) is not null;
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
            var expected = signature is null ? childCarrier : ScalarValueType.Of(ScalarFunctions.Descriptor(signature.Inputs[parameter.Ordinal], false)).Carrier;
            if (binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.RuntimeValue &&
                (binding.OperationId == "query.seek" && QueryOrderProof.ScalarCursorInput(parameter.Type) ||
                 binding.OperationId is "row.constructor" or "row.compare" or "row.overlaps" or "row.range" or "row.record" ||
                 (signature is not null || childCarrier == SpecialType.System_String) && parameter.Type.SpecialType == expected ||
                 allowRawRight && parameter.Ordinal == 1 && parameter.Type.SpecialType == expected))
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.RawValue, [], null));
                continue;
            }
            if (field is not null && (parameter.Type is not INamedTypeSymbol { TypeArguments: [var childValue] } childType || childValue.SpecialType != expected ||
                !SymbolEqualityComparer.Default.Equals(childType.OriginalDefinition, field)))
                return Reject(argument.Value, "ORMPC012", "The field operand must match the registered scalar type.");
            int start = Steps.Count;
            int group = nextGroup;
            var operand = argument.Value;
            MethodBinding? recordRowProperty = null;
            if (parameter.Ordinal == 0 && (binding.OperationId == "row.components" ||
                FixedRowComparison.IsVariableRow(parameter.Type)) && operand is IPropertyReferenceOperation
                { Property.GetMethod: { } getter, Instance: IInvocationOperation record })
            {
                recordRowProperty = matcher.Match(getter).Binding;
                if (recordRowProperty?.OperationId is not ("model.n01.record.read-fieldsrow" or "model.n01.record.read-valuesrow") ||
                    matcher.Match(record.TargetMethod).Binding?.OperationId != "row.record")
                    return Reject(operand, "ORMPC003", "The requested record row requires a closed record construction.");
                operand = record;
            }
            var child = binding.OperationId == "row.constructor" || (binding.OperationId is "query.order" or "order.key" or "query.seek" || QueryOrderProof.Page(binding.OperationId)) && parameter.Ordinal > 0 ||
                binding.OperationId == "nested.multiset" && parameter.Type.Name == nameof(IField)
                ? ProjectedField(operand, id) : Build(operand, id);
            if (child is null) return null;
            if (recordRowProperty is not null) child = child with { RecordRowProperty = recordRowProperty };
            children[parameter.Ordinal + receiverCount] = child;
            bool nested = nextGroup != group;
            var kind = nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier;
            inputs.Add(Input(argument, operation, inputs.Count, kind,
                [.. Enumerable.Range(start, Steps.Count - start)], nested ? group : null, receiverInputs: receiverCount));
        }
        // Ordinary scalar and row comparisons use the left field descriptors to snapshot raw operands.
        ImmutableArray<SqlTypeDescriptor> receiverTypes = default;
        ImmutableArray<string?> recordConversions = default;
        if (binding.OperationId == "query.seek" && inputs.Any(i => i.Kind == EvaluationInputKind.RawValue))
        {
            var fields = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            try
            {
                var witnesses = SeekOperations.CursorWitnesses(fields.Subquery(children[0]!), arity - 1);
                var descriptors = ImmutableArray.CreateBuilder<SqlTypeDescriptor>();
                foreach (var input in inputs.Where(i => i.Kind == EvaluationInputKind.RawValue).OrderBy(i => i.ParameterOrdinal))
                {
                    var scalar = ScalarValueType.Find(input.ParameterType)!;
                    var descriptor = witnesses[input.ParameterOrdinal - 1]?.TypeDescriptor ??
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
        var rawCaptures = FinishGroup(call, binding, operation, inputs, id, parentGroup, receiverTypes);
        return new(binding, call, structural, null, [.. children.OfType<ScalarExpressionPlan>(), .. rowList], rawCaptures)
            { RecordConversions = recordConversions, ReceiverProperty = receiverProperty };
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
        EvaluationInputKind kind, ImmutableArray<int> dependencies, int? nestedGroup, EvaluationStepKind valueKind = EvaluationStepKind.Value,
        int receiverInputs = 0)
    {
        var parameter = argument.Parameter!;
        var span = RuntimeValuePlanner.SourceExpression(argument).Span;
        int step = Steps.Count;
        Steps.Add(new(step, valueKind, span, dependencies, parameter.Type));
        return new(index, step, kind, parameter.Type, argument.Value, span, operation.Conversions[index - receiverInputs],
            parameter.Ordinal, null, nestedGroup, null);
    }

    private ImmutableArray<RawOperandCapture> FinishGroup(IInvocationOperation call, MethodBinding binding,
        BoundOperation operation, ImmutableArray<EvaluationGroupInput>.Builder inputs, int group, int? parentGroup,
        ImmutableArray<SqlTypeDescriptor> receiverTypes = default)
    {
        // All operands have been evaluated in C# source order. The registered Fluent body
        // snapshots its raw arguments in declared parameter order, even for named calls.
        var result = ImmutableArray.CreateBuilder<GroupResultSlot>();
        var steps = ImmutableArray.CreateBuilder<int>();
        var raw = ImmutableArray.CreateBuilder<RawOperandCapture>();
        var inferredType = ScalarValueType.UsesInferredText(binding, call.TargetMethod) ? SqlTypes.NullableText.Descriptor : null;
        foreach (var value in inputs.Where(i => i.Kind == EvaluationInputKind.RawValue).OrderBy(i => i.ParameterOrdinal))
        {
            var contracts = model.Compilation.SourceModule.ReferencedAssemblySymbols.Single(a => a.Name == "Korda.Orm.Contracts");
            var captureMethod = contracts.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture").OfType<IMethodSymbol>().Single();
            // The CLR row is one C# argument. Its readonly components are frozen after every argument was evaluated.
            var sequence = FixedRowComparison.RecordSequence(value.ParameterType);
            var record = sequence ?? (FixedRowComparison.IsRecord(value.ParameterType) ? (INamedTypeSymbol)value.ParameterType : null);
            bool dynamicRows = FixedRowComparison.DynamicRecordSequence(value.ParameterType);
            bool dynamicRecord = dynamicRows || FixedRowComparison.IsDynamicRecord(value.ParameterType);
            ImmutableArray<ITypeSymbol> components = dynamicRecord
                ? [.. receiverTypes.Select(type => ScalarValueType.Of(type).Symbol(model.Compilation))]
                : FixedRowComparison.ObjectSequence(value.ParameterType) ? FixedRowComparison.ObjectCarriers(value.Expression)!.Value
                : record?.TypeArguments ?? [value.ParameterType];
            int count = sequence is null && !dynamicRows ? 1 : FixedRowComparison.RecordSequenceLength(value.Expression)!.Value;
            for (int offset = 0; offset < count * components.Length; offset++)
            {
                int index = offset % components.Length;
                var component = components[index];
                int ordinal = Captures.Count, step = Steps.Count;
                var capture = captureMethod.Construct(component);
                Steps.Add(new(step, EvaluationStepKind.Capture, call.Syntax.Span,
                    [.. inputs.Select(i => i.EvaluationStepOrdinal), .. steps], component));
                var descriptor = Metadata(component, model.Compilation,
                    receiverTypes.IsDefault ? inferredType : receiverTypes[record is not null || dynamicRecord ? index : result.Count]);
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
