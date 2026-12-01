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

internal sealed class ScalarExpressionPlanner(SemanticModel model, QuerySite site, KnownMethodMatcher matcher, CancellationToken token)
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
        if (id is "select.projection" or "select.distinct-projection" && binding.ResultRuleId == "projection.row" &&
            FixedRowComparison.RowSubqueryKind(call.TargetMethod.ReturnType) == "Query")
            return Composite(call, binding, null, call.TargetMethod.Parameters.Length, false, parentGroup);
        if (id is "select.projection" or "select.distinct-projection" or "select.where" or "atom.a04.and" or "atom.a04.or" or "atom.a04.not")
            return Composite(call, binding, null, id is "select.projection" or "select.distinct-projection" or "atom.a04.not" ? 1 : 2, false, parentGroup);
        if (id == "pg-type.range-contains")
        {
            var descriptor = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var declaration = PostgresDeclarationRecipe.FromReceiver(descriptor.Value, model.Compilation);
            if (declaration is null || ScalarValueType.Find(call.TargetMethod.TypeArguments[1]) is null)
                return Reject(call, "ORMPC012", "The PostgreSQL range declaration and element must have closed recipes.");
            if (declaration.Member is not (nameof(AdvancedTypeCatalog.Int4Range) or nameof(AdvancedTypeCatalog.Int8Range)))
                return Reject(call, "ORMPC008", SqlSemanticBuilder.TypeMismatch("RangeContains").Message);
            return Composite(call, binding, null, 3, false, parentGroup, rangeDeclaration: declaration);
        }
        if (FixedRowComparison.IsOperation(id))
        {
            if (!FixedRowComparison.Supports(binding, call.TargetMethod))
                return Reject(call, "ORMPC012", "The row operation requires fixed SQL fields with typed scalar recipes.");
            int arity = call.TargetMethod.Parameters.Length;
            return Composite(call, binding, null, arity, false, parentGroup);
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
        if (binding.ReceiverRole == ReceiverRole.Descriptor && !binding.ReceiverOperations.IsEmpty)
        {
            var declaration = PostgresDeclarationRecipe.FromReceiver(call.Instance, model.Compilation);
            if (declaration is null || binding.EvaluationRecipeId != "postgres.declaration.capture" ||
                call.Arguments is not [{ Parameter: { RefKind: RefKind.None } parameter } argument] ||
                !SymbolEqualityComparer.Default.Equals(parameter.Type, carrier) ||
                call.Instance?.Syntax is not ExpressionSyntax receiver ||
                !binding.ReceiverOperations.Contains(new(declaration.Member, declaration.OperationId, declaration.AvailabilityId)))
                return Reject(call, "ORMPC012", "The PostgreSQL value requires a proved closed declaration and capture policy.");
            var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
            int receiverStep = Steps.Count;
            Steps.Add(new(receiverStep, EvaluationStepKind.Value, receiver.Span, [], call.Instance.Type));
            var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
            inputs.Add(new(0, receiverStep, EvaluationInputKind.Barrier, call.Instance.Type!, call.Instance,
                receiver.Span, model.GetConversion(receiver, token), -1, null, null, null));
            var valueInput = Input(argument, operation, 0, EvaluationInputKind.RawValue, [receiverStep], null);
            inputs.Add(valueInput with { InputIndex = 1 });
            int captured = FinishGroup(call, binding, operation, inputs, nextGroup++, parentGroup, [declaration.ValueType.Descriptor]).Single().CaptureOrdinal;
            return new ScalarExpressionPlan(binding, call, null, captured, [], []) { Declaration = declaration };
        }
        if (id is "atom.a02.value" or "atom.a02.literal" && ScalarValueType.Find(carrier) is { } captureType)
            return Leaf(call, binding, parentGroup, captureType);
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
        foreach (var argument in arguments)
        {
            var kind = argument.Parameter!.Ordinal == 0 ? EvaluationInputKind.RawValue : EvaluationInputKind.Barrier;
            inputs.Add(Input(argument, operation, inputs.Count, kind, [], null));
        }
        if (binding.OperationId == "atom.a02.literal")
        {
            var constant = ScalarLiteralConstant.Read(value.Value, site.MaxSqlBytes, out bool exceedsLimit);
            if (exceedsLimit)
                return Reject(value.Value, "ORMPC010", $"The structural integer exceeds KordaOrmMaxSqlBytes={site.MaxSqlBytes}.");
            if (!constant.HasValue)
                return Reject(value.Value, "ORMPC004", "A structural SQL literal requires a C# constant.");
            if (constant.Value is null && type.Descriptor.Nullability != SqlNullability.Nullable &&
                !ScalarValueType.UsesInferredReference(binding, call.TargetMethod))
                return Reject(value.Value, "ORMPC008", "NULL cannot be a structural literal of a required SQL type.");
            return new(binding, call, constant.Value, null, [], []);
        }
        int id = nextGroup++;
        int captured = FinishGroup(call, binding, operation, inputs, id, parentGroup).Single().CaptureOrdinal;
        return new(binding, call, null, captured, [], []);
    }

    private static bool MatchesScalarType(ITypeSymbol carrier, ScalarType expected) =>
        ScalarValueType.Find(carrier) is { Descriptor: var descriptor } &&
        descriptor == ScalarFunctions.Descriptor(expected, descriptor.Nullability == SqlNullability.Nullable);

    private ScalarExpressionPlan? Composite(IInvocationOperation call, MethodBinding binding, INamedTypeSymbol? field,
        int arity, bool allowRawRight, int? parentGroup, SpecialType childCarrier = SpecialType.System_Int32,
        ScalarFunctionSignature? signature = null, bool liftedArithmetic = false, PostgresDeclarationRecipe? rangeDeclaration = null)
    {
        if (call.Arguments.Length != arity || call.Arguments.Any(a => a.Parameter?.RefKind != RefKind.None))
            return Reject(call, "ORMPC012", "Unexpected scalar operation inputs.");
        int id = nextGroup++;
        var operation = RuntimeValuePlanner.Describe(call, binding, model, token);
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        int receiverCount = FixedRowComparison.IsInstanceRangeEnd(call.TargetMethod) ? 1 : 0;
        var children = new ScalarExpressionPlan?[arity + receiverCount];
        if (receiverCount == 1)
        {
            var receiver = call.Instance!;
            int start = Steps.Count, group = nextGroup;
            var stage = Build(receiver, id);
            if (stage is null) return null;
            children[0] = stage;
            int step = Steps.Count;
            Steps.Add(new(step, EvaluationStepKind.Value, receiver.Syntax.Span, [.. Enumerable.Range(start, step - start)], receiver.Type!));
            inputs.Add(new(0, step, EvaluationInputKind.NestedResult, receiver.Type!, receiver, receiver.Syntax.Span,
                model.GetConversion((ExpressionSyntax)receiver.Syntax, token), -1, null, group, null));
        }
        var rowList = ImmutableArray.CreateBuilder<ScalarExpressionPlan>();
        ComparisonKind? rowComparator = null;
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (rangeDeclaration is not null && parameter.Ordinal == 0)
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId is "row.compare" or "row.quantified" or "row.subquery-compare" && binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.StructuralConstant)
            {
                if (argument.Value.ConstantValue is not { HasValue: true, Value: int value })
                    return Reject(argument.Value, "ORMPC004", "A row comparator requires a C# constant.");
                rowComparator = (ComparisonKind)value;
                if (!Enum.IsDefined(rowComparator.Value))
                    return Reject(argument.Value, "ORMPC008", SqlSemanticBuilder.UnsupportedType("Row.Compare").Message);
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier, [], null));
                continue;
            }
            if (binding.OperationId == "row.membership" && FixedRowComparison.RecordSequence(parameter.Type) is not null)
            {
                if (FixedRowComparison.RecordSequenceLength(argument.Value) is null)
                    return Reject(argument.Value, "ORMPC004", "A row list requires a statically proved finite array.");
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.RawValue, [], null));
                continue;
            }
            if (binding.OperationId == "row.membership" && FixedRowComparison.SqlRowSequence(parameter.Type) is not null)
            {
                if (FixedRowComparison.SequenceElements(argument.Value) is not { } elements)
                    return Reject(argument.Value, "ORMPC004", "A SQL row list requires a statically proved finite array.");
                int firstStep = Steps.Count;
                foreach (var element in elements)
                {
                    var row = Build(element, id);
                    if (row is null) return null;
                    if (row.Binding.OperationId != "row.constructor")
                        return Reject(element, "ORMPC003", "A SQL row list requires a proved row construction.");
                    rowList.Add(row);
                }
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.Barrier,
                    [.. Enumerable.Range(firstStep, Steps.Count - firstStep)], null));
                continue;
            }
            bool MatchesCarrier(ITypeSymbol value) =>
                signature is not null ? MatchesScalarType(value, ScalarFunctionRecipes.Input(signature, parameter.Ordinal)) :
                liftedArithmetic ? ScalarValueType.Find(value)?.Carrier == childCarrier : value.SpecialType == childCarrier;
            if (binding.ParameterRoles[parameter.Ordinal].Role == ArgumentRole.RuntimeValue &&
                (binding.OperationId is "row.constructor" or "row.compare" or "row.range" or "row.record" ||
                 MatchesCarrier(parameter.Type) && (signature is not null || childCarrier == SpecialType.System_String ||
                     allowRawRight && parameter.Ordinal == 1)))
            {
                inputs.Add(Input(argument, operation, inputs.Count, EvaluationInputKind.RawValue, [], null));
                continue;
            }
            if (field is not null && (parameter.Type is not INamedTypeSymbol { TypeArguments: [var childValue] } childType || !MatchesCarrier(childValue) ||
                !SymbolEqualityComparer.Default.Equals(childType.OriginalDefinition, field)))
                return Reject(argument.Value, "ORMPC012", "The field operand must match the registered scalar type.");
            int start = Steps.Count;
            int group = nextGroup;
            var child = Build(argument.Value, id);
            if (child is null) return null;
            children[parameter.Ordinal + receiverCount] = child;
            bool nested = nextGroup != group;
            var kind = nested ? EvaluationInputKind.NestedResult : EvaluationInputKind.Barrier;
            inputs.Add(Input(argument, operation, inputs.Count, kind,
                [.. Enumerable.Range(start, Steps.Count - start)], nested ? group : null, receiverInputs: receiverCount));
        }
        // Ordinary scalar and row comparisons use the left field descriptors to snapshot raw operands.
        ImmutableArray<SqlTypeDescriptor> receiverTypes = default;
        if (inputs.Any(i => i.Kind == EvaluationInputKind.RawValue) &&
            (binding.OperationId is "row.compare" or "row.range" or "row.record" or "row.membership" || childCarrier == SpecialType.System_String && ScalarComparisonRecipe.Matches(binding.OperationId)))
        {
            var fields = new ScalarFieldCompiler(Captures.ToImmutable(), Int32Descriptor, TextDescriptor);
            try
            {
                var receiver = children[0]!;
                if (binding.OperationId == "row.range" && call.TargetMethod.Name == "And") receiver = receiver.Operands[0];
                receiverTypes = binding.OperationId is "row.compare" or "row.range" or "row.record" or "row.membership" ? fields.Row(receiver).Types :
                    [fields.Text(receiver).TypeDescriptor];
            }
            catch (ScalarValidationException invalid) { return Reject(invalid.Origin, "ORMPC008", invalid.Message); }
        }
        var rawCaptures = FinishGroup(call, binding, operation, inputs, id, parentGroup, receiverTypes);
        if (rangeDeclaration is not null && children[1]?.Declaration != rangeDeclaration)
            return Reject(call, "ORMPC012", "The range operand must retain the proved PostgreSQL declaration.");
        return new ScalarExpressionPlan(binding, call, rowComparator, null, [.. children.OfType<ScalarExpressionPlan>(), .. rowList], rawCaptures)
            { RangePredicate = rangeDeclaration };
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
        foreach (var value in inputs.Where(i => i.Kind == EvaluationInputKind.RawValue).OrderBy(i => i.ParameterOrdinal))
        {
            var contracts = model.Compilation.SourceModule.ReferencedAssemblySymbols.Single(a => a.Name == "Korda.Orm.Contracts");
            var captureMethod = contracts.GetTypeByMetadataName("Korda.Orm.ParameterCapture")!.GetMembers("Capture").OfType<IMethodSymbol>().Single();
            // The CLR row is one C# argument. Its readonly components are frozen after every argument was evaluated.
            var sequence = FixedRowComparison.RecordSequence(value.ParameterType);
            var record = sequence ?? (FixedRowComparison.IsRecord(value.ParameterType) ? (INamedTypeSymbol)value.ParameterType : null);
            ImmutableArray<ITypeSymbol> components = record?.TypeArguments ?? [value.ParameterType];
            int count = sequence is null ? 1 : FixedRowComparison.RecordSequenceLength(value.Expression)!.Value;
            for (int offset = 0; offset < count * components.Length; offset++)
            {
                int index = offset % components.Length;
                var component = components[index];
                int ordinal = Captures.Count, step = Steps.Count;
                var capture = captureMethod.Construct(component);
                Steps.Add(new(step, EvaluationStepKind.Capture, call.Syntax.Span,
                    [.. inputs.Select(i => i.EvaluationStepOrdinal), .. steps], component));
                var descriptor = Metadata(component, model.Compilation,
                    receiverTypes.IsDefault ? ScalarFunctionRecipes.ReferenceCapture(binding, call.TargetMethod,
                        call.TargetMethod.Parameters[value.ParameterOrdinal]) : receiverTypes[record is not null ? index : result.Count]);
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
