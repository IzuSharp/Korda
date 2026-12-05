using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand(KnownMethodMatcher matcher, ImmutableArray<string>.Builder recipes,
    IReadOnlyDictionary<ILocalSymbol, WindowHandle>? windowHandles = null, (IOperation Source, IField Field)? windowInput = null)
{
    internal bool ReadProjectedColumns { get; init; }
    internal bool CaptureDdlParameters { get; init; }
    internal List<IInvocationOperation> InlineParameters { get; } = [];
    internal IInvocationOperation? CapturedCall { get; init; }
    internal ImmutableArray<StructuralInputSlot> CapturedSlots { get; private set; }

    internal static Field<T> ParameterField<T>(SqlType<T> type, int ordinal) =>
        new Field<T>(type, SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1), type.Descriptor), ParameterValues.Empty);

    internal List<ILocalReferenceOperation> TableReads { get; } = [];
    private Dictionary<ILocalSymbol, IField>? retainedScalarAliases;

    internal sealed class Unproved(IOperation input, string code, string detail) : Exception(detail)
    {
        internal ScalarProblem Problem { get; } = new(input, code, detail);
    }

    internal bool TryRead(IArgumentOperation argument, out object? value, out ScalarProblem? problem)
    {
        try
        {
            value = Read(argument.Value, argument.Parameter!.Type);
            if (value is null && argument.Parameter.NullableAnnotation != NullableAnnotation.Annotated)
                throw new Unproved(argument.Value, "ORMPC008", "The DDL argument must be non-null.");
            problem = null;
            return true;
        }
        catch (Unproved failure) { problem = failure.Problem; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            problem = new(argument.Value, "ORMPC008", error.Message);
        }
        value = null;
        return false;
    }

    internal object? Read(IOperation input, ITypeSymbol type)
    {
        if (windowInput is { } captured && ReferenceEquals(captured.Source, input)) return captured.Field;
        if (windowHandles is not null && input is ILocalReferenceOperation handle && windowHandles.TryGetValue(handle.Local, out var parameter) &&
            type is INamedTypeSymbol { Name: "Param", TypeArguments: [var carrier] } && SymbolEqualityComparer.Default.Equals(parameter.Carrier, carrier))
            return parameter.Field;
        if (windowHandles is not null && input is IInvocationOperation { Arguments: [var handleArgument] } read &&
            matcher.Match(read.TargetMethod).Binding is { OperationId: "atom.a02.value", EvaluationRecipeId: "parameter.reference", ReplayRecipeId: { } valueRecipe } &&
            Read(handleArgument.Value, handleArgument.Parameter!.Type) is IField field)
        {
            recipes.Add(valueRecipe);
            return field;
        }
        if (input is IConversionOperation { OperatorMethod: null, Conversion: { IsReference: true, IsImplicit: true } } reference &&
            type is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T or SpecialType.System_Collections_Generic_IReadOnlyCollection_T })
            input = reference.Operand;
        if (input is IInvocationOperation keyCall && matcher.Match(keyCall.TargetMethod).Binding is { ReplayRecipeId: { } keyRecipe } keyMethod)
        {
            if (keyMethod.OperationId == "metadata.foreignkey.getinversekey" && keyCall.TargetMethod.ContainingType.Name == nameof(JoinOperations) &&
                keyCall.TargetMethod.Name == nameof(JoinOperations.Inverse) && keyCall.Arguments is [var keyArg] &&
                Read(keyArg.Value, keyArg.Parameter!.Type) is SqlConstraint foreignKey)
            {
                IncludesStructuralQuery = true;
                recipes.Add(keyRecipe);
                return foreignKey.Inverse();
            }
            if (keyMethod.OperationId is "join.inverse-key" or "join.inverse-key.ordered-fields" or "join.inverse-key.copied-fields" &&
                keyCall.Instance is { } keyReceiver && Read(keyReceiver, keyReceiver.Type!) is InverseForeignKey key)
            {
                IncludesStructuralQuery = true;
                recipes.Add(keyRecipe);
                return keyMethod.OperationId switch
                {
                    "join.inverse-key" => key.GetForeignKey(),
                    "join.inverse-key.ordered-fields" => key.GetForeignKeyFields(),
                    _ => key.GetForeignKeyFieldsArray()
                };
            }
        }
        if (input is IInvocationOperation tokenCall && TryReadFrozenValue(tokenCall, out var retainedToken)) return retainedToken;
        if (routineValues is not null && input is IInvocationOperation valueCall && routineValues.TryGetValue(input.Syntax.Span, out var capturedRoutineValue) &&
            input.Syntax.SyntaxTree == capturedRoutineValue.Call.Syntax.SyntaxTree && SymbolEqualityComparer.Default.Equals(valueCall.TargetMethod, capturedRoutineValue.Call.TargetMethod))
        {
            (readRoutineValues ??= []).Add(input.Syntax.Span);
            RelationsBeforeRoutineValue = RoutineRelationScope?.Used ?? 0;
            recipes.Add("Korda.Orm.Compilation.CompiledSqlValues.FromCaptured");
            if (capturedRoutineValue.Assignment) return ReadCapturedAssignment(valueCall, capturedRoutineValue.Field);
            if (!capturedRoutineValue.Comparison) return capturedRoutineValue.Field;
            var left = valueCall.Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
            if (Read(left.Value, left.Parameter!.Type) is not IField subject || subject.TypeDescriptor != capturedRoutineValue.Field.TypeDescriptor)
                throw ComparisonFailure(valueCall);
            recipes.Add(matcher.Match(valueCall.TargetMethod).Binding!.ReplayRecipeId!);
            return StructuralFieldDispatch.Visit(subject,
                new ClosedComparison(valueCall.TargetMethod.Name, [subject, capturedRoutineValue.Field], null, valueCall), valueCall);
        }
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var underlying] })
        {
            if (input.ConstantValue is { HasValue: true, Value: null }) return null;
            if (input is IConversionOperation { OperatorMethod: null } lift) input = lift.Operand;
            type = underlying;
        }
        type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

        if (input.ConstantValue is { HasValue: true } constant)
        {
            if (constant.Value is null) return null;
            if (type.SpecialType is SpecialType.System_String or SpecialType.System_Boolean or
                SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
                SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or
                SpecialType.System_Double or SpecialType.System_Single or SpecialType.System_Decimal)
                return constant.Value;
            if (constant.Value is int flag && type.TypeKind == TypeKind.Enum && type.ContainingAssembly.Name == "Korda.Orm.Contracts")
            {
                if (type.Name == nameof(CteMaterialization) && Enum.IsDefined((CteMaterialization)flag)) return (CteMaterialization)flag;
                if (type.Name == nameof(ComparisonKind)) return (ComparisonKind)flag;
                if (type.Name == nameof(Quantifier)) return (Quantifier)flag;
                if (type.Name == nameof(WindowExclusion)) return (WindowExclusion)flag;
                if (type.Name == nameof(WindowFrameUnit)) return (WindowFrameUnit)flag;
                if (type.Name == nameof(WindowValueOrigin)) return (WindowValueOrigin)flag;
                if (type.Name == nameof(NullTreatment)) return (NullTreatment)flag;
                if (type.Name == nameof(JoinKind) && Enum.IsDefined((JoinKind)flag)) return (JoinKind)flag;
                if (type.Name == nameof(SampleMethod) && Enum.IsDefined((SampleMethod)flag)) return (SampleMethod)flag;
                if (type.Name == nameof(SampleSizeType) && Enum.IsDefined((SampleSizeType)flag)) return (SampleSizeType)flag;
                if (type.Name == nameof(SortDirection) && Enum.IsDefined((SortDirection)flag)) return (SortDirection)flag;
                if (type.Name == nameof(NullOrder) && Enum.IsDefined((NullOrder)flag)) return (NullOrder)flag;
                if (type.Name == nameof(JoinHint) && Enum.IsDefined((JoinHint)flag)) return (JoinHint)flag;
            }
            if (type.TypeKind == TypeKind.Enum && type.ContainingAssembly.Name == "Korda.Orm.Language" && constant.Value is int number)
            {
                return type.ToDisplayString() switch
                {
                    "Korda.Orm.RoutineParameterMode" when Enum.IsDefined((RoutineParameterMode)number) => (RoutineParameterMode)number,
                    "Korda.Orm.RoutineVolatility" => (RoutineVolatility)number,
                    "Korda.Orm.SqlDatePart" when SameDatePart(type, input) => (SqlDatePart)number,
                    "Korda.Orm.XmlPassingMode" => (XmlPassingMode)number,
                    "Korda.Orm.SqlComparator" => (SqlComparator)number,
                    "Korda.Orm.JsonNullOption" => (JsonNullOption)number,
                    "Korda.Orm.JsonPathOutcome" => (JsonPathOutcome)number,
                    "Korda.Orm.ConditionOperator" when Enum.IsDefined((ConditionOperator)number) => (ConditionOperator)number,
                    "Korda.Orm.SqlPrivilege" when Enum.IsDefined((SqlPrivilege)number) => (SqlPrivilege)number,
                    "Korda.Orm.SqlDependencyMode" when Enum.IsDefined((SqlDependencyMode)number) => (SqlDependencyMode)number,
                    "Korda.Orm.SqlTableData" when Enum.IsDefined((SqlTableData)number) => (SqlTableData)number,
                    "Korda.Orm.SqlTableCommitAction" when Enum.IsDefined((SqlTableCommitAction)number) => (SqlTableCommitAction)number,
                    "Korda.Orm.SqlIdentityRestart" when Enum.IsDefined((SqlIdentityRestart)number) => (SqlIdentityRestart)number,
                    "Korda.Orm.SqlCommentObjectType" when Enum.IsDefined((SqlCommentObjectType)number) => (SqlCommentObjectType)number,
                    "Korda.Orm.SqlTableScope" when Enum.IsDefined((SqlTableScope)number) => (SqlTableScope)number,
                    _ => throw new Unproved(input, "ORMPC008", "Invalid structural DDL enum value.")
                };
            }
        }
        if (input is IPropertyReferenceOperation { Property.Name: nameof(Query<int>.Projection), Instance: { } origin } projectionRead &&
            IsContractProperty(projectionRead, "Query") && Read(origin, origin.Type!) is Query<object> selectQuery)
            return selectQuery.Projection;
        if (input is IPropertyReferenceOperation { Property.Name: nameof(Projection<int>.Shape), Instance: IPropertyReferenceOperation
            { Property.Name: nameof(Query<int>.Projection), Instance: { } shapeSource } projection } shape &&
            IsContractProperty(shape, "Projection") && IsContractProperty(projection, "Query") &&
            Read(shapeSource, shapeSource.Type!) is Query<object> projected)
            return projected.Projection.Shape;
        if (input is IObjectCreationOperation { Constructor: { } constructor } path &&
            constructor.ContainingAssembly.Name == "Korda.Orm.Language" &&
            constructor.GetDocumentationCommentId() == "M:Korda.Orm.JoinPath.#ctor(Korda.Orm.Table,Korda.Orm.SqlConstraint[])")
        {
            var args = path.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => Read(a.Value, a.Parameter!.Type)).ToArray();
            if (args is [Table endpoint, SqlConstraint[] keys]) return new JoinPath(endpoint, keys);
            throw new Unproved(path, "ORMPC004", "A join path requires a physical endpoint and declared keys.");
        }
        if (TryReadMaterializedRecords(input, out var recordRelation)) return recordRelation;
        if (TryReadArrayRelation(input, out var arrayRelation)) return arrayRelation;
        if (TryReadRelationColumns(input, out var declaredRelation)) return declaredRelation;
        if (TryReadFunctionOutput(input, out var output)) return output;
        if (TryReadDeclaredFragment(input, out var declaredPart)) return declaredPart;
        if (TryReadCase(input, out var conditional)) return conditional;
        if (TryReadText(input, out var textResult)) return textResult;
        if (TryReadNumericModel(input, out var numericModel)) return numericModel;
        if (TryReadModelCollection(input, out var collectionPart)) return collectionPart;
        if (TryReadOperatorPosition(input, out var position)) return position;
        if (TryReadTableRoutine(input, out var tableRoutine)) return tableRoutine;
        if (TryReadRoutine(input, out var routineValue)) return routineValue;
        if (TryReadSample(input, out var sampled)) return sampled;
        if (TryReadLocator(input, out var physical)) return physical;
        if (TryReadTemporal(input, out var dateValue)) return dateValue;
        if (TryReadEnumIndex(input, out var enumValue)) return enumValue;
        if (CaptureDdlParameters && input.Parent is IArgumentOperation { Parent: IInvocationOperation option } &&
            matcher.Match(option.TargetMethod).Binding?.ResultRuleId == "ddl.sequence-parameter" &&
            type is INamedTypeSymbol { OriginalDefinition.Name: "Param", TypeArguments.Length: 1 } &&
            type.ContainingAssembly.Identity.GetDisplayName() == typeof(Param<int>).Assembly.FullName)
            return ReadSequenceParameter(input);
        if (TryReadSequence(input, out var sequenceValue)) return sequenceValue;
        if (TryReadComposite(input, out var composite)) return composite;
        if (TryReadDecfloat(input, out var decfloatValue)) return decfloatValue;
        if (TryReadPercentile(input, out var percentile)) return percentile;
        if (TryReadSelection(input, out var selection)) return selection;
        if (TryReadGrouping(input, out var grouping)) return grouping;
        if (TryReadAggregate(input, out var aggregate)) return aggregate;
        if (TryReadTypedAtom(input, out var typedAtom)) return typedAtom;
        if (TryReadXml(input, out var xml)) return xml;
        if (TryReadQueryWitness(input, out var witnessed)) return witnessed;
        if (TryReadComparison(input, out var comparison)) return comparison;
        if (TryReadDocumentTable(input, out var rowSource)) return rowSource;
        if (TryReadDocument(input, out var document)) return document;
        if (TryReadConvertedAtom(input, out var convertedAtom)) return convertedAtom;
        if (TryReadCheckedAtom(input, out var checkedAtom)) return checkedAtom;
        if (input is IInvocationOperation rangeCall && matcher.Match(rangeCall.TargetMethod).Binding is
            { ResultRuleId: "advanced.range-membership" } rangeBinding)
        {
            var fields = new IField[2];
            foreach (var argument in rangeCall.Arguments)
                fields[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type) as IField ?? throw UnprovedInput(argument);
            recipes.Add(rangeBinding.ReplayRecipeId!);
            IncludesStructuralQuery = true;
            return SqlSemanticBuilder.RangeMembership(fields[0], fields[1]);
        }
        if (TryReadArray(input, out var arrayValue)) return arrayValue;
        if (TryReadWindow(input, out var window)) return window;
        if (TryReadStatements(input, out var statementsValue)) return statementsValue;
        if (TryReadControl(input, out var control)) return control;
        if (input is IDelegateCreationOperation naming && type is INamedTypeSymbol { DelegateInvokeMethod: not null } &&
            naming.Parent is IArgumentOperation { Parameter.Ordinal: 1, Parent: IInvocationOperation view } &&
            matcher.Match(view.TargetMethod).Binding is { ResultRuleId: "ddl.mapped-view" or "cte.query-model" or "metadata.cte-declaration" })
            return ReadProjectionName(naming);
        if (TryReadRecursiveCte(input, out var recursive)) return recursive;
        if (TryReadDeltaImage(input, out var image)) return image;
        if (input is IInvocationOperation write && TryReadWriteSource(write, out var writeSource)) return writeSource;
        if (input is IInvocationOperation returning && TryReadReturningModel(returning, out var rowModel)) return rowModel;
        if (TryReadWritableCte(input, out var writable)) return writable;
        if (TryReadCteQuery(input, out var withQuery)) return withQuery;
        if (TryReadDomainChecks(input, out var domainValue)) return domainValue;
        if (TryReadConstraint(input, out var declaredConstraint)) return declaredConstraint;
        if (TryReadDdlDeclaration(input, out var declarationValue)) return declarationValue;
        if (TryInspect(input, out var inspected)) return inspected;
        if (input is IInvocationOperation operationCall && TryReadRelational(operationCall, out var relational))
            return relational;
        if (type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() == "Korda.Orm.SqlName")
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            var name = NameInspectionLiteral.ReadIdentifier(input, matcher, bindings, out var reason)
                ?? throw new Unproved(input, reason, "The DDL name requires a structural identifier.");
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId!));
            return name;
        }
        if (type is IArrayTypeSymbol { Rank: 1 } array)
            return ReadArray(input, array.ElementType, enumerable: false);
        if (type is INamedTypeSymbol { TypeArguments: [var element], OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T or SpecialType.System_Collections_Generic_IReadOnlyCollection_T })
        {
            if (input is IConversionOperation { OperatorMethod: null, Operand.Type: IArrayTypeSymbol, Conversion.IsReference: true } cast)
                input = cast.Operand;
            if (input is IConversionOperation { OperatorMethod: null, Operand: { Type: INamedTypeSymbol actual } source } &&
                actual.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
                actual.ContainingAssembly.Name == "System.Collections.Immutable" && SymbolEqualityComparer.Default.Equals(actual.TypeArguments[0], element))
            {
                var frozen = Read(source, actual);
                return frozen switch
                {
                    ImmutableArray<IGroupField> groups => Array.AsReadOnly(groups.ToArray()),
                    ImmutableArray<SqlJsonEntry> entries => Array.AsReadOnly(entries.ToArray()),
                    ImmutableArray<NamedWindow> windows => Array.AsReadOnly(windows.ToArray()),
                    ImmutableArray<IStatementPart> parts => Array.AsReadOnly(parts.ToArray()),
                    ImmutableArray<SqlStatement> statements => Array.AsReadOnly(statements.ToArray()),
                    ImmutableArray<Table> tables => Array.AsReadOnly(tables.ToArray()),
                    ImmutableArray<SqlColumnDefinition> columns => Array.AsReadOnly(columns.ToArray()),
                    ImmutableArray<SqlConstraint> constraints => Array.AsReadOnly(constraints.ToArray()),
                    ImmutableArray<SqlIndexKey> keys => Array.AsReadOnly(keys.ToArray()),
                    ImmutableArray<SqlPrivilege> privileges => Array.AsReadOnly(privileges.ToArray()),
                    ImmutableArray<SqlViewField> fields => Array.AsReadOnly(fields.ToArray()),
                    ImmutableArray<SqlKeyColumn> columns => Array.AsReadOnly(columns.ToArray()),
                    ImmutableArray<SqlNamedType> types => Array.AsReadOnly(types.ToArray()),
                    ImmutableArray<Field<string>> values => Array.AsReadOnly(values.ToArray()),
                    ImmutableArray<RoutineParameterMetadata> parameters => Array.AsReadOnly(parameters.ToArray()),
                    _ => throw new Unproved(input, "ORMPC004", "The DDL collection has no immutable model recipe.")
                };
            }
            return ReadArray(input, element, enumerable: true);
        }
        if (type.ToDisplayString() == "Korda.Orm.SqlTypeDescriptor" && input is IPropertyReferenceOperation
            { Property.Name: nameof(SqlType<int>.Descriptor), Instance: { } instance } property &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "Korda.Orm.SqlType<T>" &&
            property.Property.ContainingAssembly.Name == "Korda.Orm.Contracts")
            return Read(instance, instance.Type!);
        if (type is INamedTypeSymbol { OriginalDefinition.Name: "SqlType" } && type.ContainingAssembly.Name == "Korda.Orm.Contracts")
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            var descriptor = TypeInspectionLiteral.Descriptor(input, matcher, bindings, out var diagnostic)
                ?? throw new Unproved(input, diagnostic ?? "ORMPC004", "The DDL SQL type requires a known descriptor.");
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId!));
            return descriptor;
        }
        if (input is IInvocationOperation inspection && matcher.Match(inspection.TargetMethod).Binding is { ResultRuleId: "metadata.type-inspection" } &&
            type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Int32)
        {
            var result = TypeInspectionLiteral.Read(inspection, matcher, out var error)
                ?? throw new Unproved(inspection, error ?? "ORMPC004", "The SQL type inspection requires a declared descriptor.");
            recipes.AddRange(result.Bindings.Select(binding => binding.ReplayRecipeId!));
            return result.Value;
        }
        if (input is IInvocationOperation retainedColumn && RetainedColumnOwner(retainedColumn, matcher) is { } retainedOwner)
        {
            var retainedField = ReadRetainedColumn(retainedColumn, retainedOwner);
            TableReads.Add(retainedOwner);
            IncludesStructuralQuery = true;
            return retainedField;
        }
        if (input is ILocalReferenceOperation fieldAlias && TryReadClosedFieldAlias(fieldAlias, out var aliasedField))
        {
            TableReads.Add(fieldAlias);
            return aliasedField;
        }
        if (input is ILocalReferenceOperation retainedLocal && TryReadValuesLocal(retainedLocal, out var retainedValues)) return retainedValues;
        if (ReadProjectedColumns && input is ILocalReferenceOperation { Type: INamedTypeSymbol { Name: "Field" } } column)
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            var projectedField = NameInspectionLiteral.ReadRetainedPhysicalColumn(column, matcher, bindings)
                ?? throw new Unproved(column, "ORMPC004", "The projected field requires an unchanged physical column declaration.");
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId!));
            TableReads.Add(column);
            return projectedField;
        }
        if (input is ILocalReferenceOperation { Type: { } localType } local && localType.ToDisplayString() == "Korda.Orm.Table")
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            var retained = NameInspectionLiteral.ReadRetainedPhysicalTable(local, matcher, bindings) ?? ReadLocatorDeclaration(local)
                ?? throw new Unproved(local, "ORMPC004", "The table must be an unchanged physical declaration.");
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId!));
            TableReads.Add(local);
            return retained;
        }
        if (input is IInvocationOperation fieldCall && ReadField(fieldCall) is { } scalarField) return scalarField;
        if (input is IInvocationOperation sql && matcher.Match(sql.TargetMethod).Binding is { } operation &&
            operation.ReplayRecipeId == "Korda.Orm.Sql." + sql.TargetMethod.Name)
        {
            if (sql.Arguments.IsEmpty && operation.OperationId is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two")
            {
                recipes.Add(operation.ReplayRecipeId);
                return operation.OperationId == "atom.a02.one" ? Sql.One() : operation.OperationId == "atom.a02.two" ? Sql.Two() : Sql.Zero();
            }
            if (operation.ResultRuleId == "projection.dynamic-record" && sql.TargetMethod.Name == nameof(Sql.SelectDynamic) &&
                sql.Arguments is [var supplied] && Read(supplied.Value, supplied.Parameter!.Type) is IField[] dynamicFields)
            {
                recipes.Add(operation.ReplayRecipeId);
                IncludesStructuralQuery = true;
                return PreserveShape(Sql.SelectDynamic(dynamicFields));
            }
            if (sql.TargetMethod.Name is nameof(Sql.Select) or nameof(Sql.SelectDistinct) && sql.Arguments.Length is >= 1 and <= 22)
            {
                var fields = new object?[sql.Arguments.Length];
                foreach (var argument in sql.Arguments)
                    fields[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
                Query<object>? query = fields switch
                {
                    [IField first] when first.TypeDescriptor.Id.Value == "array" =>
                        (Query<object>?)StructuralFieldDispatch.Visit(first, ArrayProjection.Instance, sql),
                    [IField first] => Projection(first, null),
                    [IField first, IField second] => Projection(first, second),
                    { Length: >= 3 } when sql.TargetMethod.Arity == fields.Length && fields.All(item => item is IField) =>
                        Sql.Select(QueryProjection.Create<object>([.. fields.Cast<IField>()], ordinalAliases: true)),
                    _ => null
                };
                if (query is not null)
                {
                    recipes.Add(operation.ReplayRecipeId);
                    return sql.TargetMethod.Name == nameof(Sql.SelectDistinct) ? query.Distinct() : query;
                }
            }
        }
        if (input is IInvocationOperation boolCondition && boolCondition.Arguments is [var boolOperand] &&
            matcher.Match(boolCondition.TargetMethod).Binding is { OperationId: "atom.a04.condition", ReplayRecipeId: "Korda.Orm.Sql.Condition" } &&
            boolOperand.Parameter!.Type is INamedTypeSymbol { Name: "Field", ContainingAssembly.Name: "Korda.Orm.Contracts" })
        {
            var predicateField = Read(boolOperand.Value, boolOperand.Parameter.Type);
            recipes.Add("Korda.Orm.Sql.Condition");
            return predicateField switch
            {
                Field<bool> requiredTruth => Sql.Condition(requiredTruth),
                Field<bool?> nullableTruth => Sql.Condition(nullableTruth),
                _ => throw UnprovedInput(boolOperand)
            };
        }
        if (input is IInvocationOperation condition && condition.Arguments.IsEmpty &&
            matcher.Match(condition.TargetMethod).Binding is { } truth && truth.ReplayRecipeId == "Korda.Orm.Sql." + condition.TargetMethod.Name &&
            truth.OperationId is "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown")
        {
            recipes.Add(truth.ReplayRecipeId);
            return truth.OperationId switch
            {
                "atom.a04.true" => Sql.True(),
                "atom.a04.false" => Sql.False(),
                _ => Sql.Unknown()
            };
        }
        if (input is IInvocationOperation call && matcher.Match(call.TargetMethod).Binding is { } binding &&
            (binding.ResultRuleId is "ddl.typed-declaration" or "ddl.declaration" or "metadata.named-declaration" or "metadata.column-declaration" ||
             binding.ResultRuleId == "ddl.foreign-key" && call.TargetMethod.Name == nameof(Sql.Constraint) ||
             binding.ResultRuleId == "ddl.constraint-model" && call.TargetMethod.Name == nameof(Sql.Check)) &&
            binding.ReplayRecipeId == binding.SemanticRecipeId &&
            binding.ReplayRecipeId == call.TargetMethod.ContainingType.ToDisplayString() + "." + call.TargetMethod.Name)
        {
            var args = new object?[call.Arguments.Length];
            foreach (var argument in call.Arguments)
                args[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            var result = binding.ResultRuleId == "ddl.typed-declaration"
                ? StructuralDdlBuilder.Typed(call, null, args) : Declaration(binding, args);
            if (result is not null)
            {
                recipes.Add(binding.ReplayRecipeId);
                return result;
            }
        }
        throw new Unproved(input, "ORMPC004", "This SQL structure depends on a value unavailable at compile time.");
    }

    private static bool IsContractProperty(IPropertyReferenceOperation operation, string owner) =>
        operation.Property.ContainingAssembly.Name == "Korda.Orm.Contracts" && operation.Property.ContainingType.Name == owner;

    private object ReadArray(IOperation input, ITypeSymbol element, bool enumerable)
    {
        if (input is IConversionOperation { OperatorMethod: null, Operand: ICollectionExpressionOperation literal })
            input = literal;
        var source = input switch
        {
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            ICollectionExpressionOperation collection when collection.Elements.All(item => item is not ISpreadOperation) => collection.Elements,
            _ => throw new Unproved(input, "ORMPC004", "The DDL collection must have explicit, ordered elements.")
        };
        var values = source.Select(item => Read(item, element));
        object Materialize<T>()
        {
            var items = values.Cast<T>().ToArray();
            return enumerable ? Array.AsReadOnly(items) : items;
        }
        if (element is IArrayTypeSymbol { Rank: 1, ElementType: var inner } && inner.ToDisplayString() == "Korda.Orm.IField")
            return Materialize<IField[]>();
        if (element.ContainingAssembly?.Name == "Korda.Orm.Contracts" && element.Name is "RowExpression" or "RowExpressionN")
            return Materialize<RowExpressionN>();
        return element.ToDisplayString() switch
        {
            "byte" => Materialize<byte>(),
            "string" => Materialize<string>(),
            "Korda.Orm.NamedWindow" => Materialize<NamedWindow>(),
            "Korda.Orm.SqlCompositeAttribute" => Materialize<SqlCompositeAttribute>(),
            "Korda.Orm.SqlJsonEntry" => Materialize<SqlJsonEntry>(),
            "Korda.Orm.SqlDocumentColumn" => values.Select(value => value is DeclaredColumn column ? column.Value : throw UnknownDocumentColumn(input)).ToArray(),
            "Korda.Orm.JoinColumnPair" => Materialize<JoinColumnPair>(),
            "Korda.Orm.SqlTemplatePart" => Materialize<SqlTemplatePart>(),
            "Korda.Orm.SqlName" => Materialize<SqlName>(),
            "Korda.Orm.IStatementPart" => Materialize<IStatementPart>(),
            "Korda.Orm.SqlStatement" => Materialize<SqlStatement>(),
            "Korda.Orm.Cte" => Materialize<Cte>(),
            "Korda.Orm.Table" => Materialize<Table>(),
            "Korda.Orm.TableFunction" => Materialize<TableFunction>(),
            "Korda.Orm.TableLike" => Materialize<TableLike>(),
            "Korda.Orm.IField" => Materialize<IField>(),
            "Korda.Orm.IFieldOrRow" => Materialize<IFieldOrRow>(),
            "Korda.Orm.IGroupField" => Materialize<IGroupField>(),
            "System.Collections.Generic.IReadOnlyCollection<Korda.Orm.IField>" => Materialize<IReadOnlyCollection<IField>>(),
            "Korda.Orm.SortField" => Materialize<SortField>(),
            "Korda.Orm.IFieldOrAsterisk" => Materialize<IFieldOrAsterisk>(),
            "Korda.Orm.ISelectFieldOrAsterisk" => Materialize<ISelectFieldOrAsterisk>(),
            "Korda.Orm.Condition" => Materialize<Condition>(),
            "Korda.Orm.SqlTableElement" => Materialize<SqlTableElement>(),
            "Korda.Orm.SqlIndex" => Materialize<SqlIndex>(),
            "Korda.Orm.SqlIndexKey" => Materialize<SqlIndexKey>(),
            "Korda.Orm.DdlBuilder<Korda.Orm.Ddl.Create, Korda.Orm.Ddl.Index>" =>
                Materialize<DdlBuilder<Ddl.Create, Ddl.Index>>(),
            "Korda.Orm.Field<string>" => Materialize<Field<string>>(),
            _ when element is INamedTypeSymbol { Name: "Field", Arity: 1 } field && field.ContainingAssembly.Name == "Korda.Orm.Contracts" => Materialize<IField>(),
            "Korda.Orm.SqlViewField" => Materialize<SqlViewField>(),
            "Korda.Orm.SqlNamedType" => Materialize<SqlNamedType>(),
            "Korda.Orm.SqlKeyColumn" => Materialize<SqlKeyColumn>(),
            "Korda.Orm.RoutineParameterMetadata" => Materialize<RoutineParameterMetadata>(),
            "Korda.Orm.SqlTypeDescriptor" => Materialize<SqlTypeDescriptor>(),
            "Korda.Orm.SqlPrivilege" => Materialize<SqlPrivilege>(),
            "Korda.Orm.SqlConstraint" => Materialize<SqlConstraint>(),
            "Korda.Orm.SqlColumnDefinition" => Materialize<SqlColumnDefinition>(),
            _ => throw new Unproved(input, "ORMPC004", "The DDL collection has no structural element recipe.")
        };
    }

    private static object? Declaration(MethodBinding binding, object?[] args) => (binding.ReplayRecipeId, args) switch
    {
        ("Korda.Orm.Sql.NamedTable", [SqlName name, string comment]) => Sql.NamedTable(name, comment),
        ("Korda.Orm.Sql.NamedTable", [SqlName name, null]) => Sql.NamedTable(name),
        ("Korda.Orm.Sql.Column", [SqlName name, SqlTypeDescriptor type]) => Sql.DeclareColumn(name, type),
        ("Korda.Orm.Sql.Comment", [string text]) => Sql.Comment(text),
        ("Korda.Orm.Sql.Privilege", [string keyword]) => Sql.Privilege(keyword),
        ("Korda.Orm.Sql.Index", [SqlName name]) => Sql.Index(name),
        ("Korda.Orm.Sql.User", [SqlName name]) => Sql.User(name),
        ("Korda.Orm.Sql.User", [string name]) => Sql.User(name),
        ("Korda.Orm.Sql.Role", [SqlName name]) => Sql.Role(name),
        ("Korda.Orm.Sql.Role", [string name]) => Sql.Role(name),
        ("Korda.Orm.Sql.PrimaryKey", [SqlName[] names]) => Sql.PrimaryKey(names),
        ("Korda.Orm.Sql.PrimaryKey", [string[] names]) => Sql.PrimaryKey(names),
        ("Korda.Orm.Sql.Unique", [SqlName[] names]) => Sql.Unique(names),
        ("Korda.Orm.Sql.Unique", [string[] names]) => Sql.Unique(names),
        ("Korda.Orm.Sql.Unique", [IEnumerable<IField> fields]) => Sql.Unique(fields),
        ("Korda.Orm.Sql.Check", [Condition condition]) => Sql.Check(condition),
        ("Korda.Orm.Sql.Constraint", [SqlName name, SqlConstraint constraint]) => Sql.Constraint(name, constraint),
        _ => null
    };
}
